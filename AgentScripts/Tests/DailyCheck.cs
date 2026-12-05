// 매일: 출석 도장 7칸·보물상자, 오늘의 부탁, 별 보너스, 별로 사는 고급 가구, 날짜 넘김, 저장 왕복.
// 뒤로가기 순서, 첫 구매·첫 꾸미기 안내, 다듬은 UI(꾸미기 제목·꺼짐 토글·상점 탭 아이콘).
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && DailySystem.I && SaveSystem.I && Time.frameCount > 20);
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
await Wait.Until(() => ui.Root != null && ui.Root.Q("hud-daily") != null && CharacterController2D.All.Count >= 3);
await Secs(1f);
if (ui.OfflineOpen) ui.ClaimOffline();
var ds = DailySystem.I;
void Click(string name) { var b = ui.Root.Q<Button>(name); using (var ev = new NavigationSubmitEvent { target = b }) b.SendEvent(ev); }
bool Hidden(string name) => ui.Root.Q(name).ClassListContains("hidden");
string Toast() => ui.Root.Q<Label>("toast").text;
void Fire(string method, params object[] args) => typeof(DailySystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ds, args);
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
ds.Begin(null); ds.dayOffset = 0;

// ---------- 1. 시작 상태 ----------
Check("josa", DailySystem.Josa("우몽", "이", "가") == "이" && DailySystem.Josa("몽지", "이", "가") == "가" && DailySystem.Josa("담", "을", "를") == "을");
var reqs = ds.Requests;
Check("three requests, one per friend", reqs.Count == 3 && reqs.Select(r => r.characterId).Distinct().Count() == 3, string.Join(",", reqs.Select(r => $"{r.characterId}:{r.kind}:{r.param}")));
string sig = string.Join("|", reqs.Select(r => $"{r.characterId}{r.kind}{r.param}{r.need}"));
ds.Begin(null);
Check("same day same requests", string.Join("|", ds.Requests.Select(r => $"{r.characterId}{r.kind}{r.param}{r.need}")) == sig);
{
    int bad = 0, behaviorDays = 0;
    for (int d = 0; d < 60; d++)
    {
        ds.dayOffset = d; ds.EnsureToday();
        var rs = ds.Requests;
        if (rs.Count(r => r.kind == DailySystem.Kind.Touch) > 1 || rs.Count(r => r.kind == DailySystem.Kind.Gift) > 1) bad++;
        if (rs.Any(r => r.kind == DailySystem.Kind.Behavior)) behaviorDays++;
    }
    ds.dayOffset = 0; ds.Begin(null);
    Check("no repeated touch/gift in a day (60 days)", bad == 0 && behaviorDays >= 50, $"bad={bad} behaviorDays={behaviorDays}");
}
Check("behavior requests use furniture behaviors", ds.Requests.Where(r => r.kind == DailySystem.Kind.Behavior).All(r => DailySystem.FurnitureFor(DailySystem.FindBehavior(r.param)) != null));
Check("can stamp, dot on", ds.CanStamp && ds.HasClaimable);
await Frames(2);
Check("red dot visible", !Hidden("hud-daily-dot"));
Check("no auto-open on first day", !ds.ShouldAutoOpen);
var gear = ui.Root.Q("hud-settings").worldBound; var cal = ui.Root.Q("hud-daily").worldBound;
Check("calendar under gear", Mathf.Abs(cal.center.x - gear.center.x) < 1f && cal.yMin > gear.yMax, $"{gear} {cal}");

// ---------- 2. 도장 ----------
ui.OpenDaily(); await Secs(0.35f);
Check("daily opens", ui.DailyOpen && !Hidden("daily") && ui.Root.Query(className: "stamp-cell").ToList().Count == 7);
Check("today cell highlighted", ui.Root.Q("stamp-0").ClassListContains("stamp-cell--today"));
Check("chest cell", ui.Root.Q("stamp-6").ClassListContains("stamp-cell--chest") && ui.Root.Q("stamp-6").Q(className: "stamp-icon--chest") != null);
Check("request cards", ui.Root.Query(className: "request-card").ToList().Count == 3);
int sand0 = Wallet.I.Sand, stars0 = Wallet.I.Stars;
Click("stamp-btn"); await Frames(2);
Check("stamp 1: +50 sand", Wallet.I.Sand - sand0 == 50 && ds.StampsShown == 1 && !ds.CanStamp, $"{Wallet.I.Sand - sand0}");
Check("stamp mark drawn", ui.Root.Q("stamp-mark-0") != null && ui.Root.Q("stamp-0").ClassListContains("stamp-cell--done"));
Check("button says tomorrow", !ui.Root.Q<Button>("stamp-btn").enabledSelf && ui.Root.Q<Label>("stamp-btn-label").text == "내일 또 만나요");
Check("stamp toast", Toast().StartsWith("도장 꾹!"), Toast());
Check("no second stamp", !ui.StampToday() && ds.StampsShown == 1);

// ---------- 3. 날짜 넘김 ----------
ds.dayOffset = 1; ds.EnsureToday(); await Frames(2);
Check("next day: can stamp", ds.CanStamp && ds.StampsShown == 1);
string sig2 = string.Join("|", ds.Requests.Select(r => $"{r.characterId}{r.kind}{r.param}{r.need}"));
Check("next day: new requests", ds.Requests.Count == 3 && ds.Requests.All(r => r.progress == 0 && !r.claimed));
Check("auto-open from day 2", ds.ShouldAutoOpen);
ui.CloseDaily();
await Secs(1.2f);
Check("auto-opened once", ui.DailyOpen && !ds.ShouldAutoOpen);
ui.StampToday(); await Frames(2);
Check("stamp 2: +1 star", Wallet.I.Stars - stars0 == 1 && ui.Root.Q<Label>("hud-star-value").text == (stars0 + 1).ToString());
int gifts0 = GiftBag.I.Items.Sum(e => e.count);
for (int d = 2; d < 7; d++) { ds.dayOffset = d; ds.EnsureToday(); sand0 = Wallet.I.Sand; stars0 = Wallet.I.Stars; ui.StampToday(); await Frames(1); if (d == 3) Check("stamp 4: gift", GiftBag.I.Items.Sum(e => e.count) == gifts0 + 1); }
Check("stamp 7: chest +200 +3 stars", Wallet.I.Sand - sand0 == 200 && Wallet.I.Stars - stars0 == 3 && ds.Cards == 1 && ds.StampsShown == 7, $"{Wallet.I.Sand - sand0} {Wallet.I.Stars - stars0}");
Check("chest toast", Toast().Contains("보물상자"), Toast());
ds.dayOffset = 7; ds.EnsureToday(); ui.RefreshDaily();
Check("day 8: new card", ds.StampsShown == 0 && ds.CanStamp && ui.Root.Q<Label>("stamp-card-no").text.StartsWith("2번째"));

// ---------- 4. 오늘의 부탁 ----------
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
ds.SetRequestsForTest(new[] {
    new DailySystem.Request { kind = DailySystem.Kind.Touch, characterId = "Mongzi", need = 3 },
    new DailySystem.Request { kind = DailySystem.Kind.Gift, characterId = "Dam" },
    new DailySystem.Request { kind = DailySystem.Kind.Behavior, characterId = "Umong", param = "U003" },
});
ui.RefreshDaily(); await Frames(1);
Check("touch text", ds.Describe(ds.Requests[0]) == "오늘은 많이 쓰다듬어 줬으면 좋겠대요" && ds.Hint(ds.Requests[0]).Contains("(0/3)"));
Check("behavior text", ds.Describe(ds.Requests[2]) == "오늘은 독서를 하고 싶대요", ds.Describe(ds.Requests[2]));
var reading = DailySystem.FindBehavior("U003"); var readFurn = DailySystem.FurnitureFor(reading);
Check("behavior hint names furniture", ds.Hint(ds.Requests[2]).StartsWith(readFurn.displayName), ds.Hint(ds.Requests[2]));
var done = new List<string>(); Action<DailySystem.Request> onDone = r => done.Add(r.characterId); DailySystem.RequestDone += onDone;
try
{
    var dummy = new TouchReaction();
    Fire("OnTouch", umong, dummy);
    Check("other friend's touch ignored", ds.Requests[0].progress == 0);
    Fire("OnTouch", mongzi, dummy); Fire("OnTouch", mongzi, dummy);
    Check("touch progress 2/3", ds.Requests[0].progress == 2 && !ds.Requests[0].Done);
    Fire("OnTouch", mongzi, dummy);
    Check("touch done", ds.Requests[0].Done && done.SequenceEqual(new[] { "Mongzi" }));
    await Frames(1);
    Check("done toast", Toast().Contains("몽지의 부탁을 들어줬어요"), Toast());
    Fire("OnTouch", mongzi, dummy);
    Check("no over-count", ds.Requests[0].progress == 3 && done.Count == 1);
    Fire("OnBehavior", umong, DailySystem.FindBehavior("U005"));
    Check("wrong behavior ignored", !ds.Requests[2].Done);
    Fire("OnBehavior", umong, reading);
    Fire("OnGift", dam, SaveSystem.I.giftCatalog[0]);
    Check("all three done", ds.Requests.All(r => r.Done) && done.Count == 3);
}
finally { DailySystem.RequestDone -= onDone; }
await Frames(1);
ui.RefreshDaily(); await Frames(1);
Check("claim buttons", ui.Root.Q<Button>("request-claim-0") != null && ui.Root.Q<Button>("request-claim-2") != null);
Check("dot on for claimable", !Hidden("hud-daily-dot"));
sand0 = Wallet.I.Sand; int aff0 = mongzi.State.affection;
Click("request-claim-0"); await Frames(2);
Check("claim touch: +40, heart +3", Wallet.I.Sand - sand0 == 40 && mongzi.State.affection - aff0 == 3 && ds.Requests[0].claimed, $"{Wallet.I.Sand - sand0} {mongzi.State.affection - aff0}");
Check("claimed card", ui.Root.Q("request-0").ClassListContains("request-card--claimed") && ui.Root.Q<Button>("request-claim-0") == null);
Check("bonus locked", !ui.Root.Q<Button>("daily-bonus-btn").enabledSelf && !ds.ClaimBonus());
ui.ClaimRequest(1); ui.ClaimRequest(2); await Frames(2);
Check("bonus unlocked", ui.Root.Q<Button>("daily-bonus-btn").enabledSelf && ds.CanClaimBonus);
stars0 = Wallet.I.Stars;
Click("daily-bonus-btn"); await Frames(2);
Check("bonus +1 star", Wallet.I.Stars - stars0 == 1 && ds.BonusClaimed && Hidden("daily-bonus-btn"));
Check("double claim blocked", !ds.Claim(0) && !ds.ClaimBonus());

// ---------- 5. 저장 왕복 ----------
var cap = ds.Capture();
var json = JsonUtility.ToJson(cap);
ds.Begin(JsonUtility.FromJson<DailySave>(json));
Check("save roundtrip", ds.Cards == 1 && ds.BonusClaimed && ds.Requests.Count == 3 && ds.Requests.All(r => r.claimed) && ds.Requests[2].param == "U003", json.Length.ToString());
var sd = new SaveData();
Check("old save has default daily", sd.daily != null && sd.daily.lastStampDay == -1 && JsonUtility.FromJson<SaveData>("{\"sand\":5}").daily.lastStampDay == -1);

// ---------- 6. 별로 사는 고급 가구 ----------
var cat = SaveSystem.I.furnitureCatalog;
var mirror = cat.First(f => f.id == "mirror"); var piano = cat.First(f => f.id == "piano");
Check("star items", mirror.starPrice == 2 && piano.starPrice == 6 && cat.First(f => f.id == "rocking_chair").starPrice == 3 && cat.Count(f => f.starPrice > 0) == 3);
Wallet.I.SetStars(1); int sandB = Wallet.I.Sand; int invM = Inventory.I.Count(mirror);
Check("not enough stars", !ui.Buy(mirror) && Toast().StartsWith("별이 1개 모자라요") && Wallet.I.Sand == sandB, Toast());
Wallet.I.AddStars(2, "test");
Check("buy with stars", ui.Buy(mirror) && Wallet.I.Stars == 1 && Wallet.I.Sand == sandB && Inventory.I.Count(mirror) == invM + 1);
ui.OpenShop(); await Frames(3);
var mb = ui.Root.Q<Button>("buy-mirror");
Check("shop star price", mb != null && mb.ClassListContains("shop-buy--star") && mb.Q<Label>(className: "shop-buy-price").text == "2" && mb.ClassListContains("shop-buy--poor"));
Check("shop tab icons", ui.Root.Q("tab-shop-furniture").Q(className: "tab-icon--furniture") != null && ui.Root.Q("tab-shop-gift").Q(className: "tab-icon--gift") != null);
Click("tab-shop-gift"); await Frames(2);
Check("tab still switches", ui.CurrentShopTab == HomeUIController.ShopTab.Gift && ui.Root.Q("tab-shop-gift").ClassListContains("deco-tab--on"));
ui.CloseShop(); await Secs(0.3f);

// ---------- 7. 뒤로가기 ----------
ui.OpenDaily(); await Frames(2);
Check("back closes daily", ui.HandleBack() == "daily" && !ui.DailyOpen);
ui.OpenShop(); await Frames(2);
Check("back closes shop", ui.HandleBack() == "shop" && !ui.ShopOpen);
ui.OpenSettings(); await Frames(2);
ui.AskResetData(); await Frames(2);
Check("back closes confirm first", ui.HandleBack() == "confirm" && !ui.ConfirmOpen && ui.SettingsOpen);
Check("then settings", ui.HandleBack() == "settings" && !ui.SettingsOpen);
await Secs(0.3f);
Check("home: ask to quit", ui.HandleBack() == "quit-ask" && ui.ConfirmOpen && ui.Root.Q<Label>("confirm-no-label").text == "더 놀기");
Check("back again cancels", ui.HandleBack() == "confirm" && !ui.ConfirmOpen);
ui.OpenDecorate(); await Frames(3);
var first = FurnitureManager.I.Placed.FirstOrDefault();
if (first) { DecorateMode.I.Select(first); await Frames(1); Check("back deselects", ui.HandleBack() == "deselect" && DecorateMode.I.Selected == null && DecorateMode.I.Active); }
Check("back in decorate asks", ui.HandleBack() == "decorate-ask" && ui.ConfirmOpen && ui.Root.Q<Label>("confirm-no-label").text == "계속 꾸미기");
ui.AcceptConfirm(); await Frames(3);
Check("confirm cancels decorate", !DecorateMode.I.Active);
ui.OpenAlbum(); await Frames(2); ui.OpenAlbumDetail("R1"); await Frames(2);
if (ui.AlbumDetailOpen) Check("back: detail then album", ui.HandleBack() == "album-detail" && ui.HandleBack() == "album" && !ui.AlbumOpen);
else { ui.CloseAlbum(); }
await Secs(0.3f);
// 실제 Esc 키 (안드로이드 뒤로가기와 같은 입력). 에디터는 창 초점이 없으면 키 입력을 버리므로 입력을 직접 갱신하고 같은 순간에 읽는다
var kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
try
{
    ui.OpenFriends(); await Frames(2);
    kb.MakeCurrent();
    UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
    UnityEngine.InputSystem.InputSystem.Update();
    typeof(HomeUIController).GetMethod("UpdateBack", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
    Check("escape key closes friends", !ui.FriendsOpen && ui.LastBackAction == "friends", ui.LastBackAction);
    UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
    UnityEngine.InputSystem.InputSystem.Update();
}
finally { UnityEngine.InputSystem.InputSystem.RemoveDevice(kb); }
await Secs(0.3f);

// ---------- 8. 다듬은 UI ----------
ui.OpenDecorate(); await Frames(5);
var tb = ui.Root.Q(className: "deco-title-box").worldBound;
Check("deco title compact", tb.height < 210, tb.ToString());
ui.CancelDecorate(); await Frames(3);
ui.OpenSettings(); await Frames(3);
GameSettings.PowerSave = false; ui.RefreshSettings(); await Frames(2);
var knob = ui.Root.Q("set-powersave").Q(className: "set-toggle-knob");
Check("off toggle shows knob", knob.resolvedStyle.display == DisplayStyle.Flex);
Check("on toggle hides knob", ui.Root.Q("set-vibration").Q(className: "set-toggle-knob").resolvedStyle.display == DisplayStyle.None || !GameSettings.Vibration);
ui.CloseSettings(); await Secs(0.3f);

// ---------- 9. 첫 구매·첫 꾸미기 안내 ----------
PrologueController.ClearRoomForNewGame(); await Frames(2);
Wallet.I.Add(500, "test");
Check("guide: shop", ui.GuideStep == "shop", ui.GuideStep);
await Secs(0.6f);
var tip = ui.Root.Q<Label>("guide-tip");
await Wait.Until(() => !tip.ClassListContains("hidden") || Time.frameCount < 0);
var navShop = ui.Root.Q("nav-shop").worldBound;
Check("tip above shop button", !tip.ClassListContains("hidden") && tip.text.Contains("상점") && tip.worldBound.yMax <= navShop.yMin + 20 && ui.Root.Q("nav-shop").ClassListContains("nav-btn--guide"), $"{tip.worldBound} {navShop}");
var cushion = cat.First(f => f.id == "cushion");
ui.Buy(cushion); await Secs(0.5f);
Check("guide: decorate", ui.GuideStep == "decorate");
await Wait.Until(() => tip.text.Contains("놓아") || Time.frameCount < 0);
Check("tip moves to decorate", tip.text.Contains("놓아") && ui.Root.Q("nav-decorate").ClassListContains("nav-btn--guide") && !ui.Root.Q("nav-shop").ClassListContains("nav-btn--guide"));
ui.OpenDecorate(); await Frames(3);
Check("tip hidden while decorating", tip.ClassListContains("hidden"));
ui.PlaceFromInventory(cushion); await Frames(2); ui.CompleteDecorate(); await Frames(3);
Check("guide done after placing", ui.GuideStep == null && tip.ClassListContains("hidden"));
ds.dayOffset = 0;
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
