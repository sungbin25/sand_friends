// 선물: 상점 구매 → 가방 → 친구 화면에서 건네기 → 받는 포즈·반응·대사·하트·호감도, 하루 한도, 자는 친구
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using SandFriends;
using SandFriends.UI;

var log = new List<string>();
int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int target = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= target); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }

await Wait.Until(() => Application.isPlaying && GiftSystem.I && Time.frameCount > 10);
await Secs(1f);
var ui = Object.FindAnyObjectByType<HomeUIController>();
var fx = Object.FindAnyObjectByType<HomeFxController>();
var bag = GiftBag.I; var gs = GiftSystem.I; var bal = gs.balance;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
GiftData G(string id) => ui.gifts.First(g => g.id == id);
async Task AwakeOf(CharacterController2D c) { float until = Time.realtimeSinceStartup + 40f; while ((c.IsSleeping || c.IsReacting) && Time.realtimeSinceStartup < until) await Frames(5); }
DustManager.I?.ClearAll();

// ---------- 데이터 ----------
Check("7 gifts with icons", ui.gifts.Length == 7 && ui.gifts.All(g => g.icon), string.Join(",", ui.gifts.Where(g => !g.icon).Select(g => g.id)));
Check("starting flower in bag", bag.Count(G("flower")) == 1);
foreach (var c in CharacterController2D.All)
{
    var cfg = c.config;
    var poses = cfg.giftReactions.Select(r => r.pose).Append(cfg.giftReceivePose).ToList();
    Check($"{cfg.id} gift poses exist", poses.All(cfg.HasPose) && cfg.giftReactions.Length == 3, string.Join(",", poses.Where(p => !cfg.HasPose(p))));
}
Check("tastes", Ch("Umong").config.GetGiftLevel(G("storybook")) == GiftLevel.Loved && Ch("Mongzi").config.GetGiftLevel(G("storybook")) == GiftLevel.Normal && Ch("Dam").config.GetGiftLevel(G("herb_tea")) == GiftLevel.Liked);

// ---------- 상점 선물 탭 ----------
// 친구가 저절로 버는 모래·호감(발견·생산·앨범)은 빼고 센다: 테스트 도중 언제 튀어나올지 모른다
int bgSand = 0, bgAff = 0;
bool Bg(string r) => r == "discover" || r == "produce" || r.StartsWith("album");
Action<int, string> onBgSand = (v, r) => { if (Bg(r)) bgSand += v; };
Action<CharacterController2D, int, string> onBgAff = (c, a, r) => { if (Bg(r) && c.config.id == "Umong") bgAff += a; };
Wallet.I.Changed += onBgSand; AffectionSystem.Gained += onBgAff;
Wallet.I.SetSand(1000); bgSand = 0;
ui.OpenShop(HomeUIController.ShopTab.Gift);
await Secs(0.6f);
Check("gift tab lists gifts", ui.Root.Query<Button>(className: "shop-buy").ToList().Count(b => b.name.StartsWith("buy-gift-")) == 7);
Check("gift tab hint", ui.Root.Q<Label>("shop-hint").text.Contains("가방"));
Check("bag badge", ui.Root.Q<Button>("buy-gift-flower").parent.Q<Label>(className: "shop-owned")?.text == "가방 1");
await Shot("shop_gift");
bool b1 = ui.BuyGift(G("storybook"));
bool b2 = ui.BuyGift(G("cookie"));
bool b3 = ui.BuyGift(G("cookie"));
Check("buy gifts", b1 && b2 && b3 && bag.Count(G("storybook")) == 1 && bag.Count(G("cookie")) == 2 && Wallet.I.Sand - bgSand == 1000 - 80 - 40 - 40, $"sand={Wallet.I.Sand} (저절로 {bgSand})");
Wallet.I.SetSand(10);
Check("can't afford gift", !ui.BuyGift(G("star_candy")) && bag.Count(G("star_candy")) == 0);
ui.SetShopTab(HomeUIController.ShopTab.Furniture); await Frames(2);
Check("furniture tab back", ui.Root.Query(className: "shop-item").ToList().Count == ui.catalog.Count(f => !f.set));
ui.CloseShop(); await Secs(0.4f);
Wallet.I.SetSand(500);

// ---------- 친구 화면 → 선물 버튼 (가상 마우스) ----------
var umong = Ch("Umong");
await AwakeOf(umong);
ui.OpenFriends(); await Secs(0.6f);
var gbtn = ui.Root.Q<Button>("gift-umong");
Check("friend card gift button", gbtn != null);
Check("gift taste row hidden", ui.Root.Query<Label>(className: "friend-val--hidden").ToList().Any());
var oldBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
var oldBg = InputSystem.settings.backgroundBehavior;
InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
var mouse = InputSystem.AddDevice<Mouse>("GiftTestMouse");
void Send(Vector2 p, bool down) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down)); }
try
{
    var wb = ui.Root.Q<Button>("gift-umong").worldBound;
    float k = Screen.height / ui.Root.layout.height;
    Vector2 sp = new Vector2(wb.center.x * k, Screen.height - wb.center.y * k);
    Send(sp, false); await Frames(2); Send(sp, true); await Frames(4); Send(sp, false); await Frames(4);
}
finally
{
    InputSystem.RemoveDevice(mouse);
    InputSystem.settings.editorInputBehaviorInPlayMode = oldBehavior;
    InputSystem.settings.backgroundBehavior = oldBg;
}
await Secs(0.4f);
if (!ui.GiftPickerOpen)
{
    // 에디터가 뒤에 있으면 가상 마우스가 UI 패널까지 가지 않는다: 버튼 연결만 확인
    log.Add("NOTE virtual click did not reach UI; submitting the button directly");
    using (var ev = NavigationSubmitEvent.GetPooled()) { var b = ui.Root.Q<Button>("gift-umong"); ev.target = b; b.SendEvent(ev); }
    await Secs(0.4f);
}
Check("click opens gift picker", ui.GiftPickerOpen && ui.Root.Q<Label>("gift-title").text.Contains("우몽"), ui.Root.Q<Label>("gift-title").text);
Check("picker lists bag", ui.Root.Query<Button>(className: "gift-item").ToList().Count == bag.Items.Count, $"{ui.Root.Query<Button>(className: "gift-item").ToList().Count}/{bag.Items.Count}");
await Shot("picker");

// ---------- 아주 좋아하는 선물 ----------
int aff0 = umong.State.affection;
float soc0 = umong.State.GetNeed(NeedType.Social);
var results = new List<GiftResult>();
System.Action<CharacterController2D, GiftData, GiftResult> onRecv = (c, g, r) => results.Add(r);
GiftSystem.Received += onRecv;
umong.State.giftsToday = 0; umong.State.giftDay = null;
bool given = ui.GiveGift(umong, G("storybook"));
Check("give closes screens", given && !ui.GiftPickerOpen && !ui.FriendsOpen);
Check("bag decremented", bag.Count(G("storybook")) == 0);
await Frames(3);
Check("gift box flies", fx.ActiveGiftFlies == 1);
await Secs(gs.travelSeconds + 0.1f);
Check("received after travel", results.Count == 1);
var r1 = results.LastOrDefault();
Check("loved result", r1.level == GiftLevel.Loved && r1.counted && r1.hearts == bal.giftHearts[2], $"{r1.level} hearts={r1.hearts}");
Check("loved affection", umong.State.affection == aff0 + bal.giftAffection[2] && r1.affection == bal.giftAffection[2], $"+{umong.State.affection - aff0}");
Check("social up", umong.State.GetNeed(NeedType.Social) >= Mathf.Min(100f, soc0 + bal.giftSocial[2] - 0.5f));
Check("receive pose", umong.motion.CurrentPose == umong.config.GetPose("gift"), umong.motion.CurrentPose?.name);
Check("loved line", umong.config.giftReactions[2].lines.Contains(r1.line), r1.line);
await Frames(10);
Check("bubble shown", fx.Root.Query(className: "bubble--on").ToList().Count > 0);
Check("hearts + aff pop", fx.Root.Query(className: "heart-fx").ToList().Count > 0 && fx.Root.Query(className: "aff-pop").ToList().Count == 1);
await Secs(0.3f);
await Shot("loved_receive");
await Secs(gs.receiveSeconds * 0.9f);
Check("loved react pose", umong.motion.CurrentPose == umong.config.GetPose("cheer"), umong.motion.CurrentPose?.name);
Check("joy emotion", umong.State.emotion == Emotion.Joy);
Check("taste revealed", umong.State.knownGiftTastes.Contains("storybook") && r1.firstReveal);
await Secs(2f);

// ---------- 하루 한도 ----------
int aff1 = umong.State.affection; bgAff = 0;
var r2 = gs.Give(umong, G("cookie"));
await Secs(gs.travelSeconds + 0.1f);
Check("second gift today not counted", r2.ok && !r2.counted && umong.State.affection - bgAff == aff1 && r2.line == umong.config.giftLimitLine && r2.hearts == 1, r2.line);
await Secs(2.5f);

// ---------- 보통 선물 (담에게 그림책? 없음 → 쿠키는 좋아함) ----------
var mongzi = Ch("Mongzi");
await AwakeOf(mongzi);
mongzi.State.giftsToday = 0; mongzi.State.giftDay = null;
bag.Add(G("record"));
int am = mongzi.State.affection;
var r3 = gs.Give(mongzi, G("record"));
await Secs(gs.travelSeconds + gs.receiveSeconds + 0.1f);
Check("liked gift", r3.level == GiftLevel.Liked && r3.affection == bal.giftAffection[1] && mongzi.State.affection >= am + bal.giftAffection[1] && mongzi.motion.CurrentPose == mongzi.config.GetPose("happy"), $"{r3.level} {mongzi.motion.CurrentPose?.name}");
var dam = Ch("Dam");
await AwakeOf(dam);
dam.State.giftsToday = 0; dam.State.giftDay = null;
bag.Add(G("new_ball"));
int ad = dam.State.affection;
var r4 = gs.Give(dam, G("new_ball"));
await Secs(gs.travelSeconds + gs.receiveSeconds + 0.1f);
Check("normal gift", r4.level == GiftLevel.Normal && r4.affection == bal.giftAffection[0] && dam.State.affection >= ad + bal.giftAffection[0] && dam.motion.CurrentPose == dam.config.GetPose("calm") && !dam.State.knownGiftTastes.Contains("new_ball"), $"{r4.level} {dam.motion.CurrentPose?.name}");
await Secs(2f);

// ---------- 자는 친구 / 없는 선물 ----------
var none = gs.Give(dam, G("star_candy"));
Check("no gift in bag", !none.ok && none.reason.Contains("가방"));
if (dam.CurrentPhase == CharacterController2D.Phase.Waiting) dam.State.emotion = Emotion.Sleepy;
if (dam.IsSleeping)
{
    bag.Add(G("cookie"));
    int before = bag.Count(G("cookie"));
    var zz = gs.Give(dam, G("cookie"));
    Check("sleeping friend refuses", !zz.ok && zz.reason.Contains("자고") && bag.Count(G("cookie")) == before, zz.reason);
}
else log.Add("SKIP sleeping gift (Dam busy)");
dam.State.emotion = Emotion.Calm;

// ---------- 친구 화면·상점에 취향 표시 ----------
ui.OpenFriends(); await Secs(0.7f);
var um = ui.Root.Query(className: "friend-card--umong").First();
Check("friend card shows liked gift", um.Query<Label>(className: "friend-val").ToList().Any(l => l.text.Contains("그림책")));
await Shot("friends");
ui.CloseFriends(); await Secs(0.3f);
ui.OpenShop(HomeUIController.ShopTab.Gift); await Secs(0.5f);
Check("shop shows likers", ui.Root.Q<Button>("buy-gift-storybook").parent.Q<Label>(className: "shop-likes")?.text.Contains("우몽") == true);
ui.CloseShop(); await Secs(0.3f);

Wallet.I.Changed -= onBgSand; AffectionSystem.Gained -= onBgAff;
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
async Task Shot(string n) { await Frames(1); }
