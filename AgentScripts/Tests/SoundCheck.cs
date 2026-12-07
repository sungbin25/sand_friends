// 효과음: 플레이어가 저절로 생김, 소리 파일 75개, 코드가 부르는 키마다 파일이 있음,
// UI 열기/닫기·도장·말풍선 옹알이·친구 사이 하트·조명 딸깍·행동 소리(노래)·레코드 고리 소리·코골이·효과음 끄기.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text.RegularExpressions; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && FriendInteractions.I && DayCycle.I && Time.frameCount > 20);
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
var fx = UnityEngine.Object.FindAnyObjectByType<HomeFxController>();
await Wait.Until(() => ui.Root != null && CharacterController2D.All.Count >= 3);
await Secs(1f);
if (ui.OfflineOpen) ui.ClaimOffline();
var fi = FriendInteractions.I; bool autoWas = fi.autoStart; fi.autoStart = false; fi.Cancel();
float sfxWas = GameSettings.Sfx; bool muteWas = GameSettings.SfxMuted;
GameSettings.SfxMuted = false; if (GameSettings.Sfx <= 0f) GameSettings.Sfx = 0.8f;
var heard = new List<string>();
Action<string> rec = k => heard.Add(k);
SoundPlayer.Played += rec;
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
try
{
    // ---------- 1. 플레이어와 파일 ----------
    var sp = SoundPlayer.I;
    Check("player exists and survives scenes", sp != null && sp.gameObject.scene.name == "DontDestroyOnLoad", sp ? sp.gameObject.scene.name : "none");
    Check("exactly one audio listener (otherwise nothing is heard)", SoundPlayer.ActiveListeners == 1, SoundPlayer.ActiveListeners.ToString());
    Check("75 clips loaded", sp && sp.ClipCount == 75, sp ? sp.ClipCount.ToString() : "");
    var clips = Resources.LoadAll<AudioClip>("SFX").Select(c => c.name).ToHashSet();
    // 코드가 부르는 키 모으기
    var keys = new HashSet<string>();
    foreach (var f in Directory.GetFiles("Assets/_Project", "*.cs", SearchOption.AllDirectories))
    {
        var src = File.ReadAllText(f);
        foreach (Match m in Regex.Matches(src, @"(?:UISound|FxSound|Sound)\?\.Invoke\(""([a-z_0-9]+)""")) keys.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(src, @"sound = ""([a-z_0-9]+)""")) keys.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(src, @"TouchReactionKind\.\w+ => ""([a-z_]+)""")) keys.Add(m.Groups[1].Value);
    }
    keys.Remove("dust_combo_"); for (int i = 2; i <= 8; i++) keys.Add("dust_combo_" + i);
    foreach (var k in new[] { "chest_open", "stamp", "offline_reward", "bond_heart", "toast", "phase_chime", "lamp_on", "lamp_off", "record_loop", "snore", "tea", "snack", "water", "sweep", "sing", "dance", "ball", "voice_umong", "voice_mongzi", "voice_dam" }) keys.Add(k);
    var missing = keys.Where(k => !clips.Contains(k)).ToList();
    Check("every sound key has a file", missing.Count == 0 && keys.Count >= 55, $"keys={keys.Count} missing={string.Join(",", missing)}");
    Check("voices have 4 variants each", new[] { "umong", "mongzi", "dam" }.All(n => Enumerable.Range(1, 4).All(i => clips.Contains(i == 1 ? $"voice_{n}" : $"voice_{n}_{i}"))));
    var recClip = Resources.Load<AudioClip>("SFX/record_loop");
    Check("record loop ~8s mono", recClip && Mathf.Abs(recClip.length - 8f) < 0.2f && recClip.channels == 1, recClip ? $"{recClip.length:0.00}s ch={recClip.channels}" : "");

    // ---------- 2. 이벤트 이름 → 소리 ----------
    heard.Clear(); ui.OpenSettings(); await Frames(2); ui.CloseSettings(); await Frames(2);
    Check("settings open/close play sounds", heard.Contains("open") && heard.Contains("close"), string.Join(",", heard));
    heard.Clear(); fx.ShowBubble(umong, "안녕"); await Frames(1);
    Check("bubble plays the friend's voice", heard.Contains("voice_umong"), string.Join(",", heard));
    heard.Clear(); fx.ShowBubble(umong, "또 안녕"); await Frames(1);
    Check("voice not repeated too fast", !heard.Contains("voice_umong"), string.Join(",", heard));
    heard.Clear(); fx.ShowBubble(dam, "응"); fx.ShowBubble(mongzi, "헤헤"); await Frames(1);
    Check("each friend has own voice", heard.Contains("voice_dam") && heard.Contains("voice_mongzi"), string.Join(",", heard));
    heard.Clear(); int before = FriendBonds.I.Get("Umong", "Dam"); FriendBonds.I.Add("Umong", "Dam", 2); await Frames(2);
    Check("bond heart sound", heard.Contains("bond_heart"), string.Join(",", heard));
    FriendBonds.I.Set("Umong", "Dam", before);
    heard.Clear(); for (int i = 0; i < 5; i++) SoundPlayer.I.Play("sand_arrive"); await Frames(1);
    Check("same sound in one frame plays once", heard.Count(k => k == "sand_arrive") == 1, heard.Count.ToString());

    // ---------- 3. 조명 딸깍 ----------
    var day = DayCycle.I; var clock = GameClock.I;
    void Hour(float h, bool instant) { var n = clock.Now; clock.hourOffset += h - (n.Hour + n.Minute / 60f); day.Tick(instant); }
    float offWas = clock.hourOffset;
    var fm = FurnitureManager.I; var g = RoomGrid.I;
    Furniture lamp = fm.Placed.FirstOrDefault(f => f && f.data && f.data.nightLight);
    var lampData = Resources.FindObjectsOfTypeAll<FurnitureData>().First(f => f.id == "floor_lamp");
    for (int y = g.rows - 1; y >= 0 && !lamp; y--)
        for (int x = 0; x < g.cols && !lamp; x++)
        {
            var pos = g.Snap(lampData, g.CellCenter(new Vector2Int(x, y)));
            if (g.CanPlace(lampData, pos, null, out _)) lamp = fm.Place(lampData, pos);
        }
    Check("a lamp in the room", lamp != null);
    Hour(13f, true); await Frames(5);
    heard.Clear(); Hour(day.phaseStart[(int)DayPhase.Night] + 0.5f, false);
    for (int i = 0; i < 300 && !heard.Contains("lamp_on"); i++) await Frames(1);
    Check("lamps click on when it gets dark", heard.Contains("lamp_on"), string.Join(",", heard.Distinct()));
    Check("phase chime", heard.Contains("phase_chime"));
    heard.Clear(); Hour(13f, false); for (int i = 0; i < 300 && !heard.Contains("lamp_off"); i++) await Frames(1);
    Check("lamps click off in daylight", heard.Contains("lamp_off"), string.Join(",", heard.Distinct()));
    heard.Clear(); Hour(day.phaseStart[(int)DayPhase.Night] + 0.5f, true); await Frames(20);
    Check("time jump (instant) makes no click", !heard.Contains("lamp_on"), string.Join(",", heard.Distinct()));
    clock.hourOffset = offWas; day.Tick(true);

    // ---------- 4. 행동 소리 · 레코드 · 코골이 ----------
    var arrive = typeof(CharacterController2D).GetMethod("Arrive", BindingFlags.Instance | BindingFlags.NonPublic);
    var planProp = typeof(CharacterController2D).GetProperty("CurrentPlan");
    var balance = UnityEditor.AssetDatabase.LoadAssetAtPath<GameBalance>(UnityEditor.AssetDatabase.GUIDToAssetPath(UnityEditor.AssetDatabase.FindAssets("t:GameBalance")[0]));
    T Load<T>(Func<T, bool> pick) where T : UnityEngine.Object => UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name).Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(pick);
    var grid = RoomGrid.I; var wr = grid.WorldRect;
    Furniture Get(string id, Vector2 at) { var fd = Load<FurnitureData>(x => x.id == id); return FurnitureManager.I.Placed.FirstOrDefault(x => x.data == fd) ?? FurnitureManager.I.Spawn(fd, at); }
    void Start(CharacterController2D c, Furniture f, string bid)
    {
        int slot = Mathf.Max(0, f.Reserve(c, c.transform.position));
        var bd = Load<BehaviorData>(b => b.id == bid);
        var u = f.GetUsePoint(slot);
        planProp.SetValue(c, new ActionPlan { kind = PlanKind.Behavior, behavior = bd, furniture = f, slot = slot, target = u });
        arrive.Invoke(c, new object[] { balance });
    }
    var rp = Get("record_player", grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * 0.4f, wr.yMin + wr.height * 0.55f)));
    heard.Clear(); Start(dam, rp, "D005"); await Frames(2);
    Check("singing at record player plays 'sing'", heard.Contains("sing") && dam.CurrentPhase == CharacterController2D.Phase.Interacting, string.Join(",", heard));
    await Secs(1.5f);
    Check("record loop plays while in use", SoundPlayer.I.LoopPlaying);
    dam.BeginScripted(); dam.EndScripted(100000f); await Secs(1.6f);
    Check("record loop stops after", !SoundPlayer.I.LoopPlaying, dam.CurrentPhase.ToString());

    var sleepF = DailySystem.FurnitureFor(Load<BehaviorData>(b => b.id == "U004"));
    var bed = Get(sleepF.id, grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * 0.7f, wr.yMin + wr.height * 0.4f)));
    heard.Clear(); Start(umong, bed, "U004");
    for (int i = 0; i < 400 && !heard.Contains("snore"); i++) await Frames(1);
    Check("sleeping friend snores", heard.Contains("snore") && umong.IsSleeping, string.Join(",", heard.Distinct()));
    umong.BeginScripted(); umong.EndScripted(3f);

    // ---------- 5. 도장 · 끄기 ----------
    var ds = DailySystem.I;
    if (ds.CanStamp) { heard.Clear(); ui.StampToday(); await Frames(2); Check("stamp sound", heard.Contains("stamp") || heard.Contains("chest_open"), string.Join(",", heard)); }
    else log.Add("SKIP stamp (already stamped today)");
    GameSettings.SfxMuted = true;
    heard.Clear(); SoundPlayer.I.Play("click"); ui.OpenSettings(); await Frames(2); ui.CloseSettings();
    Check("muted: nothing plays", heard.Count == 0, string.Join(",", heard));
}
finally
{
    SoundPlayer.Played -= rec;
    GameSettings.Sfx = sfxWas; GameSettings.SfxMuted = muteWas;
    fi.autoStart = autoWas;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
