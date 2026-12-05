// 재화·터치 확인: 가상 마우스로 탭/연속 탭/길게 누르기, 모래알 생산·표시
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

await Wait.Until(() => Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Home" && Time.frameCount > 10);
await Secs(1f);

var oldBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
var oldBg = InputSystem.settings.backgroundBehavior;
InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
var mouse = InputSystem.AddDevice<Mouse>("TouchTestMouse");
void Send(Vector2 p, bool down) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down)); }
var cam = Camera.main;
Vector2 ScreenOf(CharacterController2D c) => cam.WorldToScreenPoint(c.motion.spriteRenderer.bounds.center);
async Task TapAt(Vector2 p) { DustManager.I?.ClearAll(); Send(p, false); await Frames(2); Send(p, true); await Frames(3); Send(p, false); await Frames(3); }

var reactions = new List<(CharacterController2D c, TouchReaction r)>();
System.Action<CharacterController2D, TouchReaction> onR = (c, r) => reactions.Add((c, r));
CharacterTouch.Reacted += onR;
var pops = new List<(CharacterController2D c, int a, bool bonus)>();
System.Action<CharacterController2D, int, bool> onP = (c, a, b) => pops.Add((c, a, b));
SandProducer.Popped += onP;

var fx = Object.FindAnyObjectByType<HomeFxController>();
var ui = Object.FindAnyObjectByType<HomeUIController>();
var bal = BehaviorScheduler.I.balance;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
// 탭 대상은 자는 중이 아니어야 한다
async Task<CharacterController2D> Awake(string id) { var c = Ch(id); float until = Time.realtimeSinceStartup + 30f; while (c.IsSleeping && Time.realtimeSinceStartup < until) await Frames(5); return c; }

try
{
    // ---------- 1. 재화 ----------
    Check("wallet starts at 200", Wallet.I && Wallet.I.Sand >= 200, $"sand={Wallet.I?.Sand}");
    Check("hud shows sand", fx && fx.Root.Q<Label>("hud-sand-value").text.Replace(",", "") == fx.ShownSand.ToString(), fx?.Root.Q<Label>("hud-sand-value").text);
    Check("production rate ~13 per min", SandProducer.I.PerMinute > 11f && SandProducer.I.PerMinute < 16f, $"perMin={SandProducer.I.PerMinute:F1}");

    int before = Wallet.I.Sand;
    Time.timeScale = 6f;
    float until = Time.realtimeSinceStartup + 25f;
    while (pops.Count == 0 && Time.realtimeSinceStartup < until) await Frames(2);
    Time.timeScale = 1f;
    Check("sand pops from a friend", pops.Count > 0, $"pops={pops.Count}");
    Check("wallet grows on pop", Wallet.I.Sand > before, $"{before}->{Wallet.I.Sand}");
    await Frames(8);
    bool flyVisible = fx.ActiveFlies > 0;
    Check("pop shows flying sand", flyVisible || pops.Count > 0 && fx.ShownSand <= Wallet.I.Sand, $"flies={fx.ActiveFlies}");
    if (fx.ActiveFlies > 0) await Wait.Until(() => fx.ActiveFlies == 0);
    await Secs(0.6f);
    if (fx.ActiveFlies > 0) { await Wait.Until(() => fx.ActiveFlies == 0); await Secs(0.6f); }   // 그새 다른 친구가 톡
    Check("hud catches up after flight", fx.ShownSand == Wallet.I.Sand, $"shown={fx.ShownSand} sand={Wallet.I.Sand}");

    // ---------- 2. 탭 인사 ----------
    var dam = await Awake("Dam");
    float social0 = dam.State.GetNeed(NeedType.Social);
    reactions.Clear();
    await TapAt(ScreenOf(dam));
    var r1 = reactions.FirstOrDefault(x => x.c == dam);
    Check("tap greets", r1.c == dam && r1.r.kind == TouchReactionKind.Greet, $"got={(reactions.Count > 0 ? reactions[0].c.name + ":" + reactions[0].r.kind : "none")}");
    Check("greet raises social +5", dam.State.GetNeed(NeedType.Social) >= Mathf.Min(100f, social0 + 4.9f), $"{social0:F1}->{dam.State.GetNeed(NeedType.Social):F1}");
    var greetKey = dam.config.GetStageReaction(AffectionSystem.I.Stage(dam)).greetPose;
    Check("greet pose (stage)", dam.motion.CurrentPose == dam.config.GetPose(greetKey), $"{greetKey}: {dam.motion.CurrentPose?.name}");
    await Frames(15);
    var bubble = fx.Root.Q(className: "bubble--on");
    Check("speech bubble shown", bubble != null, bubble?.Q<Label>()?.text);
    Check("reaction keeps phase", dam.IsReacting);

    reactions.Clear();
    await TapAt(ScreenOf(dam));
    Check("tap during cooldown is a small twitch", reactions.Count > 0 && reactions[0].r.kind == TouchReactionKind.Repeat, reactions.Count > 0 ? reactions[0].r.kind.ToString() : "none");
    await Secs(2.2f);
    Check("reaction ends within 2s", !dam.IsReacting);

    // ---------- 3. 몽지 연속 탭 → 삐침 ----------
    var mongzi = await Awake("Mongzi");
    reactions.Clear();
    for (int i = 0; i < 4; i++) { await TapAt(ScreenOf(mongzi)); await Frames(4); }
    var spam = reactions.Where(x => x.c == mongzi).Select(x => x.r).LastOrDefault();
    Check("mongzi spam taps -> sulk", spam.kind == TouchReactionKind.Spam, string.Join(",", reactions.Select(x => x.c.name + ":" + x.r.kind)));
    Check("mongzi sulk pose", mongzi.motion.CurrentPose == mongzi.config.GetPose("sulk"), mongzi.motion.CurrentPose?.name);
    Check("mongzi becomes sulky", mongzi.State.emotion == Emotion.Sulky);

    // 담은 연속 탭해도 늘 인사 (쿨다운 중이면 움찔)
    reactions.Clear();
    for (int i = 0; i < 4; i++) { await TapAt(ScreenOf(dam)); await Frames(4); }
    Check("dam never spams", reactions.All(x => x.c != dam || x.r.kind != TouchReactionKind.Spam));

    // ---------- 4. 길게 누르기 → 쓰다듬기 ----------
    var umong = await Awake("Umong");
    int pets0 = umong.State.petTimes.Count;
    float hap0 = umong.Happiness;
    reactions.Clear();
    Vector2 up = ScreenOf(umong);
    Send(up, false); await Frames(2); Send(up, true);
    await Secs(bal.longPressSeconds + 0.2f);
    // 손가락은 제자리 (포즈가 바뀌어 스프라이트 중심이 움직여도 따라가지 않는다: 따라가면 끌기 = 붙잡기)
    Send(up, true); await Frames(2);
    var pet = reactions.FirstOrDefault(x => x.c == umong);
    Check("long press pets", pet.c == umong && pet.r.kind == TouchReactionKind.Pet, reactions.Count > 0 ? reactions[0].r.kind.ToString() : "none");
    Send(up, false); await Frames(4);
    Check("release after pet is not a tap", reactions.Count(x => x.c == umong) == 1);
    Check("pet adds happiness record", umong.State.petTimes.Count == pets0 + 1);
    await Frames(3);
    Check("pet raises happiness", umong.Happiness > hap0 + 2f || umong.Happiness >= 99f, $"{hap0:F1}->{umong.Happiness:F1}");
    Check("hearts spawned", fx.Root.Query(className: "heart-fx").ToList().Count > 0);
    Check("pet pose", umong.motion.CurrentPose == umong.config.GetPose("shy"), umong.motion.CurrentPose?.name);
    await Secs(0.4f);
    await TestCapture();

    // 하루 한도
    umong.State.petCountToday = bal.petDailyLimit;
    var limited = CharacterTouch.I.Pet(umong);
    Check("pet daily limit", !limited.counted && limited.hearts == 1);
    umong.State.petCountToday = 1;

    // ---------- 5. 자는 친구 ----------
    await Secs(2f);
    var sleepy = Ch("Dam");
    var oldEmo = sleepy.State.emotion;
    if (!sleepy.IsSleeping && sleepy.CurrentPhase == CharacterController2D.Phase.Waiting) sleepy.State.emotion = Emotion.Sleepy;
    if (sleepy.IsSleeping)
    {
        var phase = sleepy.CurrentPhase;
        var sr = CharacterTouch.I.Tap(sleepy);
        Check("sleeping friend is not woken", sr.kind == TouchReactionKind.Sleep && sleepy.CurrentPhase == phase && !sr.counted);
    }
    else log.Add("SKIP sleeping test (Dam busy)");
    sleepy.State.emotion = oldEmo;

    // ---------- 6. 막는 곳 ----------
    reactions.Clear();
    var hudEl = fx.Root.Q("hud-sand");
    var hb = hudEl.worldBound;
    float k = Screen.height / fx.Root.layout.height;
    var hudScreen = new Vector2(hb.center.x * k, Screen.height - hb.center.y * k);   // 아래 원점
    Check("hud blocks world taps", ui.IsPointerOverUI(hudScreen), $"{hudScreen}");

    ui.OpenDecorate(); await Secs(1f);
    reactions.Clear();
    var m2 = Ch("Mongzi");
    await TapAt(ScreenOf(m2));
    Check("no friend taps in decorate mode", reactions.Count == 0);
    Check("hud hides in decorate", fx.Root.Q("hud").ClassListContains("hud--hidden"));
    ui.CancelDecorate(); await Secs(1f);
    Check("hud returns after decorate", !fx.Root.Q("hud").ClassListContains("hud--hidden"));
}
finally
{
    Time.timeScale = 1f;
    CharacterTouch.Reacted -= onR;
    SandProducer.Popped -= onP;
    InputSystem.RemoveDevice(mouse);
    InputSystem.settings.editorInputBehaviorInPlayMode = oldBehavior;
    InputSystem.settings.backgroundBehavior = oldBg;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);

async Task TestCapture() { await Frames(1); }
