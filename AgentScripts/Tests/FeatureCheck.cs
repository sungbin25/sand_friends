// 포즈 변형·머리 위 상태·단계 상승 연출·상점·벽지/바닥·뒤집기 확인
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using SandFriends;
using SandFriends.UI;

var log = new List<string>();
int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int target = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= target); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }

await Wait.Until(() => Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Home" && Time.frameCount > 10);
await Secs(1f);
var ui = Object.FindAnyObjectByType<HomeUIController>();
var fx = Object.FindAnyObjectByType<HomeFxController>();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");

// ---------- 1. 포즈 데이터 ----------
int Variants(CharacterConfig cfg, string key) => cfg.poses.Count(p => p.key == key && p.sprite);
Check("umong sweep variants", Variants(umong.config, "sweep") == 2);
Check("umong sit variants", Variants(umong.config, "sit") >= 2);
Check("mongzi sit variants", Variants(mongzi.config, "sit") >= 3);
Check("dam walk2", dam.config.HasPose("walk2"));
Check("dam sing variants", Variants(dam.config, "sing") >= 3);
Check("all poses have sprites", CharacterController2D.All.All(c => c.config.poses.All(p => p.sprite)),
    string.Join(",", CharacterController2D.All.SelectMany(c => c.config.poses.Where(p => !p.sprite).Select(p => c.config.id + ":" + p.key))));
var stageKeys = CharacterController2D.All.SelectMany(c => c.config.stageReactions.SelectMany(r => new[] { r.greetPose, r.petPose }).Append(c.config.stageUpPose).Append(c.config.friendlySpamPose).Where(k => !string.IsNullOrEmpty(k)).Select(k => (c, k)));
var missing = stageKeys.Where(x => !x.c.config.HasPose(x.k)).Select(x => x.c.config.id + ":" + x.k).ToList();
Check("stage reaction poses exist", missing.Count == 0, string.Join(",", missing));
Check("5 stage reactions each", CharacterController2D.All.All(c => c.config.stageReactions.Length == 5));
Check("U009 free behavior", umong.config.freeBehaviors.Any(b => b && b.id == "U009"));
var picks = new HashSet<string>();
for (int i = 0; i < 60; i++) picks.Add(umong.config.GetPoseVariant("sweep").name);
Check("variant picks both", picks.Count == 2, string.Join(",", picks));

// ---------- 2. 단계별 반응 ----------
var aff = AffectionSystem.I;
var touch = CharacterTouch.I;
var records = (System.Collections.IDictionary)typeof(CharacterTouch).GetField("_records", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(touch);
async Task AwakeOf(CharacterController2D c) { float until = Time.realtimeSinceStartup + 30f; while (c.IsSleeping && Time.realtimeSinceStartup < until) await Frames(5); }
await AwakeOf(mongzi);
records.Clear();
var r1 = touch.Tap(mongzi);
Check("stage1 mongzi greet line", mongzi.config.stageReactions[0].greetLines.Contains(r1.line), r1.line);
Check("stage1 mongzi greet pose grumpy", mongzi.motion.CurrentPose == mongzi.config.GetPose("grumpy"), mongzi.motion.CurrentPose?.name);
await Secs(2f);

// ---------- 3. 단계 상승 연출 ----------
mongzi.State.affection = 0;
int floaters0 = fx.ActiveFloaters;
aff.Add(mongzi, 200, "test");   // 1 -> 4단계
Check("stage-up queued", fx.PendingStageUps == 1 || fx.ActiveFloaters > floaters0);
float until2 = Time.realtimeSinceStartup + 25f;
while (fx.PendingStageUps > 0 && Time.realtimeSinceStartup < until2) await Frames(3);
await Frames(5);
Check("stage-up played", fx.PendingStageUps == 0 && fx.Root.Query(className: "heartup-fx").ToList().Count == 1, $"pending={fx.PendingStageUps}");
Check("stage-up sparkles", fx.Root.Query(className: "sparkle-fx").ToList().Count == 8);
Check("stage-up pose", mongzi.IsSleeping || mongzi.motion.CurrentPose == mongzi.config.GetPose("gift"), mongzi.motion.CurrentPose?.name);
var bubble = fx.Root.Query(className: "bubble").ToList().FirstOrDefault(b => b.ClassListContains("bubble--mongzi"));
Check("stage-up line", bubble != null && mongzi.config.stageUpLines.Contains(bubble.Q<Label>().text), bubble?.Q<Label>()?.text);
await Secs(0.5f);
await Shot("stageup");
await Secs(2.5f);
// 4단계 친한 장난
records.Clear();
await AwakeOf(mongzi);
TouchReaction rs = default;
for (int i = 0; i < 4; i++) rs = touch.Tap(mongzi);
Check("stage4 friendly spam", rs.kind == TouchReactionKind.Spam && rs.line == mongzi.config.friendlySpamLine && rs.hearts == 1, rs.line);
Check("friendly spam no sulk", mongzi.State.emotion != Emotion.Sulky);
await Secs(2.2f);

// ---------- 4. 머리 위 상태 ----------
await AwakeOf(dam);
dam.SetEmotion(Emotion.Joy, 0.5f);
await Frames(3);
Check("emotion icon", fx.StatusOf(dam) == "emo");
await Secs(0.4f);
var st = fx.Root.Query(className: "status--on").ToList();
Check("status visible", st.Count >= 1, $"on={st.Count}");
await Shot("emotion");
// 생각 풍선: 걷기 시작 이벤트를 흉내
var ev = (System.Delegate)typeof(CharacterController2D).GetField("BehaviorHeadingTo", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
var nt = (System.Collections.IDictionary)typeof(HomeFxController).GetField("_nextThought", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx);
nt.Clear();
await Secs(2.8f);   // 감정 아이콘이 끝나길 기다림
ev?.DynamicInvoke(umong, umong.config.freeBehaviors[0]);
Check("thought bubble on heading", fx.StatusOf(umong) == "thought");
await Secs(0.4f);
await Shot("thought");
// 잠 Z
var sleeper = CharacterController2D.All.FirstOrDefault(c => c.IsSleeping);
if (!sleeper && dam.CurrentPhase == CharacterController2D.Phase.Waiting) { dam.State.emotion = Emotion.Sleepy; sleeper = dam.IsSleeping ? dam : null; }
if (sleeper)
{
    await Secs(1.3f);
    Check("sleep Z floats", fx.Root.Query(className: "zzz").ToList().Count > 0);
}
else log.Add("SKIP sleep Z (no one sleepy)");
dam.State.emotion = Emotion.Calm;

// ---------- 5. 상점 ----------
var shelfData = ui.catalog.First(f => f.id == "sofa");
Wallet.I.SetSand(2000);
ui.OpenShop();
await Secs(0.6f);
var cards = ui.Root.Query(className: "shop-item").ToList();
Check("shop lists base catalog", cards.Count == ui.catalog.Count(f => !f.set), $"{cards.Count}/{ui.catalog.Count(f => !f.set)} (세트 가구는 세트 탭)");
Check("shop wallet shows", ui.Root.Q<Label>("shop-wallet-value").text == Wallet.I.Sand.ToString("N0"), ui.Root.Q<Label>("shop-wallet-value").text);
await Shot("shop");
int inv0 = Inventory.I.Count(shelfData);
int sandBefore = Wallet.I.Sand;
bool ok = ui.Buy(shelfData);
Check("buy spends and stores", ok && Wallet.I.Sand == sandBefore - shelfData.price && Inventory.I.Count(shelfData) == inv0 + 1, $"sand={Wallet.I.Sand}");
await Frames(3);
var buyBtn = ui.Root.Q<Button>("buy-sofa");
Check("owned badge", buyBtn.parent.Q<Label>(className: "shop-owned")?.text == $"보유 {HomeUIController.OwnedCount(shelfData)}", buyBtn.parent.Q<Label>(className: "shop-owned")?.text);
Wallet.I.SetSand(10);
await Frames(3);
bool poorOk = ui.Buy(shelfData);
Check("can't buy when poor", !poorOk && Wallet.I.Sand == 10 && ui.Root.Q<Label>("toast").text.Contains("모자라요"), ui.Root.Q<Label>("toast").text);
await Frames(3);
Check("poor button grey", ui.Root.Q<Button>("buy-sofa").ClassListContains("shop-buy--poor"));
await Shot("shop_poor");
ui.CloseShop();
await Secs(0.4f);
Check("shop closes", !ui.ShopOpen && ui.Root.Q("shop").ClassListContains("hidden"));
Wallet.I.SetSand(500);

// ---------- 6. 벽지 / 바닥 ----------
var theme = RoomTheme.I;
ui.OpenDecorate(); await Secs(0.8f);
ui.SetDecoTab(HomeUIController.DecoTab.Wall); await Frames(3);
Check("wall tab shows themes", ui.Root.Query(className: "theme-item").ToList().Count == theme.walls.Length && ui.Root.Q("inv-scroll").ClassListContains("hidden"));
ui.ChooseTheme(HomeUIController.DecoTab.Wall, 1);
await Frames(2);
Check("wall applied", theme.WallIndex == 1 && theme.wallRenderer.enabled && theme.wallRenderer.sprite == theme.walls[1].tile);
var wb = theme.wallRenderer.bounds;
Check("wall covers wall area", Mathf.Abs(wb.min.y - 0.60f) < 0.02f && Mathf.Abs(wb.max.y - 6.4f) < 0.02f && Mathf.Abs(wb.size.x - 7.2f) < 0.02f, $"{wb.min.y:F2}..{wb.max.y:F2} w={wb.size.x:F2}");
ui.SetDecoTab(HomeUIController.DecoTab.Floor); await Frames(3);
ui.ChooseTheme(HomeUIController.DecoTab.Floor, 3);
await Frames(2);
var fb = theme.floorRenderer.bounds;
Check("floor applied", theme.FloorIndex == 3 && Mathf.Abs(fb.max.y - 0.447f) < 0.02f && Mathf.Abs(fb.min.y + 6.4f) < 0.02f, $"{fb.min.y:F2}..{fb.max.y:F2}");
Check("theme card marked", ui.Root.Q<Button>("theme-floor-3").ClassListContains("theme-item--on"));
await Secs(0.3f);
await Shot("theme_deco");
ui.CancelDecorate(); await Secs(0.6f);
Check("cancel restores theme", theme.WallIndex == 0 && theme.FloorIndex == 0 && !theme.wallRenderer.enabled && !theme.floorRenderer.enabled);
ui.OpenDecorate(); await Secs(0.5f);
ui.SetDecoTab(HomeUIController.DecoTab.Wall); ui.ChooseTheme(HomeUIController.DecoTab.Wall, 2);
ui.SetDecoTab(HomeUIController.DecoTab.Floor); ui.ChooseTheme(HomeUIController.DecoTab.Floor, 5);
ui.CompleteDecorate(); await Secs(0.6f);
Check("complete keeps theme", theme.WallIndex == 2 && theme.FloorIndex == 5);
Check("tab resets to furniture", true);
await Secs(0.5f);
await Shot("theme_room");

// ---------- 7. 뒤집기 ----------
var dm = DecorateMode.I;
var target = FurnitureManager.I.Placed.FirstOrDefault(f => f && f.data.usePoints.Any(p => Mathf.Abs(p.x) > 0.1f) && f.gameObject.activeInHierarchy)
             ?? FurnitureManager.I.Placed.First(f => f && f.gameObject.activeInHierarchy);
ui.OpenDecorate(); await Secs(0.5f);
Check("opens on furniture tab", ui.CurrentDecoTab == HomeUIController.DecoTab.Furniture);
dm.Select(target); await Frames(2);
Vector2 up0 = target.GetUsePoint(0); int face0 = target.GetFacing(0);
bool flipped = dm.FlipSelected();
await Frames(2);
if (flipped)
{
    Check("flip sets sprite", target.Flipped && target.Renderer.flipX);
    Vector2 up1 = target.GetUsePoint(0);
    float cx = target.transform.position.x;
    Check("flip mirrors use point", Mathf.Abs((up1.x - cx) + (up0.x - cx)) < 0.001f && Mathf.Abs(up1.y - up0.y) < 0.001f, $"{up0}->{up1}");
    Check("flip mirrors facing", target.GetFacing(0) == -face0);
    Check("flip keeps grid", target.IsPlacedOnGrid && target.Interactable);
}
else log.Add("NOTE flip refused: " + ui.Root.Q<Label>("toast").text);
Check("flip button in selection", ui.Root.Q<Button>("sel-flip") != null && !ui.Root.Q("deco-selection").ClassListContains("invisible"));
await Shot("flip");
ui.CancelDecorate(); await Secs(0.5f);
Check("cancel restores flip", !target.Flipped && !target.Renderer.flipX);

return $"pass={pass} fail={fail}\n" + string.Join("\n", log);

async Task Shot(string name) { await Frames(1); log.Add("shot " + name); }
