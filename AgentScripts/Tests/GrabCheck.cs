// 잡기: 꾹 눌러 쓰다듬은 뒤 끌면 들림 → 따라옴·흔들림·매달린 대사 → 놓으면 바닥 빈 곳에 착지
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

await Wait.Until(() => Application.isPlaying && CharacterTouch.I && Time.frameCount > 10);
await Secs(1f);
var touch = CharacterTouch.I; var bal = touch.balance;
var fx = Object.FindAnyObjectByType<HomeFxController>();
var cam = Camera.main;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
async Task AwakeOf(CharacterController2D c) { float until = Time.realtimeSinceStartup + 40f; while ((c.IsSleeping || c.IsReacting || c.IsDropping) && Time.realtimeSinceStartup < until) await Frames(5); }
DustManager.I?.ClearAll();

// ---------- 데이터 ----------
foreach (var c in CharacterController2D.All)
{
    var cfg = c.config;
    var held = cfg.GetPose("held");
    Check($"{cfg.id} held pose", held && held.pivot.y / held.rect.height > 0.9f, held ? $"{held.name} pivotY={held.pivot.y / held.rect.height:F2} h={held.bounds.size.y:F2} stand={cfg.GetPose("stand").bounds.size.y:F2}" : "missing");
    Check($"{cfg.id} grab lines", cfg.grabLines.Length >= 3 && cfg.dangleLines.Length >= 2 && cfg.dropLines.Length >= 2 && cfg.HasPose(cfg.landPose));
}

var reactions = new List<(CharacterController2D c, TouchReaction r)>();
System.Action<CharacterController2D, TouchReaction> onR = (c, r) => reactions.Add((c, r));
CharacterTouch.Reacted += onR;
var oldBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
var oldBg = InputSystem.settings.backgroundBehavior;
InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
var mouse = InputSystem.AddDevice<Mouse>("GrabTestMouse");
void Send(Vector2 p, bool down) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down)); }
Vector2 ScreenOf(CharacterController2D c) => cam.WorldToScreenPoint(c.motion.spriteRenderer.bounds.center);
Vector2 W2S(Vector2 w) => cam.WorldToScreenPoint(w);

try
{
    // ---------- 1. 바로 쓸어 넘기면 안 들림 ----------
    var dam = Ch("Dam");
    await AwakeOf(dam);
    Vector2 p0 = ScreenOf(dam);
    Send(p0, false); await Frames(2); Send(p0, true); await Frames(3);
    for (int i = 1; i <= 6; i++) { Send(p0 + new Vector2(30f * i, 10f * i), true); await Frames(1); }
    Send(p0 + new Vector2(180f, 60f), false); await Frames(3);
    Check("quick swipe does not grab", !dam.IsHeld && !reactions.Any(x => x.r.kind == TouchReactionKind.Grab));
    await Secs(0.5f);

    // ---------- 2. 꾹 누른 뒤 끌면 들림 ----------
    var mongzi = Ch("Mongzi");
    await AwakeOf(mongzi);
    reactions.Clear();
    Vector2 start = ScreenOf(mongzi);
    Send(start, false); await Frames(2); Send(start, true);
    await Secs(bal.longPressSeconds + 0.15f);
    Check("hold still pets first", reactions.Any(x => x.c == mongzi && x.r.kind == TouchReactionKind.Pet), $"ptr={Pointer.current?.name} r=[{string.Join(",", reactions.Select(x => x.c.config.id + ":" + x.r.kind))}] reacting={mongzi.IsReacting} phase={mongzi.CurrentPhase}");
    Vector2 hand = start;
    float dir = mongzi.transform.position.x > 0f ? -1f : 1f;   // 벽 반대쪽으로 끈다
    for (int i = 0; i < 8; i++) { hand += new Vector2(18f * dir, 22f); Send(hand, true); await Frames(1); }
    await Frames(2);
    Check("drag after hold grabs", mongzi.IsHeld && touch.Holding == mongzi);
    var grab = reactions.LastOrDefault(x => x.c == mongzi && x.r.kind == TouchReactionKind.Grab);
    Check("grab line", grab.c == mongzi && (mongzi.config.grabLines.Contains(grab.r.line) || mongzi.config.grabLinesClose.Contains(grab.r.line)), grab.r.line);
    Check("held pose", mongzi.motion.CurrentPose == mongzi.config.GetPose("held"), mongzi.motion.CurrentPose?.name);
    Check("phase paused", mongzi.CurrentPhase == CharacterController2D.Phase.Event);
    Check("grab emotion joy", mongzi.State.emotion == Emotion.Joy);
    Check("held on top", mongzi.motion.spriteRenderer.sortingOrder >= 30000);
    await Frames(10);
    Vector2 handW = cam.ScreenToWorldPoint(new Vector3(hand.x, hand.y, -cam.transform.position.z));
    var head = mongzi.HeadWorld;
    Check("hangs from the hand", Mathf.Abs(head.x - handW.x) < 0.4f && Mathf.Abs(head.y - handW.y) < 0.5f, $"head=({head.x:F2},{head.y:F2}) hand=({handW.x:F2},{handW.y:F2})");

    // 빠르게 옆으로 끌면 흔들린다
    for (int i = 0; i < 6; i++) { hand += new Vector2(45f * dir, 0f); Send(hand, true); await Frames(1); }
    await Frames(2);
    float sw = mongzi.motion.swing;
    Check("swings when dragged", Mathf.Abs(sw) > 6f, $"swing={sw:F1}");
    Check("speech bubble", fx.Root.Query(className: "bubble--on").ToList().Count > 0);
    await Secs(0.3f);
    await Shot("held");

    // 오래 들고 있으면 한마디
    reactions.Clear();
    await Secs(touch.dangleLineSeconds + 0.3f);
    var dangle = reactions.FirstOrDefault(x => x.c == mongzi && x.r.kind == TouchReactionKind.Dangle);
    Check("dangle line", dangle.c == mongzi && mongzi.config.dangleLines.Contains(dangle.r.line), dangle.r.line);

    // ---------- 3. 놓으면 착지 ----------
    reactions.Clear();
    Send(hand, false); await Frames(2);
    var drop = reactions.FirstOrDefault(x => x.c == mongzi && x.r.kind == TouchReactionKind.Drop);
    log.Add($"  pre-release ptr={Pointer.current?.name} holding={touch.Holding?.config.id} r=[{string.Join(",", reactions.Select(x => x.c.config.id + ":" + x.r.kind))}]");
    Check("release drops", !mongzi.IsHeld && touch.Holding == null && drop.c == mongzi && mongzi.config.dropLines.Contains(drop.r.line), drop.r.line);
    Check("falling", mongzi.IsDropping);
    await Wait.Until(() => !mongzi.IsDropping);
    await Frames(2);
    var g = RoomGrid.I;
    Vector2 feet = mongzi.transform.position;
    Check("lands on floor", g.WorldRect.Contains(feet), $"{feet}");
    Check("lands on free cell", g.IsFreeWorld(feet));
    Check("back to waiting", mongzi.CurrentPhase == CharacterController2D.Phase.Waiting);
    Check("land pose", mongzi.motion.CurrentPose == mongzi.config.GetPose("excited"), mongzi.motion.CurrentPose?.name);
    Check("swing reset", mongzi.motion.swing == 0f);
    await Secs(2.5f);
    Check("resumes life", !mongzi.IsReacting);

    // ---------- 4. 행동 중에 들면 가구를 놓는다 ----------
    var umong = Ch("Umong");
    float until = Time.realtimeSinceStartup + 40f;
    Time.timeScale = 4f;
    while (!(umong.CurrentPhase == CharacterController2D.Phase.Interacting && umong.CurrentPlan.furniture && !umong.IsSleeping) && Time.realtimeSinceStartup < until) await Frames(3);
    Time.timeScale = 1f;
    if (umong.CurrentPhase == CharacterController2D.Phase.Interacting && umong.CurrentPlan.furniture)
    {
        var furn = umong.CurrentPlan.furniture;
        touch.Grab(umong, umong.HeadWorld);
        Check("grab while using releases furniture", umong.IsHeld && !furn.IsUsedBy(umong));
        Check("umong embarrassed", umong.State.emotion == Emotion.Embarrassed || AffectionSystem.I.Stage(umong) >= umong.config.grabCloseFromStage);
        await Secs(0.4f);
        await Shot("umong_held");
        // 벽 높이에서 놓아도 바닥으로
        umong.HoldAt(new Vector2(0f, 5f)); await Secs(0.4f);
        touch.Drop();
        await Wait.Until(() => !umong.IsDropping);
        Check("drop from wall lands on floor", g.WorldRect.Contains(umong.transform.position) && g.IsFreeWorld(umong.transform.position), $"{(Vector2)umong.transform.position}");
    }
    else log.Add("SKIP grab while using (umong never used furniture)");

    // ---------- 5. 자는 친구는 안 들림 ----------
    await AwakeOf(dam);
    while (dam.CurrentPhase != CharacterController2D.Phase.Waiting && Time.realtimeSinceStartup < until + 30f) await Frames(3);
    if (dam.CurrentPhase == CharacterController2D.Phase.Waiting) dam.SetEmotion(Emotion.Sleepy, 5f);
    if (dam.IsSleeping)
    {
        reactions.Clear();
        Vector2 d0 = ScreenOf(dam);
        Send(d0, false); await Frames(2); Send(d0, true);
        await Secs(bal.longPressSeconds + 0.15f);
        for (int i = 1; i <= 6; i++) { Send(d0 + new Vector2(25f * i, 25f * i), true); await Frames(1); }
        Send(d0 + new Vector2(150f, 150f), false); await Frames(3);
        Check("sleeping friend not grabbed", !dam.IsHeld && !reactions.Any(x => x.r.kind == TouchReactionKind.Grab));
    }
    else log.Add("SKIP sleeping grab");
    dam.SetEmotion(Emotion.Calm, 0f);
}
finally
{
    Time.timeScale = 1f;
    if (touch.Holding) touch.Drop();
    CharacterTouch.Reacted -= onR;
    InputSystem.RemoveDevice(mouse);
    InputSystem.settings.editorInputBehaviorInPlayMode = oldBehavior;
    InputSystem.settings.backgroundBehavior = oldBg;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
async Task Shot(string n) { await Frames(1); }
