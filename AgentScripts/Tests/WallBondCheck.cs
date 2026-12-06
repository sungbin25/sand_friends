// 이벤트 포즈 · 벽등 · 친구 사이 하트: 새 포즈 16장이 캐릭터에 들어갔는지(장면이 쓰는지), 벽등 6종(벽 한 줄에만, 창문·다른 벽등과 안 겹침,
// 바닥 칸을 막지 않음, 바닥 가구 수와 따로 셈, 어두워지면 저절로 켜짐), 친구 화면의 '우리 사이' 관계도와 친구 카드 하트 줄, 단계 오름 알림
using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && DayCycle.I && FriendBonds.I && Time.frameCount > 20);
await Frames(10);
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
if (ui.OfflineOpen) ui.ClaimOffline();
ui.CloseConfirm(); ui.CloseDaily(); ui.CloseSettings();
if (AlbumSystem.I) AlbumSystem.I.IsBusy = () => true;
var fi = FriendInteractions.I; bool auto0 = fi.autoStart; fi.autoStart = false; fi.greetEnabled = false;
var day = DayCycle.I; var clock = GameClock.I; var grid = RoomGrid.I; var fm = FurnitureManager.I; var dm = DecorateMode.I;
float offset0 = clock.hourOffset;
void SetHour(float h) { var n = clock.Now; clock.hourOffset += h - (n.Hour + n.Minute / 60f + n.Second / 3600f); day.Tick(true); }
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");

// ---------- 1. 이벤트 포즈 ----------
var want = new Dictionary<CharacterController2D, string[]> {
    { umong, new[] { "talk", "clap", "look_out", "switch", "surprise" } },
    { mongzi, new[] { "talk", "dance", "lean_sleep", "look_out", "yawn", "switch" } },
    { dam, new[] { "talk", "comfort", "look_out", "stretch", "switch" } } };
var missing = new List<string>();
foreach (var kv in want) foreach (var k in kv.Value) if (!kv.Key.config.HasPose(k) || !kv.Key.config.GetPose(k)) missing.Add(kv.Key.config.id + ":" + k);
Check("16 event poses on characters", missing.Count == 0, string.Join(",", missing));
foreach (var c in new[] { umong, mongzi, dam })
{
    float st = c.config.GetPose("stand").bounds.size.y, tk = c.config.GetPose("talk").bounds.size.y;
    Check($"{c.config.id} talk pose as tall as stand", Mathf.Abs(st - tk) < 0.06f, $"{tk:0.00} vs {st:0.00}");
    Check($"{c.config.id} look_out pivot at feet", Mathf.Abs(c.config.GetPose("look_out").bounds.min.y) < 0.12f, $"{c.config.GetPose("look_out").bounds.min.y:0.00}");
}
var usedPoses = new HashSet<string>(fi.interactions.SelectMany(d => d.variants).SelectMany(v => v.beats).Select(b => b.pose));
foreach (var p in new[] { "clap", "dance", "look_out", "switch", "yawn", "stretch", "talk", "comfort", "surprise", "lean_sleep" })
    Check($"scenes use '{p}'", usedPoses.Contains(p));
Check("window watching holds look_out", fi.Find("F08_Night").holdPose == "look_out" && fi.Find("F08_Dawn").holdPose == "look_out");
Check("Mongzi dance behaviour uses dance pose", fi.interactions != null && UnityEditor.AssetDatabase.FindAssets("t:BehaviorData").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<BehaviorData>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(b => b.id == "M005").poseKey == "dance");

// ---------- 2. 벽등 ----------
var cat = SaveSystem.I.furnitureCatalog;
FurnitureData leaf0() => cat.First(f => f && f.id == "wall_light_leaf");
var walls = cat.Where(f => f && f.onWall).ToArray();
Check("6 wall lights in catalog", walls.Length == 6 && walls.All(f => f.nightLight && f.sprite && f.price > 0 && (f.usePoints == null || f.usePoints.Length == 0)), string.Join(",", walls.Select(f => f.id)));
Check("wall lights have moods", walls.All(f => f.mood != MoodTag.None));
var room = grid.WorldRect;
var wl = walls.First(f => f.id == "wall_light_flower");
var snapFar = grid.Snap(wl, new Vector2(99f, -3f));
var area = grid.WallArea;
bool Inside(Rect r) => r.xMin >= area.xMin - 0.01f && r.xMax <= area.xMax + 0.01f && r.yMin >= area.yMin - 0.01f && r.yMax <= area.yMax + 0.01f;
Check("snap: far point pulled into wall area", Inside(RoomGrid.WallRect(wl, snapFar)), $"{snapFar}");
var snapHigh = grid.Snap(wl, new Vector2(room.xMin + 0.8f, 3.1f));
Check("snap: free height (not one line)", Mathf.Abs(snapHigh.y - 3.0f) < 0.01f && Inside(RoomGrid.WallRect(wl, snapHigh)), $"{snapHigh}");
Check("snap: top clamped below HUD line", grid.Snap(wl, new Vector2(-2f, 99f)).y + wl.sprite.bounds.max.y <= area.yMax + 0.01f);
Check("wall area above floor", area.yMin > room.yMax && grid.WallY > room.yMax + 0.5f, $"{area}");
Check("refused off the wall", !grid.CanPlace(wl, new Vector2(-2f, room.yMax - 0.2f), null, out var r0) && r0 == "벽 밖이에요", r0);
var wb = day.frameRenderer.bounds;
var onWindow = grid.Snap(wl, new Vector2(wb.center.x, wb.center.y - 0.4f));
Check("refused over window", !grid.CanPlace(wl, onWindow, null, out var r1) && r1 == "창문과 겹쳐요", r1);
// 지금 방의 벽 장식을 치우고 왼쪽 벽에 건다
foreach (var f in fm.Placed.Where(f => f && f.data.onWall).ToList()) fm.Remove(f);
await Frames(1);
var leftPos = grid.Snap(wl, new Vector2(room.xMin + 0.8f, 0f));
Check("left wall free", grid.CanPlace(wl, leftPos, null, out var r2), r2);
int placed0 = dm.PlacedCount;
var lamp = fm.Place(wl, leftPos);
await Frames(2);
Check("wall light spawned where placed", Mathf.Abs(lamp.transform.position.y - leftPos.y) < 0.001f);
var highPos = grid.Snap(leaf0(), new Vector2(room.xMin + 0.8f, 3.2f));
Check("second light fits above the first", grid.CanPlace(leaf0(), highPos, null, out var rh) && highPos.y > leftPos.y + 0.8f, $"{highPos} {rh}");
bool anyCell = false;
for (int y = 0; y < grid.rows; y++) for (int x = 0; x < grid.cols; x++) if (grid.OccupantAt(new Vector2Int(x, y)) == lamp) anyCell = true;
Check("wall light takes no floor cell", grid.FootprintAt(wl, leftPos).width == 0 && !anyCell);
int so = lamp.Renderer.sortingOrder;
Check("drawn behind floor items and friends, in front of window", so > -9000 && so < SortOrder.FlatBase && so > day.frameRenderer.sortingOrder, so.ToString());
Check("floor count excludes wall, wall count counts", dm.PlacedCount == placed0 && dm.WallCount == 1, $"{dm.PlacedCount}/{placed0} wall={dm.WallCount}");
var leaf = walls.First(f => f.id == "wall_light_leaf");
Check("refused on top of another wall light", !grid.CanPlace(leaf, leftPos, null, out var r3) && r3 == "다른 벽 장식과 겹쳐요", r3);
var front = FriendInteractions.FrontOf(lamp);
Check("friends stand on floor below wall light", room.Contains(front) && Mathf.Abs(front.x - leftPos.x) < 0.8f, $"{front}");
Check("max wall 6", fm.maxWall == 6);

// 어두워지면 저절로 켜진다
SetHour(13f); await Frames(2);
Check("midday: wall light off", !day.IsLampOn(lamp));
SetHour(22f); await Frames(2);
Check("night: wall light on by itself", day.IsLampOn(lamp));
await Secs(day.lampStagger + day.lampFadeOn + 0.5f);
var ll = day.LampOf(lamp);
Check("light glows from middle of wall light", ll && ll.enabled && ll.intensity > 0.1f && Vector2.Distance(ll.transform.position, lamp.Renderer.bounds.center) < 0.05f, ll ? $"{ll.intensity:0.00}" : "none");
SetHour(13f); await Secs(day.lampFadeOff + 0.4f);
Check("bright again: wall light off", !day.IsLampOn(lamp) && !day.LampOf(lamp).enabled);

// 꾸미기: 보관함에서 꺼내면 벽 빈자리에 걸린다, 끌어도 벽 한 줄
Inventory.I.Add(leaf, 1, false);
ui.OpenDecorate();
await Frames(2);
Check("place from inventory onto wall", dm.PlaceFromInventory(leaf) && dm.Selected && dm.Selected.data == leaf && Mathf.Abs(dm.Selected.transform.position.y - grid.WallY) < 0.3f
    && grid.CanPlace(leaf, dm.Selected.transform.position, dm.Selected, out _), dm.Selected ? dm.Selected.transform.position.ToString() : "-");
Check("deco count shows wall", ui.Root.Q<Label>("deco-count")?.text.Contains("벽 2/6") == true, ui.Root.Q<Label>("deco-count")?.text);
ui.CancelDecorate();
await Frames(2);
Check("cancel takes it back", dm.WallCount == 1 && Inventory.I.Count(leaf) == 1, $"wall={dm.WallCount} inv={Inventory.I.Count(leaf)}");
Inventory.I.Take(leaf);
fm.Remove(lamp);
clock.hourOffset = offset0; day.Tick(true);

// ---------- 3. 친구 사이 하트 ----------
var bonds = FriendBonds.I;
var saved = bonds.Capture();
Check("josa", HomeUIController.Josa("우몽", "과", "와") == "우몽과" && HomeUIController.Josa("몽지", "과", "와") == "몽지와" && HomeUIController.Josa("단짝", "이", "가") == "단짝이");
bonds.Set("Umong", "Mongzi", 75); bonds.Set("Mongzi", "Dam", 40); bonds.Set("Dam", "Umong", 10);
ui.OpenFriends();
await Secs(0.7f);
var mapCard = ui.Root.Q("bond-map");
Check("relationship map on friend sheet", mapCard != null && mapCard.resolvedStyle.height > 300f, mapCard != null ? $"{mapCard.resolvedStyle.height:0}" : "none");
var chips = mapCard?.Query(className: "bond-chip").ToList() ?? new List<VisualElement>();
Check("3 pair chips", chips.Count == 3);
VisualElement Chip(string a, string b) => chips.FirstOrDefault(c => c.name == $"bond-{a}-{b}".ToLowerInvariant() || c.name == $"bond-{b}-{a}".ToLowerInvariant());
int Full(VisualElement e) => e.Query(className: "heart--full").ToList().Count;
int Half(VisualElement e) => e.Query(className: "heart--half").ToList().Count;
var um = Chip("Umong", "Mongzi"); var md = Chip("Mongzi", "Dam"); var du = Chip("Dam", "Umong");
Check("75 = 4 hearts, 단짝", um != null && Full(um) == 4 && um.ClassListContains("bond-chip--s3") && um.Q<Label>().text == "단짝", um?.Q<Label>()?.text);
Check("40 = 2 hearts, 친한 사이", md != null && Full(md) == 2 && Half(md) == 0 && md.ClassListContains("bond-chip--s2") && md.Q<Label>().text == "친한 사이");
Check("10 = half heart, 어색한 사이", du != null && Full(du) == 0 && Half(du) == 1 && du.ClassListContains("bond-chip--s1") && du.Q<Label>().text == "어색한 사이");
Check("chips don't overlap", um != null && md != null && du != null && !md.worldBound.Overlaps(du.worldBound) && !um.worldBound.Overlaps(md.worldBound) && !um.worldBound.Overlaps(du.worldBound));
var nodes = mapCard?.Query(className: "bond-node").ToList() ?? new List<VisualElement>();
Check("3 portraits, inside map", nodes.Count == 3 && nodes.All(n => mapCard.worldBound.Contains(n.worldBound.center)));
var umongCard = ui.Root.Query(className: "friend-card--umong").First();
var rows = umongCard?.Query(className: "bond-row").ToList() ?? new List<VisualElement>();
Check("Umong card: a heart row per friend", rows.Count == 2 && rows.Any(r => r.Q<Label>().text == "몽지와") && rows.Any(r => r.Q<Label>().text == "담과"), string.Join(",", rows.Select(r => r.Q<Label>().text)));
var rowM = rows.FirstOrDefault(r => r.Q<Label>().text == "몽지와");
Check("row shows hearts and stage", rowM != null && Full(rowM) == 4 && rowM.Q<Label>(className: "bond-stage").text == "단짝");
Check("row fits card", rowM != null && rowM.Q<Label>(className: "bond-stage").worldBound.xMax <= umongCard.worldBound.xMax + 1f, rowM != null ? $"{rowM.Q<Label>(className: "bond-stage").worldBound.xMax:0}/{umongCard.worldBound.xMax:0}" : "");

// 단계 오름: 알림 + 두 친구 사이 하트
var fx = UnityEngine.Object.FindAnyObjectByType<HomeFxController>();
ui.CloseFriends();
bonds.Set("Mongzi", "Dam", 69);
int fl0 = fx.ActiveFloaters;
int gained = bonds.Add("Mongzi", "Dam", 3);
await Frames(2);
var toast = ui.Root.Q<Label>("toast");
Check("bond gain counted", gained > 0, gained.ToString());
Check("stage-up toast", toast.text == "몽지와 담이 단짝이 되었어요!", toast.text);
Check("heart pops between the pair", fx.ActiveFloaters > fl0, $"{fl0}->{fx.ActiveFloaters}");

bonds.Restore(saved);
fi.autoStart = auto0;
log.Add($"pass={pass} fail={fail}");
return string.Join("\n", log);
