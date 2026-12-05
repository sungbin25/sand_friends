// 설정 화면: 열기/닫기, 소리·진동·절전 저장, 꾸미기·프롤로그 중 숨김, 확인 창, 첫날 다시 보기, 초기화, 타이틀로. 아이콘 버튼 교체.
using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using UnityEngine.SceneManagement; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && PrologueController.I && SaveSystem.I && Time.frameCount > 20);
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
await Wait.Until(() => ui.Root != null && ui.Root.Q("hud-settings") != null);
await Frames(5);
void Click(string name) { var b = ui.Root.Q<Button>(name); using (var ev = new NavigationSubmitEvent { target = b }) b.SendEvent(ev); }
bool Hidden(string name) => ui.Root.Q(name).ClassListContains("hidden");
// 원래 환경 설정을 기억해 두었다가 되돌린다
float bgm0 = GameSettings.Bgm, sfx0 = GameSettings.Sfx; bool bm0 = GameSettings.BgmMuted, sm0 = GameSettings.SfxMuted, vib0 = GameSettings.Vibration, ps0 = GameSettings.PowerSave;
int changed = 0; Action onCh = () => changed++; GameSettings.Changed += onCh;
try
{
    // ---------- 1. 설정 버튼 ----------
    var gear = ui.Root.Q("hud-settings");
    Check("gear visible top-right", !Hidden("hud-settings") && gear.worldBound.width > 60 && gear.worldBound.xMax > ui.Root.worldBound.width - 120 && gear.worldBound.yMin < 200, gear.worldBound.ToString());
    var hud = ui.Root.Q("hud");
    Check("gear does not overlap hud", !gear.worldBound.Overlaps(hud.worldBound) || hud.worldBound.xMax < gear.worldBound.xMin, $"{hud.worldBound}");
    var c = gear.worldBound.center; var sp = new Vector2(c.x / ui.Root.worldBound.width * Screen.width, Screen.height - c.y / ui.Root.worldBound.height * Screen.height);
    Check("gear blocks room touch", ui.IsPointerOverUI(sp));

    // ---------- 2. 열기 ----------
    ui.OpenShop(); await Frames(2);
    Click("hud-settings"); await Secs(0.35f);
    Check("open", ui.SettingsOpen && !Hidden("settings") && !ui.Root.Q("settings-sheet").ClassListContains("sheet--closed"));
    Check("open closes shop", !ui.ShopOpen);
    Check("version text", ui.Root.Q<Label>("set-version").text.Contains(Application.version));
    var sheet = ui.Root.Q("settings-sheet");
    Check("sheet fits screen", sheet.worldBound.height > 400 && sheet.worldBound.yMin > 0, sheet.worldBound.ToString());
    var actions = new[] { "set-replay", "set-title", "set-reset" }.Select(n => ui.Root.Q(n).worldBound).ToList();
    Check("action buttons laid out", actions.All(r => r.height > 80 && r.width > 400), string.Join(" ", actions));

    // ---------- 3. 소리 ----------
    var bgm = ui.Root.Q<Slider>("set-bgm"); var sfx = ui.Root.Q<Slider>("set-sfx");
    bgm.value = 35; await Frames(1);
    Check("bgm slider saves", Mathf.Abs(GameSettings.Bgm - 0.35f) < 0.001f && ui.Root.Q<Label>("set-bgm-value").text == "35", ui.Root.Q<Label>("set-bgm-value").text);
    sfx.value = 60; await Frames(1);
    Check("sfx slider saves", Mathf.Abs(GameSettings.Sfx - 0.6f) < 0.001f && Mathf.Abs(GameSettings.SfxVolume - 0.6f) < 0.001f);
    Click("set-bgm-mute"); await Frames(1);
    Check("bgm mute", GameSettings.BgmMuted && GameSettings.BgmVolume == 0f && ui.Root.Q<Label>("set-bgm-value").text == "끔" && ui.Root.Q("set-bgm-icon").ClassListContains("set-sound-icon--off") && bgm.ClassListContains("set-slider--muted"));
    Check("bgm level kept while muted", Mathf.Abs(GameSettings.Bgm - 0.35f) < 0.001f && Mathf.Abs(bgm.value - 35f) < 0.01f);
    bgm.value = 50; await Frames(1);
    Check("moving slider unmutes", !GameSettings.BgmMuted && Mathf.Abs(GameSettings.BgmVolume - 0.5f) < 0.001f && !ui.Root.Q("set-bgm-icon").ClassListContains("set-sound-icon--off"));
    Click("set-sfx-mute"); await Frames(1);
    Check("sfx mute", GameSettings.SfxMuted && GameSettings.SfxVolume == 0f);
    Click("set-sfx-mute"); await Frames(1);
    Check("sfx unmute", !GameSettings.SfxMuted);
    Check("changed event", changed >= 4, $"{changed}");

    // ---------- 4. 진동·절전 ----------
    GameSettings.Vibration = true; ui.RefreshSettings();
    Click("set-vibration"); await Frames(1);
    Check("vibration off", !GameSettings.Vibration && ui.Root.Q("set-vibration").ClassListContains("set-toggle--off"));
    Click("set-vibration"); await Frames(1);
    Check("vibration on", GameSettings.Vibration && !ui.Root.Q("set-vibration").ClassListContains("set-toggle--off"));
    GameSettings.PowerSave = false; ui.RefreshSettings();
    Click("set-powersave"); await Frames(1);
    Check("power save 30fps", GameSettings.PowerSave && Application.targetFrameRate == 30 && !ui.Root.Q("set-powersave").ClassListContains("set-toggle--off"));
    Click("set-powersave"); await Frames(1);
    Check("power save off 60fps", !GameSettings.PowerSave && Application.targetFrameRate == 60);
    Check("prefs persisted", PlayerPrefs.GetFloat("set.bgm") == GameSettings.Bgm && PlayerPrefs.GetInt("set.vibrate") == 1);

    // ---------- 5. 앨범 찰칵은 설정 화면 뒤로 미룬다 ----------
    Check("album waits while open", AlbumSystem.I.IsBusy != null && AlbumSystem.I.IsBusy());

    // ---------- 6. 닫기 ----------
    Click("settings-close"); await Secs(0.35f);
    Check("close", !ui.SettingsOpen && Hidden("settings"));
    ui.OpenSettings(); await Secs(0.3f);
    var ov = ui.Root.Q("settings");
    using (var pd = PointerDownEvent.GetPooled()) { pd.target = ov; ov.SendEvent(pd); }
    await Secs(0.35f);
    Check("tap outside closes", !ui.SettingsOpen && Hidden("settings"));

    // ---------- 7. 꾸미기 중에는 숨김, 아이콘 버튼 ----------
    ui.OpenSettings(); await Frames(2);
    ui.OpenDecorate(); await Frames(3);
    Check("decorate closes settings", !ui.SettingsOpen);
    Check("gear hidden in decorate", Hidden("hud-settings"));
    var done = ui.Root.Q("deco-done"); var cancel = ui.Root.Q("deco-cancel");
    Check("done is diamond icon", done.ClassListContains("deco-action") && done.Q(className: "deco-action-icon--ok") != null && done.worldBound.width > 100, done.worldBound.ToString());
    Check("cancel is diamond icon", cancel.Q(className: "deco-action-icon--cancel") != null && cancel.worldBound.width > 100);
    Check("deco top row fits", cancel.worldBound.xMin >= 0 && done.worldBound.xMax <= ui.Root.worldBound.width && !cancel.worldBound.Overlaps(ui.Root.Q(className: "deco-title-box").worldBound), $"{cancel.worldBound} {done.worldBound}");
    Check("flip/store icon buttons", ui.Root.Q("sel-flip").ClassListContains("icon-btn") && ui.Root.Q("sel-store").ClassListContains("icon-btn"));
    ui.CompleteDecorate(); await Frames(3);
    Check("gear back after decorate", !Hidden("hud-settings"));
    Check("pill buttons", ui.Root.Q("offline-claim").ClassListContains("pill--mint") && ui.Root.Q("album-detail-close").ClassListContains("pill--mint") && ui.Root.Q("gift-go-shop").ClassListContains("pill--mint"));

    // ---------- 8. 확인 창 ----------
    ui.OpenSettings(); await Frames(2);
    Click("set-reset"); await Secs(0.3f);
    Check("reset asks first", ui.ConfirmOpen && !Hidden("confirm") && ui.Root.Q<Label>("confirm-title").text.Length > 0 && ui.Root.Q<Label>("confirm-body").text.Contains("되돌릴 수 없어요"));
    var card = ui.Root.Q("confirm-card");
    Check("confirm card shown", card.ClassListContains("offline-card--on") && card.worldBound.height > 300, card.worldBound.ToString());
    var oldUi = ui;
    Click("confirm-no"); await Frames(2);
    Check("cancel keeps game", !ui.ConfirmOpen && Hidden("confirm") && ui.SettingsOpen && UnityEngine.Object.FindAnyObjectByType<HomeUIController>() == oldUi);
    ui.AskResetData(); await Frames(2);
    var co = ui.Root.Q("confirm");
    using (var pd = PointerDownEvent.GetPooled()) { pd.target = co; co.SendEvent(pd); }
    await Frames(2);
    Check("tap outside cancels confirm", !ui.ConfirmOpen);

    // ---------- 9. 첫날 다시 보기 ----------
    Click("set-replay"); await Frames(3);
    Check("replay plays prologue", PrologueController.Active && !ui.SettingsOpen);
    Check("gear disabled in prologue", !ui.Root.Q("hud-settings").enabledSelf && ui.Root.Q("home").ClassListContains("home--prologue"));
    ui.OpenSettings(); await Frames(2);
    Check("cannot open during prologue", !ui.SettingsOpen);
    PrologueController.I.Skip(); await Frames(3);
    Check("gear enabled after", ui.Root.Q("hud-settings").enabledSelf && !PrologueController.Active);

    // ---------- 10. 데이터 초기화 (저장 끈 테스트: 장면만 다시) ----------
    ui.OpenSettings(); await Frames(2);
    ui.AskResetData(); await Frames(2);
    Click("confirm-yes");
    await Wait.Until(() => { var u = UnityEngine.Object.FindAnyObjectByType<HomeUIController>(); return u && u != oldUi && u.Root != null; });
    await Frames(10);
    ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
    Check("reset reloads home", ui != oldUi && SceneManager.GetActiveScene().name == "Home");
    Check("settings survive reset", Mathf.Abs(GameSettings.Bgm - 0.5f) < 0.001f);

    // ---------- 11. 타이틀로 ----------
    await Wait.Until(() => ui.Root != null && ui.Root.Q("hud-settings") != null);
    ui.OpenSettings(); await Frames(2);
    Click("set-title");
    await Wait.Until(() => SceneManager.GetActiveScene().name == "Title");
    Check("title loads", SceneManager.GetActiveScene().name == "Title");
}
finally
{
    GameSettings.Changed -= onCh;
    GameSettings.Bgm = bgm0; GameSettings.Sfx = sfx0; GameSettings.BgmMuted = bm0; GameSettings.SfxMuted = sm0; GameSettings.Vibration = vib0; GameSettings.PowerSave = ps0; GameSettings.Flush();
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
