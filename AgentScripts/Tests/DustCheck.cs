// 굴러다니는 먼지: 쌓임 규칙, 디버프, 굴러다님, 가상 마우스 탭으로 치우기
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

await Wait.Until(() => Application.isPlaying && DustManager.I && Time.frameCount > 10);
await Secs(1f);
var dm = DustManager.I; var bal = dm.balance;
var ui = Object.FindAnyObjectByType<HomeUIController>();
var fx = Object.FindAnyObjectByType<HomeFxController>();
dm.ClearAll(); await Secs(0.5f);

// ---------- 규칙 ----------
Check("short absence: no dust", dm.NewDustFor(1.5f) == 0);
Check("4h -> 2", dm.NewDustFor(4f) == 2);   // (4-1)/1.5
Check("cap", dm.NewDustFor(100f) == bal.dustMax);
Check("no penalty when clean", RoomScore.I.Current.cleanliness == 1f);

var c0 = CharacterController2D.All[0];
float h0 = c0.Happiness, rate0 = SandProducer.I.PerMinute;
int toasts = 0; System.Action<int, float> onAcc = (a, h) => toasts++;
DustManager.Accumulated += onAcc;
int added = dm.SimulateAway(8f);
DustManager.Accumulated -= onAcc;
await Frames(3);
Check("8h away -> 4 dust", added == 4 && dm.Count == 4, $"added={added} count={dm.Count}");
Check("accumulated event", toasts == 1);
Check("toast shown", ui.Root.Q<Label>("toast").text.Contains("먼지가 4개"), ui.Root.Q<Label>("toast").text);
Check("happiness penalty (via satisfaction)", Mathf.Approximately(RoomScore.I.SatisfactionOf(c0.config).dust, -4 * bal.satisfactionPerDust * c0.config.dustSensitivity) && c0.Happiness < h0, $"{h0:F1}->{c0.Happiness:F1}");
Check("cleanliness 76%", Mathf.Approximately(RoomScore.I.Current.cleanliness, 0.76f) && SandProducer.I.PerMinute <= rate0, $"{rate0:F1}->{SandProducer.I.PerMinute:F1}");
var hudDust = fx.Root.Q("hud-dust");
Check("hud dust shown", !hudDust.ClassListContains("hidden") && fx.Root.Q<Label>("hud-dust-value").text.StartsWith("먼지 4"), fx.Root.Q<Label>("hud-dust-value").text);

// 자리: 가구 칸 위에는 없다
var g = RoomGrid.I;
bool onFurniture = dm.Bunnies.Any(d => { var f = g.OccupantAt(g.WorldToCell(d.transform.position)); return f && !f.data.flatOnFloor; });
Check("spawned on free floor", !onFurniture);

// ---------- 굴러다님 ----------
var pos0 = dm.Bunnies.Select(d => (Vector2)d.transform.position).ToArray();
var rot0 = dm.Bunnies.Select(d => d.transform.eulerAngles.z).ToArray();
await Secs(4f);
int moved = 0, rolled = 0;
for (int i = 0; i < pos0.Length; i++)
{
    if (((Vector2)dm.Bunnies[i].transform.position - pos0[i]).magnitude > 0.05f) moved++;
    if (Mathf.Abs(Mathf.DeltaAngle(dm.Bunnies[i].transform.eulerAngles.z, rot0[i])) > 5f) rolled++;
}
Check("dust rolls around", moved >= 2 && rolled >= 2, $"moved={moved} rolled={rolled}");
var r = g.WorldRect;
Check("dust stays in room", dm.Bunnies.All(d => r.Contains(d.transform.position)));
await Shot();

// ---------- 가상 마우스 탭으로 치우기 ----------
var oldBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
var oldBg = InputSystem.settings.backgroundBehavior;
InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
var mouse = InputSystem.AddDevice<Mouse>("DustTestMouse");
void Send(Vector2 p, bool down) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down)); }
try
{
    int sand0 = Wallet.I.Sand, bgSand = 0;   // 친구가 저절로 버는 모래(발견·생산·앨범)는 빼고 센다
    System.Action<int, string> onBg = (v, r) => { if (r == "discover" || r == "produce" || r.StartsWith("album")) bgSand += v; };
    Wallet.I.Changed += onBg;
    var reactions = 0; System.Action<CharacterController2D, TouchReaction> onR = (c, t) => reactions++;
    CharacterTouch.Reacted += onR;
    // 친구와 겹치지 않는 먼지를 고른다
    // (친구 그림에 가려진 먼지는 친구가 탭을 받으므로, 어떤 친구 그림과도 겹치지 않는 먼지)
    float Clear(DustBunny d) => CharacterController2D.All.Min(c => { var bb = c.motion.spriteRenderer.bounds; bb.Expand(0.3f); return bb.Contains(new Vector3(d.transform.position.x, d.transform.position.y, bb.center.z)) ? -1f : ((Vector2)bb.ClosestPoint(d.transform.position) - (Vector2)d.transform.position).magnitude; });
    var target = dm.Bunnies.OrderByDescending(Clear).First();
    Vector2 sp = Camera.main.WorldToScreenPoint(target.transform.position);
    Send(sp, false); await Frames(2); Send(sp, true); await Frames(3); Send(sp, false); await Frames(3);
    CharacterTouch.Reacted -= onR;
    Check("tap clears dust", dm.Count == 3 && target.Clearing, $"count={dm.Count}");
    Check("tap on dust is not a friend tap", reactions == 0);
    Wallet.I.Changed -= onBg;
    Check("clear reward", Wallet.I.Sand - bgSand == sand0 + bal.dustClearReward, $"{sand0}->{Wallet.I.Sand} (저절로 {bgSand})");
    await Frames(4);
    Check("clear fx", fx.Root.Query(className: "sparkle-fx--small").ToList().Count > 0 && fx.ActiveFlies > 0);
    await Secs(0.5f);
    Check("dust object removed", target == null);
    Check("penalty eased", Mathf.Approximately(RoomScore.I.Current.cleanliness, 0.82f));
}
finally
{
    InputSystem.RemoveDevice(mouse);
    InputSystem.settings.editorInputBehaviorInPlayMode = oldBehavior;
    InputSystem.settings.backgroundBehavior = oldBg;
}

// ---------- 저장 ----------
Check("count saved", SaveSystem.I.Capture().dust == 3);
dm.ClearAll(); await Secs(0.6f);
Check("clear all", dm.Count == 0 && SaveSystem.I.Capture().dust == 0 && fx.Root.Q("hud-dust").ClassListContains("hidden"));
Check("max cap", dm.SimulateAway(100f) == bal.dustMax && dm.SimulateAway(100f) == 0);
dm.ClearAll(); await Secs(0.6f);

return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
async Task Shot() { await Frames(1); }
