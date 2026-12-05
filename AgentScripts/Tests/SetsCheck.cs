// 가구 세트 (테마) 6종: 데이터 · 그림 · 세트 보너스 · 완성 알림 · 상점 세트 탭 · 꾸미기 표시 · 벽지·바닥
using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && RoomScore.I && Time.frameCount > 20);
await Secs(0.5f);
var rs = RoomScore.I; var b = rs.balance; var theme = RoomTheme.I; var fm = FurnitureManager.I; var grid = RoomGrid.I;
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
var cat = SaveSystem.I.furnitureCatalog;
FurnitureData F(string id) => cat.First(f => f.id == id);
if (ui.OfflineOpen) ui.ClaimOffline();
ui.CloseConfirm(); ui.CloseDaily(); ui.CloseSettings();
DustManager.I.ClearAll();

// 빈 칸 아무 데나 놓는다 (위쪽 줄부터)
Furniture PlaceAnywhere(FurnitureData d)
{
    for (int y = grid.rows - 1; y >= 0; y--)
        for (int x = 0; x < grid.cols; x++)
        {
            var pos = grid.Snap(d, grid.CellCenter(new Vector2Int(x, y)));
            if (grid.CanPlace(d, pos, null, out _)) return fm.Place(d, pos);
        }
    return null;
}
void ClearRoom() { foreach (var f in fm.Placed.ToList()) fm.Remove(f); }

// ---------- 1. 데이터 ----------
var sets = rs.sets;
var names = new[] { "꽃무늬 첫집", "초록빛 책방", "잼 향기 부엌", "살구빛 티룸", "별밤 연주실", "모래알 바닷방" };
var wallNames = new[] { "크림색 잔꽃무늬", "세이지색 잎사귀 줄무늬", "열매 장식 깅엄 체크", "살구색 레이스 무늬", "라일락색 별무늬", "하늘색 물결과 조개무늬" };
var floorNames = new[] { "꿀빛 오크 마루", "월넛 헤링본 마루", "버터색 체크 타일", "옅은 복숭아빛 마루", "보랏빛 목재 마루", "모래색 유목 마루" };
Check("6 sets", sets != null && sets.Length == 6, $"{sets?.Length}");
Check("set names", sets.Select(s => s.displayName).SequenceEqual(names), string.Join(",", sets.Select(s => s.displayName)));
Check("5 pieces each", sets.All(s => s.Count == 5 && s.pieces.All(p => p)));
var pieces = sets.SelectMany(s => s.pieces).ToList();
Check("30 distinct pieces", pieces.Distinct().Count() == 30 && pieces.Select(p => p.id).Distinct().Count() == 30);
Check("back reference", sets.All(s => s.pieces.All(p => p.set == s)));
Check("theme tier + set mood", pieces.All(p => p.tier == FurnitureTier.Theme && p.mood == p.set.mood && p.mood != MoodTag.None));
Check("in catalog", pieces.All(p => cat.Contains(p)) && ui.catalog.Length == cat.Length);
Check("base furniture has no set", cat.Where(f => !pieces.Contains(f)).All(f => !f.set), string.Join(",", cat.Where(f => !pieces.Contains(f) && f.set).Select(f => f.id)));
Check("sand priced", pieces.All(p => p.starPrice == 0 && p.price >= 100 && p.price <= 900));
Check("use points match facing", pieces.All(p => p.usePoints.Length == p.useFacing.Length && p.usePoints.Length > 0));
var poseMissing = pieces.SelectMany(p => p.advertisements).Distinct()
    .Where(bd => !CharacterController2D.All.First(c => c.config.id == bd.characterId).config.poses.Any(pe => pe.key == bd.poseKey && pe.sprite)).Select(bd => bd.id).ToList();
Check("advertised poses exist", poseMissing.Count == 0, string.Join(",", poseMissing));
Check("every set has things to do", sets.All(s => s.pieces.Count(p => p.advertisements.Length > 0) >= 3));

// 그림: 아래 가운데 피벗, 크기는 친구 키 눈금 안
var badArt = new List<string>();
foreach (var p in pieces)
{
    var sp = p.sprite;
    if (!sp) { badArt.Add(p.id + ":none"); continue; }
    float pivotY = sp.pivot.y / sp.rect.height;
    float h = sp.bounds.size.y, w = sp.bounds.size.x;
    if (pivotY > 0.06f || h < 0.6f || h > 2.0f || w < 0.6f || w > 2.4f) badArt.Add($"{p.id}:{w:0.00}x{h:0.00} py{pivotY:0.00}");
    // 칸 폭 = 그림 폭을 0.5로 반올림 (±1칸)
    float cellsW = p.footprint.x * grid.cellSize;
    if (Mathf.Abs(cellsW - w) > 0.8f) badArt.Add($"{p.id}:cells{cellsW} vs {w:0.00}");
}
Check("sprites sized & pivoted", badArt.Count == 0, string.Join(" ", badArt));

// 벽지·바닥
Check("12 walls 12 floors", theme.walls.Length == 12 && theme.floors.Length == 12, $"{theme.walls.Length}/{theme.floors.Length}");
Check("set wall/floor ids exist", sets.All(s => theme.walls.Any(o => o.id == s.wallId) && theme.floors.Any(o => o.id == s.floorId)));
Check("wall names", sets.Select(s => theme.walls.First(o => o.id == s.wallId).displayName).SequenceEqual(wallNames));
Check("floor names", sets.Select(s => theme.floors.First(o => o.id == s.floorId).displayName).SequenceEqual(floorNames));
Check("tiles repeat", theme.walls.Skip(6).Concat(theme.floors.Skip(6)).All(o => o.tile && o.preview && o.tile.texture.wrapMode == TextureWrapMode.Repeat));
int wi = Array.FindIndex(theme.walls, o => o.id == "wall_seaside");
theme.SetWall(wi); await Frames(1);
Check("set wall renders tiled", theme.wallRenderer.enabled && theme.wallRenderer.sprite == theme.walls[wi].tile && theme.wallRenderer.drawMode == SpriteDrawMode.Tiled);

// ---------- 2. 세트 보너스 ----------
theme.SetWall(0); theme.SetFloor(0);
ClearRoom(); await Frames(2);
var cottage = sets[0];
var completed = new List<FurnitureSetData>();
Action<FurnitureSetData> onDone = s => completed.Add(s);
RoomScore.SetCompleted += onDone;
try
{
    var placed = new List<Furniture>();
    for (int i = 0; i < 2; i++) placed.Add(PlaceAnywhere(cottage.pieces[i]));
    await Frames(2);
    Check("2 pieces placed", placed.All(f => f), string.Join(",", placed.Select(f => f ? f.data.id : "null")));
    Check("2 pieces: no bonus", rs.Progress(cottage).placed == 2 && rs.Current.furnitureSetBonus == 0);
    placed.Add(PlaceAnywhere(cottage.pieces[2])); await Frames(2);
    Check("3 pieces: first bonus", rs.Progress(cottage).Active && Mathf.Approximately(rs.Current.furnitureSetBonus, b.furnitureSetBonus[0]), $"{rs.Current.furnitureSetBonus}");
    var dup = PlaceAnywhere(cottage.pieces[0]); await Frames(2);
    Check("duplicate counted once", rs.Progress(cottage).placed == 3 && Mathf.Approximately(rs.Current.furnitureSetBonus, b.furnitureSetBonus[0]));
    fm.Remove(dup); await Frames(2);
    Check("no completion yet", completed.Count == 0);
    placed.Add(PlaceAnywhere(cottage.pieces[3])); placed.Add(PlaceAnywhere(cottage.pieces[4])); await Frames(3);
    Check("all 5 placed", placed.All(f => f) && rs.Progress(cottage).placed == 5, string.Join(",", placed.Select(f => f ? f.data.id : "null")));
    Check("5 pieces: full bonus", Mathf.Approximately(rs.Current.furnitureSetBonus, b.furnitureSetBonus[1]), $"{rs.Current.furnitureSetBonus}");
    Check("completion event once", completed.Count == 1 && completed[0] == cottage, $"{completed.Count}");
    Check("completion toast", ui.Root.Q<Label>("toast").text.Contains("꽃무늬 첫집 세트 완성"), ui.Root.Q<Label>("toast").text);
    await Frames(5);
    Check("no repeat event", completed.Count == 1);
    theme.SetWall(Array.FindIndex(theme.walls, o => o.id == cottage.wallId)); await Frames(1);
    Check("matching wall bonus", Mathf.Approximately(rs.Current.furnitureSetBonus, b.furnitureSetBonus[1] + b.furnitureSetMatchBonus) && rs.Progress(cottage).wallMatch);
    theme.SetFloor(Array.FindIndex(theme.floors, o => o.id == cottage.floorId)); await Frames(1);
    var c = rs.Current;
    Check("matching floor bonus", Mathf.Approximately(c.furnitureSetBonus, b.furnitureSetBonus[1] + 2 * b.furnitureSetMatchBonus));
    Check("score includes set bonus", Mathf.Approximately(c.score, Mathf.Round((c.furniture + c.setBonus + c.furnitureSetBonus + c.themeBonus) * c.cleanliness)), $"{c.score}");
    Check("theme bonus still counts", Mathf.Approximately(c.themeBonus, 2 * b.themeScoreBonus));
    Check("theme tier score", Mathf.Approximately(rs.FurnitureScore(cottage.pieces[0]), Mathf.Round(Mathf.Round(cottage.pieces[0].price / b.furnitureScorePriceDivisor) * b.themeFurnitureScoreMultiplier)));
    Check("other set wall gives nothing", rs.Progress(sets[1]).bonus == 0);
    var (top, tp) = rs.TopSet();
    Check("top set", top == cottage && tp.placed == 5);

    // 하나 빼면 완성 해제, 다시 놓으면 다시 알림
    fm.Remove(placed[4]); await Frames(2);
    Check("4 pieces: back to first bonus (+match)", Mathf.Approximately(rs.Current.furnitureSetBonus, b.furnitureSetBonus[0] + 2 * b.furnitureSetMatchBonus), $"{rs.Current.furnitureSetBonus}");
    placed[4] = PlaceAnywhere(cottage.pieces[4]); await Frames(2);
    Check("re-complete fires again", completed.Count == 2);
    // 세트 가구 3개 미만이면 벽지·바닥 보너스도 없다
    foreach (var f in placed.Skip(2)) fm.Remove(f);
    await Frames(2);
    Check("match needs 3 pieces", rs.Current.furnitureSetBonus == 0);
    // 두 세트를 함께
    ClearRoom(); await Frames(1);
    foreach (var p in sets[1].pieces.Take(3).Concat(sets[3].pieces.Take(3))) PlaceAnywhere(p);
    await Frames(2);
    Check("two sets stack", Mathf.Approximately(rs.Current.furnitureSetBonus, 2 * b.furnitureSetBonus[0]), $"{rs.Current.furnitureSetBonus} placed={fm.Placed.Count}");

    // 모든 세트 가구는 빈 방에 놓을 수 있다
    var unplaceable = new List<string>();
    foreach (var s in sets)
    {
        ClearRoom(); await Frames(1);
        foreach (var p in s.pieces) if (!PlaceAnywhere(p)) unplaceable.Add(p.id);
        await Frames(1);
        if (rs.Progress(s).placed != 5) unplaceable.Add(s.id + ":" + rs.Progress(s).placed);
    }
    Check("all sets fit in a room", unplaceable.Count == 0, string.Join(",", unplaceable));
    Check("all 6 completions", completed.Distinct().Count() == 6, $"{completed.Distinct().Count()}");
}
finally { RoomScore.SetCompleted -= onDone; }

// ---------- 2b. 방 등급 균형 (먼지 없음) ----------
// 처음 가구 5개 → 2등급, 세트 완성 + 벽지·바닥 → 4등급, 거기에 좋은 가구 3개 → 5등급, 비싼 일반 가구 8개 → 4등급
DustManager.I.ClearAll();
ClearRoom(); theme.SetWall(0); theme.SetFloor(0); await Frames(1);
foreach (var id in new[] { "cushion", "snack_plate", "ball", "bookshelf", "plant" }) PlaceAnywhere(F(id));
await Frames(2);
Check("starter room grade 2", rs.Grade == 2, $"score={rs.Score}");
var gradeLog = new List<string>();
foreach (var s in sets)
{
    ClearRoom(); await Frames(1);
    theme.SetWall(Array.FindIndex(theme.walls, o => o.id == s.wallId));
    theme.SetFloor(Array.FindIndex(theme.floors, o => o.id == s.floorId));
    foreach (var p in s.pieces) PlaceAnywhere(p);
    await Frames(2);
    int g4 = rs.Grade; float s4 = rs.Score;
    foreach (var id in new[] { "bed", "sofa", "fridge" }) PlaceAnywhere(F(id));
    await Frames(2);
    int placedN = fm.Placed.Count;
    gradeLog.Add($"{s.id}:{s4}/★{g4}→{rs.Score}/★{rs.Grade}({placedN})");
    if (g4 != 4 || rs.Grade != 5 || placedN != 8) gradeLog.Add("BAD");
}
Check("set full+match = grade 4, +3 good = grade 5", !gradeLog.Contains("BAD"), string.Join(" ", gradeLog));
ClearRoom(); theme.SetWall(Array.FindIndex(theme.walls, o => o.id == "wall_mint_dot")); theme.SetFloor(2); await Frames(1);
var priciest = cat.Where(f => !f.set && f.starPrice == 0).OrderByDescending(f => f.price).Take(8).ToList();
foreach (var p in priciest) PlaceAnywhere(p);
await Frames(2);
Check("8 priciest commons = grade 4", rs.Grade == 4, $"score={rs.Score} placed={fm.Placed.Count}");

// ---------- 3. 꾸미기 상단 ----------
ClearRoom(); await Frames(1);
foreach (var p in sets[4].pieces.Take(3)) PlaceAnywhere(p);
await Frames(2);
ui.OpenDecorate(); await Frames(3);
var next = ui.Root.Q<Label>("deco-room-next").text;
Check("decorate shows set", next.Contains($"세트 {sets[4].displayName} 3/5 +{b.furnitureSetBonus[0]}"), next.Replace("\n", " / "));
ui.SetDecoTab(HomeUIController.DecoTab.Wall); await Frames(3);
Check("wall picker has 12", ui.Root.Q("theme-wall-11") != null);
ui.SetDecoTab(HomeUIController.DecoTab.Floor); await Frames(3);
Check("floor picker has 12", ui.Root.Q("theme-floor-11") != null);
ui.CancelDecorate(); await Frames(2);

// ---------- 4. 상점 ----------
Wallet.I.Add(5000, "test");
ui.OpenShop(); await Frames(3);
Check("set tab exists", ui.Root.Q<Button>("tab-shop-set") != null);
Check("furniture tab hides set items", ui.Root.Q("buy-cottage_sofa") == null && ui.Root.Q("buy-sofa") != null);
ui.SetShopTab(HomeUIController.ShopTab.Set); await Frames(3);
Check("set tab on", ui.Root.Q("tab-shop-set").ClassListContains("deco-tab--on") && ui.CurrentShopTab == HomeUIController.ShopTab.Set);
Check("6 set headers", ui.Root.Query(className: "set-head").ToList().Count == 6);
var buys = ui.Root.Query<Button>(className: "shop-buy").ToList();
Check("30 set cards", buys.Count == 30 && pieces.All(p => ui.Root.Q("buy-" + p.id) != null), $"{buys.Count}");
Check("no base items in set tab", ui.Root.Q("buy-sofa") == null);
var prog = ui.Root.Q<Label>("set-progress-" + sets[4].id).text;
Check("header progress", prog.Contains("방에 3/5") && prog.Contains("+" + b.furnitureSetBonus[0]), prog);
Check("header active style", ui.Root.Q("set-head-" + sets[4].id).ClassListContains("set-head--active") && !ui.Root.Q("set-head-" + sets[0].id).ClassListContains("set-head--active"));
var p0 = ui.Root.Q<Label>("set-progress-" + sets[0].id).text;
Check("header hint for empty set", p0.Contains("방에 0/5") && p0.Contains("3개"), p0);
Check("header swatches", ui.Root.Q("set-head-cottage").Q(className: "set-swatch-wall").resolvedStyle.backgroundImage.sprite == theme.walls.First(o => o.id == "wall_cottage").preview);
int inv = Inventory.I.Count(F("sea_lighthouse")); int sand = Wallet.I.Sand;
Check("buy set item", ui.Buy(F("sea_lighthouse")) && Inventory.I.Count(F("sea_lighthouse")) == inv + 1 && Wallet.I.Sand == sand - F("sea_lighthouse").price);
await Frames(2);
Check("stays on set tab after buy", ui.CurrentShopTab == HomeUIController.ShopTab.Set && ui.Root.Query(className: "set-head").ToList().Count == 6);
ui.SetShopTab(HomeUIController.ShopTab.Gift); await Frames(2);
Check("gift tab still works", ui.Root.Query(className: "set-head").ToList().Count == 0 && ui.Root.Q("tab-shop-gift").ClassListContains("deco-tab--on"));
ui.CloseShop(); await Frames(2);

// ---------- 5. 오늘의 부탁: 일반 가구를 먼저 알려 준다 ----------
var read = DailySystem.FindBehavior("U003");
var ff = DailySystem.FurnitureFor(read);
Check("request furniture prefers base", ff && !ff.set, ff ? ff.id : "null");
Check("shop tab for set item", HomeUIController.ShopTabFor(F("nook_book_stack")) == HomeUIController.ShopTab.Set && HomeUIController.ShopTabFor(F("sofa")) == HomeUIController.ShopTab.Furniture);

return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
