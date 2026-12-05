// 첫날 프롤로그: 타임라인, 숨김·차단, R1 찰칵, 끝난 뒤 복귀, 건너뛰기
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && PrologueController.I && AlbumSystem.I && Time.frameCount > 20);
var pr = PrologueController.I; var al = AlbumSystem.I;
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
var friends = new[] { umong, mongzi, dam };
var captured = new List<string>(); Action<AlbumEntry> onCap = e => captured.Add(e.id); AlbumSystem.Captured += onCap;
var sounds = new List<string>(); Action<string> onSnd = s => sounds.Add(s); PrologueController.Sound += onSnd;
bool? finishedSkipped = null; Action<bool> onFin = s => finishedSkipped = s; PrologueController.Finished += onFin;
string Bubble(CharacterController2D c) => ui.Root.Query<VisualElement>(className: "bubble--" + c.config.id.ToLowerInvariant()).ToList().Select(b => b.Q<Label>(className: "bubble-text")?.text).FirstOrDefault();
bool BubbleOn(CharacterController2D c) => ui.Root.Query<VisualElement>(className: "bubble--" + c.config.id.ToLowerInvariant()).ToList().Any(b => b.ClassListContains("bubble--on"));
List<SpriteRenderer> FurnRenderers() => FurnitureManager.I.Placed.Where(f => f).SelectMany(f => f.GetComponentsInChildren<SpriteRenderer>(true)).ToList();
float camLeft = Camera.main.ViewportToWorldPoint(new Vector3(0, 0.5f, 0)).x;
string FacingOf(CharacterController2D c) => typeof(SpriteMotionController).GetField("_facing", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(c.motion)?.ToString();

try
{
    // ---------- 1. Home을 바로 열면 재생하지 않음 (기존 흐름) ----------
    Check("not played without title", !PrologueController.Active && !pr.Skipped);
    await Secs(3f);
    Check("R1 by first-run when no prologue", al.IsUnlocked("R1"));

    // ---------- 2. 재생 시작: 빈방, 숨긴 HUD, 건너뛰기 ----------
    al.ResetAll(); captured.Clear();
    int furnVisibleBefore = FurnRenderers().Count(r => r.enabled);
    pr.Play();
    await Frames(3);
    Check("active", PrologueController.Active);
    Check("friends scripted", friends.All(c => c.IsScripted && c.CurrentPhase == CharacterController2D.Phase.Event));
    Check("friends offscreen left", friends.All(c => c.transform.position.x < camLeft), $"camLeft={camLeft:F2} x={string.Join(",", friends.Select(c => c.transform.position.x.ToString("F2")))}");
    Check("furniture hidden", furnVisibleBefore > 0 && FurnRenderers().All(r => !r.enabled), $"{furnVisibleBefore}");
    Check("hud hidden class", ui.Root.Q("home").ClassListContains("home--prologue"));
    Check("nav disabled", !ui.Root.Q("nav").enabledSelf);
    Check("skip visible", !ui.Root.Q("prologue-skip").ClassListContains("hidden"));

    // 터치·생산·앨범 판정이 쉰다
    int sand0 = Wallet.I.Sand;
    await Secs(1.0f);
    al.Poll();
    Check("R1 not unlocked during prologue", !al.IsUnlocked("R1"));
    Check("save blocked during prologue", !SaveSystem.I.Save());

    // ---------- 3. 0–5초: 문소리, 몽지 입장 ----------
    await Wait.Until(() => pr.Elapsed >= 3.6f);
    Check("door + steps first", sounds.IndexOf("door") >= 0 && sounds.IndexOf("door") < sounds.IndexOf("hop"), string.Join(",", sounds.Take(6)));
    Check("mongzi at center", Mathf.Abs(mongzi.transform.position.x) < 0.05f, $"{mongzi.transform.position.x:F2}");
    Check("mongzi faces door", FacingOf(mongzi) == "-1", FacingOf(mongzi));
    Check("mongzi line", Bubble(mongzi) == "나 먼저 들어왔다!" && BubbleOn(mongzi), Bubble(mongzi));
    Check("umong/dam still outside", umong.transform.position.x < camLeft && dam.transform.position.x < camLeft);

    // ---------- 4. 5–8초: 우몽이 문가에서 망설이다 들어옴 ----------
    await Wait.Until(() => pr.Elapsed >= 5.9f);
    Check("umong pauses at door", umong.transform.position.x > camLeft && umong.transform.position.x < camLeft + 2.2f && umong.motion.CurrentPose == umong.config.GetPose("nervous"), $"{umong.transform.position.x:F2}");
    await Wait.Until(() => pr.Elapsed >= 7.4f);
    Check("umong at left", Mathf.Abs(umong.transform.position.x + pr.spacing) < 0.05f);
    Check("umong line", Bubble(umong) == "여기가… 우리 방이야?", Bubble(umong));

    // ---------- 5. 8–10초: 담이 마지막으로 옆에 섬 ----------
    await Wait.Until(() => pr.Elapsed >= 9.6f);
    Check("dam at right", Mathf.Abs(dam.transform.position.x - pr.spacing) < 0.05f && Mathf.Abs(dam.transform.position.y - pr.lineY) < 0.05f);
    Check("dam line", Bubble(dam) == "응. 이제 우리 집이야.", Bubble(dam));
    Check("order umong < mongzi < dam", umong.transform.position.x < mongzi.transform.position.x && mongzi.transform.position.x < dam.transform.position.x);
    Check("no capture yet", captured.Count == 0);

    // ---------- 6. 10–12초: 찰칵 R1 ----------
    await Wait.Until(() => captured.Count > 0 || pr.Elapsed > 11.5f);
    Check("R1 captured at ~10.8s", captured.SequenceEqual(new[] { "R1" }) && pr.Elapsed > 10.5f && pr.Elapsed < 11.2f, $"t={pr.Elapsed:F2} {string.Join(",", captured)}");
    Check("shutter sound", sounds.Contains("shutter"));
    Check("hud back for fly", !ui.Root.Q("home").ClassListContains("home--prologue") && ui.Root.Q("nav").enabledSelf);
    Check("fly to album", ui.AlbumFlyActive);
    Check("album reward only", Wallet.I.Sand - sand0 == al.data.rewardDaily, $"{Wallet.I.Sand - sand0}");
    Check("still scripted while flying", friends.All(c => c.IsScripted));

    // ---------- 7. 끝: 방 조작 시작 ----------
    await Wait.Until(() => !PrologueController.Active);
    Check("finished ~12.4s", pr.Elapsed >= 12.3f && pr.Elapsed < 12.8f && finishedSkipped == false, $"{pr.Elapsed:F2}");
    Check("paper sound", sounds.Contains("paper"));
    Check("friends free", friends.All(c => !c.IsScripted && c.CurrentPhase == CharacterController2D.Phase.Waiting));
    Check("prologue done flag", SaveSystem.I.PrologueDone);
    Check("skip hidden", ui.Root.Q("prologue-skip").ClassListContains("hidden"));
    await Secs(0.7f);
    var furn = FurnRenderers();
    Check("furniture back", furn.Count(r => r.enabled) == furnVisibleBefore && furn.All(r => Mathf.Abs(r.color.a - 1f) < 0.01f), $"{furn.Count(r => r.enabled)}/{furnVisibleBefore}");
    await Secs(1.0f);
    Check("greet hint toast", ui.Root.Q<Label>("toast").text == PrologueController.GreetHint && ui.Root.Q("toast").ClassListContains("toast--on"), ui.Root.Q<Label>("toast").text);
    Check("NEW badge", !ui.Root.Q("nav-album-new").ClassListContains("hidden"));

    // ---------- 8. 건너뛰기 ----------
    al.ResetAll(); captured.Clear(); finishedSkipped = null; SaveSystem.I.PrologueDone = false;
    pr.Play();
    await Secs(4.2f);
    var skipBtn = ui.Root.Q<Button>("prologue-skip");
    using (var ev = new NavigationSubmitEvent { target = skipBtn }) skipBtn.SendEvent(ev);
    await Frames(3);
    Check("skip ends", !PrologueController.Active && finishedSkipped == true && pr.Skipped);
    Check("skip unlocks R1 without capture", al.IsUnlocked("R1") && captured.Count == 0);
    Check("skip marks done", SaveSystem.I.PrologueDone);
    Check("skip final line-up", Mathf.Abs(umong.transform.position.x + pr.spacing) < 0.05f && Mathf.Abs(mongzi.transform.position.x) < 0.1f && Mathf.Abs(dam.transform.position.x - pr.spacing) < 0.05f);
    Check("skip furniture shown", FurnRenderers().Count(r => r.enabled) == furnVisibleBefore);
    Check("skip ui normal", !ui.Root.Q("home").ClassListContains("home--prologue") && ui.Root.Q("prologue-skip").ClassListContains("hidden"));
    await Secs(1.0f);
    Check("skip greet hint", ui.Root.Q<Label>("toast").text == PrologueController.GreetHint, ui.Root.Q<Label>("toast").text);
}
finally
{
    AlbumSystem.Captured -= onCap; PrologueController.Sound -= onSnd; PrologueController.Finished -= onFin;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
