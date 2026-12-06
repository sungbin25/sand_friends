// 친구끼리 장면 (A·B단계): 장면 데이터, 친구 사이 친밀도·저장, 조건 판정, 모이기 → 말풍선 차례 → 결과, 단계별 대사, 거절, 취소,
// 가구 짝 장면 (같이 앉으면 저절로, 하던 일 멈춤·재개, 잠꼬대), 흔들의자 양보 (앉은 친구는 그대로),
// C단계: 할 일 고르기에 장면 후보, 상대를 끊어도 되는지, 빈도 상한, 같은 쌍 연속 금지, 지나가며 인사, 꺼져 있던 동안은 오르지 않음
// D단계: 작은 음악회(셋째가 걸어와 박수), 잘 자·좋은 아침(시간대 시작, 하루 한 번, 자는 친구 깨우기), 새 가구 구경(분위기별, 한 가구 한 번),
// 다 같이 청소(먼지 5개), 창밖 구경(창문 아래), 스탠드 켜기·끄기(친구가 닿을 때 불이 들어옴, 못 가면 저절로)
using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && FriendInteractions.I && FriendBonds.I && Time.frameCount > 20);
await Secs(0.5f);
var fi = FriendInteractions.I; var bonds = FriendBonds.I;
bool auto0 = fi.autoStart; fi.autoStart = false;   // 저절로 시작은 9장에서 직접 부른다
bool greet0 = fi.greetEnabled; fi.greetEnabled = false;   // 지나가며 인사는 12장에서
var autoChance0 = fi.interactions.ToDictionary(d => d, d => d.autoChance);
// 저절로 일어나는 때(시간대·새 가구·먼지·스탠드)는 14장에서 하나씩 켠다 (앞 장의 TryAutoStart에 끼지 않게)
var trig0 = fi.interactions.ToDictionary(d => d, d => d.trigger);
foreach (var d in fi.interactions) d.trigger = InteractionTrigger.None;
float hourOff0 = GameClock.I.hourOffset;
float timeScale0 = Time.timeScale; Time.timeScale = 4f;   // 빨리 감기: 걷기·말풍선 차례가 4배
var spawned = new List<Furniture>();
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
var fx = UnityEngine.Object.FindAnyObjectByType<HomeFxController>();
if (AlbumSystem.I) AlbumSystem.I.IsBusy = () => true;
if (ui.OfflineOpen) ui.ClaimOffline();
ui.CloseConfirm(); ui.CloseDaily(); ui.CloseSettings();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
var phaseProp = typeof(CharacterController2D).GetProperty("CurrentPhase");
var planProp = typeof(CharacterController2D).GetProperty("CurrentPlan");
BehaviorData B(string id) => UnityEditor.AssetDatabase.FindAssets("t:BehaviorData").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<BehaviorData>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(b => b.id == id);
void Doing(CharacterController2D c, string bid) { planProp.SetValue(c, new ActionPlan { kind = PlanKind.Behavior, behavior = B(bid) }); phaseProp.SetValue(c, CharacterController2D.Phase.Interacting); }
// 깨어 있고 한가한 상태로 (잠·감정 때문에 장면을 못 시작하지 않게)
void Ready(CharacterController2D c)
{
    if (c.IsHeld) c.EndHold();
    c.SetEmotion(Emotion.Calm, 0f);
    for (int i = 0; i < 4; i++) c.State.needs[i] = 90f;
    c.BeginScripted(); c.EndScripted(100000f);
}
void ReadyAll() { fi.Cancel(); foreach (var c in new[] { umong, mongzi, dam }) Ready(c); }
var said = new List<(string who, string line)>();
Action<CharacterController2D, string, float> onSay = (c, l, s) => said.Add((c.config.id, l));
var outcomes = new List<FriendInteractions.Outcome>();
Action<FriendInteractions.Scene, FriendInteractions.Outcome> onFin = (s, o) => outcomes.Add(o);
FriendInteractions.Said += onSay; FriendInteractions.Finished += onFin;
async Task<bool> UntilDone(float max = 40f) { float end = Time.realtimeSinceStartup + max; while (fi.Busy && Time.realtimeSinceStartup < end) await Frames(2); return !fi.Busy; }
string BubbleText(CharacterController2D c)
{
    var dict = (IDictionary)typeof(HomeFxController).GetField("_bubbles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx);
    if (!dict.Contains(c)) return null;
    var b = dict[c];
    var el = (VisualElement)b.GetType().GetField("el").GetValue(b);
    var text = (Label)b.GetType().GetField("text").GetValue(b);
    return el.ClassListContains("bubble--on") ? text.text : null;
}

try
{
    // ---------- 1. 장면 데이터 ----------
    var ids = fi.interactions.Select(d => d.id).ToList();
    Check("30 scenes: S01-S04, F01-F05, G01-G05, F08, O01", ids.Take(4).SequenceEqual(new[] { "S01", "S02", "S03", "S04" }) && ids.Count == 30
        && new[] { "F01_UD", "F01_MD", "F01_UM", "F02_UM", "F02_UD", "F02_MD", "F03", "F04_U", "F04_D", "F05_U", "F05_D",
                   "G01", "G02", "G03", "G04", "G04_Cozy", "G04_Lively", "G04_Music", "G04_Garden", "G05",
                   "F08_Dawn", "F08_Evening", "F08_Night", "O01_On_Dam", "O01_On_Mongzi", "O01_Off_Umong" }.All(ids.Contains), string.Join(",", ids));
    Check("priority: concert before F03, night window before good night, mood looks before the fallback",
        ids.IndexOf("G01") < ids.IndexOf("F03") && ids.IndexOf("F08_Night") < ids.IndexOf("G02") && ids.IndexOf("G04_Garden") < ids.IndexOf("G04")
        && ids.IndexOf("O01_On_Dam") < ids.IndexOf("O01_On_Mongzi"));
    InteractionTrigger Tr(string id) => trig0[fi.Find(id)];
    Check("D triggers", Tr("G02") == InteractionTrigger.PhaseStart && Tr("G03") == InteractionTrigger.PhaseStart && Tr("F08_Night") == InteractionTrigger.PhaseStart
        && Tr("G04_Cozy") == InteractionTrigger.NewFurniture && Tr("G05") == InteractionTrigger.Dust
        && Tr("O01_On_Dam") == InteractionTrigger.LampsOn && Tr("O01_Off_Umong") == InteractionTrigger.LampsOff && Tr("G01") == InteractionTrigger.None);
    Check("three-friend scenes have a third, lamp scenes are solo", new[] { "G01", "G02", "G03", "G04", "G05", "F08_Night" }.All(id => !string.IsNullOrEmpty(fi.Find(id).thirdId))
        && new[] { "O01_On_Dam", "O01_On_Mongzi", "O01_Off_Umong" }.All(id => string.IsNullOrEmpty(fi.Find(id).partnerId)));
    string WhoId(InteractionData d, InteractionRole r) => r == InteractionRole.Initiator ? d.initiatorId : r == InteractionRole.Partner ? d.partnerId : d.thirdId;
    var badPose = new List<string>();
    foreach (var d in fi.interactions)
        foreach (var bt in d.variants.SelectMany(v => v.beats).Concat(d.refuseBeats))
        {
            var who = CharacterController2D.All.FirstOrDefault(c => c.config.id == WhoId(d, bt.who));
            if (!who) { badPose.Add($"{d.id}:{bt.who} 없음"); continue; }
            var cfg = who.config;
            bool keepOk = string.IsNullOrEmpty(bt.pose) && FriendInteractions.KeepsActivity(d, bt.who);   // 앉은 채 포즈 그대로
            if (!keepOk && !cfg.HasPose(bt.pose)) badPose.Add($"{d.id}:{cfg.id}:{bt.pose}");
        }
    Check("every beat pose exists", badPose.Count == 0, string.Join(",", badPose));
    Check("every scene has lines from its lowest stage", fi.interactions.All(d => d.VariantFor(Mathf.Max(1, d.minStage)) != null && d.VariantFor(Mathf.Max(1, d.minStage)).beats.All(b => !string.IsNullOrEmpty(b.line))),
        string.Join(",", fi.interactions.Where(d => d.VariantFor(Mathf.Max(1, d.minStage)) == null).Select(d => d.id)));
    Check("S01 has stage-3 comeback", fi.Find("S01").VariantFor(3).beats[1].line == "…발소리 다 들렸어." && fi.Find("S01").VariantFor(2) == fi.Find("S01").VariantFor(1));
    Check("refusable scenes have refuse lines", fi.Find("S01").refuseBeats.Length > 0 && fi.Find("S04").refuseBeats.Length > 0);
    Check("beat seconds 2.2..3.5", Mathf.Approximately(FriendInteractions.BeatSeconds(new InteractionBeat(InteractionRole.Initiator, "stand", "왁!!")), 2.35f)
        && FriendInteractions.BeatSeconds(new InteractionBeat(InteractionRole.Initiator, "stand", new string('가', 60))) == 3.5f
        && FriendInteractions.BeatSeconds(new InteractionBeat(InteractionRole.Initiator, "stand", null)) == 1.2f);

    // ---------- 2. 친구 사이 친밀도 ----------
    bonds.Restore(null);
    Check("key is order-free", FriendBonds.Key("Umong", "Mongzi") == FriendBonds.Key("Mongzi", "Umong"));
    Check("starts at 0, stage 1", bonds.Get("Umong", "Mongzi") == 0 && bonds.Stage("Mongzi", "Umong") == 1);
    Check("stage thresholds", bonds.StageOf(29) == 1 && bonds.StageOf(30) == 2 && bonds.StageOf(69) == 2 && bonds.StageOf(70) == 3 && bonds.StageOf(100) == 3);
    Check("stage names", bonds.StageName(1) == "어색한 사이" && bonds.StageName(3) == "단짝");
    var ups = new List<int>(); Action<string, string, int> onUp = (a, b, s) => ups.Add(s); FriendBonds.StageUp += onUp;
    bonds.Set("Dam", "Mongzi", 28);
    int g1 = bonds.Add("Mongzi", "Dam", 5);
    Check("add + stage up event", g1 == 5 && bonds.Get("Dam", "Mongzi") == 33 && ups.SequenceEqual(new[] { 2 }), $"{g1} {bonds.Get("Dam", "Mongzi")} [{string.Join(",", ups)}]");
    int capped = 0; for (int k = 0; k < 10; k++) capped += bonds.Add("Mongzi", "Dam", 5);
    Check("daily cap 20", 5 + capped == bonds.dailyCap, $"{5 + capped}");
    Check("same friend or empty ignored", bonds.Add("Dam", "Dam", 5) == 0 && bonds.Add("", "Dam", 5) == 0);
    FriendBonds.StageUp -= onUp;
    var bj = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { bonds = bonds.Capture() })).bonds;
    int before = bonds.Get("Dam", "Mongzi");
    bonds.Restore(null); bonds.Restore(bj);
    Check("bond save roundtrip", bonds.Get("Mongzi", "Dam") == before && bonds.Add("Mongzi", "Dam", 5) == 0, $"{before}");
    Check("bonds in save file data", SaveSystem.I.Capture().bonds.Any(x => x.pair == "Dam|Mongzi" && x.value == before));

    // ---------- 3. 조건 ----------
    bonds.Restore(null); fi.ClearCooldowns(); ReadyAll(); await Frames(2);
    var s01 = fi.Find("S01");
    Check("S01 needs Umong reading", !fi.CanStart(s01, out var r1) && r1 == "상대 행동", r1);
    Doing(umong, "U003");
    mongzi.State.needs[(int)NeedType.Play] = 90f;
    Check("S01 needs Mongzi bored", !fi.CanStart(s01, out var r2) && r2 == "욕구", r2);
    mongzi.State.needs[(int)NeedType.Play] = 30f;
    Check("S01 can start", fi.CanStart(s01, out var r3), r3);
    umong.SetEmotion(Emotion.Sleepy, 5f); phaseProp.SetValue(umong, CharacterController2D.Phase.Waiting);
    Check("sleeping partner unavailable", !fi.CanStart(s01, out var r4, true) && r4 == "자는 중", r4);
    umong.SetEmotion(Emotion.Calm, 0f);
    var s02 = fi.Find("S02");
    Check("S02 needs sulky Mongzi", !fi.CanStart(s02, out var r5) && r5 == "상대 감정", r5);
    mongzi.SetEmotion(Emotion.Sulky, 5f);
    Check("S02 when Mongzi sulks", fi.CanStart(s02, out var r6), r6);
    var s04 = fi.Find("S04");
    var clock = GameClock.I; float off0 = clock.hourOffset;
    void SetHour(float h) { var n = clock.Now; clock.hourOffset += h - (n.Hour + n.Minute / 60f + n.Second / 3600f); DayCycle.I.Tick(); }
    SetHour(22f);
    Check("S04 only in daytime", !fi.CanStart(s04, out var r7) && r7 == "시간대", r7);
    SetHour(13f);
    Check("S04 at midday", fi.CanStart(s04, out var r8), r8);
    s04.minStage = 2;
    Check("min stage", !fi.CanStart(s04, out var r9) && r9 == "친밀도 부족", r9);
    s04.minStage = 1;
    DecorateMode.I.Enter();
    Check("not while decorating", !fi.CanStart(s04, out _) && !fi.TryStart("S04", true));
    DecorateMode.I.Cancel(); await Frames(2);
    umong.SetEmotion(Emotion.Sulky, 5f);
    Check("sulky Umong refuses S01", Enumerable.Range(0, 20).All(_ => !fi.RollAccept(s01, umong, 3, false)) && fi.RollAccept(s01, umong, 1, true));
    Check("accept chance by stage", Mathf.Approximately(s01.AcceptChance(1), 0.7f) && Mathf.Approximately(s01.AcceptChance(3), 0.9f));

    // ---------- 4. S01 실행 (1단계) ----------
    ReadyAll(); fi.ClearCooldowns(); await Frames(2);
    umong.transform.position = new Vector3(-1.2f, -2.0f, umong.transform.position.z);
    mongzi.transform.position = new Vector3(1.8f, -3.2f, mongzi.transform.position.z);
    Doing(umong, "U003"); umong.motion.SetFacing(1);
    said.Clear(); outcomes.Clear();
    int bond0 = bonds.Get("Mongzi", "Umong");
    bool started = fi.TryStart("S01", true, true);
    Check("S01 started", started && fi.Busy && fi.Current.step == FriendInteractions.Step.Gathering);
    Check("both scripted", mongzi.IsScripted && umong.IsScripted);
    Check("initiator walks with pathfinding", mongzi.IsScriptedWalking && mongzi.Path.Count > 0, $"{mongzi.CurrentPhase} path={mongzi.Path.Count}");
    Check("partner stays put", umong.CurrentPhase == CharacterController2D.Phase.Event);
    Check("second scene refused while busy", !fi.TryStart("S04", true) && !fi.CanStart(s04, out var rb) && rb == "다른 장면 중");
    var meet = FriendInteractions.MeetPoint(s01, mongzi, umong);
    Check("behind = opposite of partner facing", meet.x < umong.transform.position.x, $"{meet.x:0.00} vs {umong.transform.position.x:0.00}");
    await Wait.Until(() => !fi.Busy || fi.Current.step == FriendInteractions.Step.Playing);
    Check("arrived beside partner", fi.Busy && Vector2.Distance(mongzi.transform.position, umong.transform.position) < 1.6f, $"{Vector2.Distance(mongzi.transform.position, umong.transform.position):0.00}");
    Check("facing each other", mongzi.motion.Facing == (umong.transform.position.x > mongzi.transform.position.x ? 1 : -1) && umong.motion.Facing == -mongzi.motion.Facing);
    await Frames(3);
    Check("first line in bubble", BubbleText(mongzi) == "왁!!", BubbleText(mongzi));
    Check("first beat pose", mongzi.motion.spriteRenderer.sprite == mongzi.config.GetPose("jump"), mongzi.motion.spriteRenderer.sprite?.name);
    bool oneBubble = true;
    float mid = Time.realtimeSinceStartup + 4f;
    while (fi.Busy && Time.realtimeSinceStartup < mid) { if (BubbleText(mongzi) != null && BubbleText(umong) != null) oneBubble = false; await Frames(2); }
    Check("one bubble at a time", oneBubble);
    Check("S01 finished", await UntilDone());
    var expect = s01.VariantFor(1).beats.Select(b => b.line).ToList();
    Check("lines in order", said.Select(x => x.line).SequenceEqual(expect), string.Join(" / ", said.Select(x => x.who + ":" + x.line)));
    Check("speakers by role", said.Select(x => x.who).SequenceEqual(new[] { "Mongzi", "Umong", "Mongzi", "Umong" }));
    Check("outcome completed", outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }), string.Join(",", outcomes));
    Check("bond +3", bonds.Get("Umong", "Mongzi") == bond0 + 3, $"{bonds.Get("Umong", "Mongzi")}");
    Check("emotions: Mongzi joy, Umong embarrassed", mongzi.State.emotion == Emotion.Joy && umong.State.emotion == Emotion.Embarrassed, $"{mongzi.State.emotion} {umong.State.emotion}");
    Check("Mongzi play restored", mongzi.State.needs[(int)NeedType.Play] >= 85f, $"{mongzi.State.needs[2]:0}");
    Check("cooldown set", fi.CooldownLeft("S01") > 2000.0, $"{fi.CooldownLeft("S01"):0}");
    Check("back to normal life", !mongzi.IsScripted && !umong.IsScripted && mongzi.CurrentPhase == CharacterController2D.Phase.Waiting);
    Check("cooldown blocks", !fi.CanStart(s01, out var rc) && rc == "쿨다운", rc);

    // ---------- 5. 단짝이면 역습판 ----------
    ReadyAll(); fi.ClearCooldowns(); bonds.Set("Mongzi", "Umong", 80); await Frames(2);
    said.Clear(); outcomes.Clear();
    Check("S01 stage 3 started", fi.TryStart("S01", true, true) && fi.Current.stage == 3);
    Check("S01 stage 3 done", await UntilDone());
    Check("stage 3 comeback lines", said.Select(x => x.line).SequenceEqual(s01.VariantFor(3).beats.Select(b => b.line)), string.Join(" / ", said.Select(x => x.line)));

    // ---------- 6. 거절 ----------
    ReadyAll(); fi.ClearCooldowns(); bonds.Set("Mongzi", "Umong", 10); await Frames(2);
    said.Clear(); outcomes.Clear();
    Check("S01 refusal started", fi.TryStart("S01", true, false) && !fi.Current.accepted);
    Check("refusal done", await UntilDone());
    Check("refusal lines", said.Select(x => x.line).SequenceEqual(s01.refuseBeats.Select(b => b.line)), string.Join(" / ", said.Select(x => x.line)));
    Check("outcome refused", outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Refused }));
    Check("refused: no bond, Mongzi sulky", bonds.Get("Mongzi", "Umong") == 10 && mongzi.State.emotion == Emotion.Sulky, $"{mongzi.State.emotion}");
    Check("refused: half cooldown", fi.CooldownLeft("S01") > 1000.0 && fi.CooldownLeft("S01") <= s01.cooldownSeconds * 0.5 + 1, $"{fi.CooldownLeft("S01"):0}");

    // 거절당해 삐친 몽지 → 담이 달래기 (S02 조건이 이어진다)
    Ready(dam); Ready(umong); await Frames(2);
    Check("sulk chains into S02", fi.CanStart(s02, out var rs2), rs2);
    said.Clear(); outcomes.Clear();
    Check("S02 started", fi.TryStart("S02", false, true));
    Check("S02 done", await UntilDone());
    Check("S02 calms Mongzi", outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && mongzi.State.emotion == Emotion.Joy && bonds.Get("Dam", "Mongzi") >= 4, $"{mongzi.State.emotion} {bonds.Get("Dam", "Mongzi")}");

    // ---------- 7. 잡으면 취소 ----------
    ReadyAll(); fi.ClearCooldowns(); await Frames(2);
    said.Clear(); outcomes.Clear();
    int bDam = bonds.Get("Dam", "Mongzi");
    Check("S04 started", fi.TryStart("S04", true, true));
    await Wait.Until(() => !fi.Busy || said.Count >= 1);
    mongzi.BeginHold(mongzi.transform.position + Vector3.up);
    await Frames(3);
    Check("grab cancels", !fi.Busy && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Cancelled }), string.Join(",", outcomes));
    Check("cancel: no bond", bonds.Get("Dam", "Mongzi") == bDam);
    Check("other friend released", !dam.IsScripted && dam.CurrentPhase == CharacterController2D.Phase.Waiting);
    Check("held friend not scripted", !mongzi.IsScripted && mongzi.IsHeld);
    mongzi.EndHold(); await Secs(1f);
    Check("held friend lands and lives on", !mongzi.IsHeld && !mongzi.IsScripted && mongzi.CurrentPhase != CharacterController2D.Phase.Event, $"{mongzi.CurrentPhase}");

    // ---------- 8. 저장에 친밀도 ----------
    Check("save marks dirty on bond change", SaveSystem.I.Capture().bonds.Count >= 2);

    clock.hourOffset = off0; DayCycle.I.Tick();

    // ---------- 9. 가구 짝 장면 (B단계) ----------
    FurnitureData FD(string id) => UnityEditor.AssetDatabase.FindAssets("t:FurnitureData").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<FurnitureData>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(x => x.id == id);
    var timerField = typeof(CharacterController2D).GetField("_timer", BindingFlags.Instance | BindingFlags.NonPublic);
    Furniture Put(string id, Vector2 at) { var f = FurnitureManager.I.Spawn(FD(id), at); spawned.Add(f); return f; }
    var grid = RoomGrid.I; var wr = grid.WorldRect;
    var table = Put("tea_table", grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * 0.3f, wr.yMin + wr.height * 0.35f)));
    var sofa = Put("sofa", grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * 0.7f, wr.yMin + wr.height * 0.35f)));
    var rock = Put("rocking_chair", grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * 0.5f, wr.yMin + wr.height * 0.7f)));
    // 가구에 앉혀 행동 중으로 (사용 시간은 넉넉히)
    void Sit(CharacterController2D c, Furniture f, string bid)
    {
        Ready(c);
        if (c.CurrentPlan.furniture) c.CurrentPlan.furniture.Release(c);
        int slot = f.Reserve(c, c.transform.position);
        var bd = B(bid);
        planProp.SetValue(c, new ActionPlan { kind = PlanKind.Behavior, behavior = bd, furniture = f, slot = Mathf.Max(0, slot) });
        phaseProp.SetValue(c, CharacterController2D.Phase.Interacting);
        c.transform.position = new Vector3(f.GetUsePoint(Mathf.Max(0, slot)).x, f.GetUsePoint(Mathf.Max(0, slot)).y, c.transform.position.z);
        c.motion.SetFacing(f.GetFacing(Mathf.Max(0, slot)));
        c.motion.SetPose(c.config.GetPose(bd.poseKey)); c.motion.SetMotion(bd.motion);
        timerField.SetValue(c, 100000f);
    }
    float Timer(CharacterController2D c) => (float)timerField.GetValue(c);
    bool Using(CharacterController2D c, Furniture f) => c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.furniture == f && !c.IsScripted;

    var f01 = fi.Find("F01_UD");
    Check("pair scenes start on their own", fi.interactions.Where(d => d.kind == InteractionKind.Pair).All(d => d.autoChance > 0f && d.acceptChance >= 1f) && fi.Find("F05_U").autoChance > 0f);
    ReadyAll(); fi.ClearCooldowns(); bonds.Restore(null); await Frames(2);
    Sit(dam, table, "D008");
    Check("F01 needs partner at table", !fi.CanStart(f01, out var q1) && q1 == "상대 가구", q1);
    Sit(umong, sofa, "U006");
    Check("F01 not on different furniture", !fi.CanStart(f01, out var q2) && (q2 == "상대 가구" || q2 == "다른 가구"), q2);
    Sit(umong, table, "U008");
    Check("F01 needs both drinking tea", !fi.CanStart(f01, out var q3) && q3 == "상대 행동", q3);
    Sit(umong, table, "U007");
    Check("F01 can start at shared tea table", fi.CanStart(f01, out var q4) && table.ReservedCount() == 2, $"{q4} reserved={table.ReservedCount()}");
    Check("tea table not a rocking chair scene", !fi.CanStart(fi.Find("F05_U"), out _));

    // 같이 앉은 한 번에 한 번만 굴린다
    foreach (var d in fi.interactions) d.autoChance = 0f;
    f01.autoChance = 0.00001f;
    Check("auto roll failed", !fi.TryAutoStart() && !fi.Busy);
    f01.autoChance = 1f;
    Check("no re-roll in same sitting", !fi.TryAutoStart() && !fi.Busy);
    Sit(dam, table, "D008"); Sit(umong, table, "U007");
    said.Clear(); outcomes.Clear();
    int bUD = bonds.Get("Dam", "Umong");
    umong.State.needs[(int)NeedType.Social] = 40f; dam.State.needs[(int)NeedType.Social] = 40f;
    Check("new sitting auto-starts F01", fi.TryAutoStart() && fi.Busy && fi.Current.data == f01, fi.Current?.data.id);
    Check("pair scene plays at once", fi.Current?.step == FriendInteractions.Step.Playing && said.Count == 1 && said[0] == ("Dam", "차 맛 어때~?"), string.Join("/", said));
    Check("both keep sitting, not scripted", Using(dam, table) && Using(umong, table) && dam.InteractionPaused && umong.InteractionPaused);
    await Frames(3);
    Check("bubble over Dam", BubbleText(dam) == "차 맛 어때~?", BubbleText(dam));
    float t0 = Timer(umong); await Secs(1f);
    Check("use timer paused during scene", Mathf.Approximately(Timer(umong), t0) && fi.Busy, $"{t0:0} -> {Timer(umong):0}");
    Check("F01 finished", await UntilDone());
    Check("F01 stage-1 lines", said.Select(x => x.who + ":" + x.line).SequenceEqual(new[] { "Dam:차 맛 어때~?", "Umong:…따뜻해.", "Dam:다행이다~" }), string.Join(" / ", said.Select(x => x.who + ":" + x.line)));
    Check("F01 completed, bond +4", outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && bonds.Get("Umong", "Dam") == bUD + 4, $"{bonds.Get("Umong", "Dam")}");
    Check("F01 social +25", umong.State.needs[(int)NeedType.Social] >= 64f && dam.State.needs[(int)NeedType.Social] >= 64f, $"{umong.State.needs[3]:0} {dam.State.needs[3]:0}");
    Check("after scene both still at table", Using(dam, table) && Using(umong, table) && !dam.InteractionPaused && !umong.InteractionPaused);
    float t1 = Timer(dam); await Secs(0.5f);
    Check("use timer runs again", Timer(dam) < t1, $"{t1:0} -> {Timer(dam):0}");
    Check("F01 cooldown", fi.CooldownLeft("F01_UD") > 1000.0 && !fi.CanStart(f01, out var qc) && qc == "쿨다운");

    // 단짝이면 우몽이 먼저 말을 건다
    fi.ClearCooldowns(); bonds.Set("Dam", "Umong", 75); Sit(dam, table, "D008"); Sit(umong, table, "U007");
    said.Clear(); outcomes.Clear();
    Check("F01 stage 3", fi.TryStart("F01_UD") && fi.Current.stage == 3);
    Check("F01 stage 3 done", await UntilDone());
    Check("stage 3: Umong opens", said.Count == 3 && said[0] == ("Umong", "…담이랑 차 마시는 시간이 제일 좋아."), string.Join(" / ", said.Select(x => x.who + ":" + x.line)));

    // 한 친구가 들려 가면 취소, 남은 친구는 하던 일 계속
    fi.ClearCooldowns(); Sit(dam, table, "D008"); Sit(umong, table, "U007");
    said.Clear(); outcomes.Clear(); int bUD2 = bonds.Get("Dam", "Umong");
    Check("F01 started again", fi.TryStart("F01_UD"));
    umong.BeginHold(umong.transform.position + Vector3.up); await Frames(3);
    Check("grab cancels pair scene", !fi.Busy && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Cancelled }) && bonds.Get("Dam", "Umong") == bUD2);
    Check("other friend keeps drinking", Using(dam, table) && !dam.InteractionPaused);
    umong.EndHold(); await Secs(1f);

    // 낮잠 자는 몽지도 잠꼬대로 낀다 (자는 포즈 그대로)
    fi.ClearCooldowns(); bonds.Restore(null);
    Sit(mongzi, sofa, "M006"); Sit(umong, sofa, "U006");
    var sleepSprite = mongzi.motion.spriteRenderer.sprite;
    Check("napping Mongzi counts as sleeping", fi.CanStart(fi.Find("F02_UM"), out var qs) && mongzi.IsSleeping, qs);
    Check("sleeper still out of walk-up scenes", !fi.CanStart(fi.Find("S02"), dam, mongzi, out var qs2, true) && qs2 == "자는 중", qs2);
    said.Clear(); outcomes.Clear();
    Check("F02 started", fi.TryStart("F02_UM"));
    await Frames(3);
    Check("sleep-talk leans on shoulder (lean_sleep)", said.Count >= 1 && said[0].who == "Mongzi" && mongzi.motion.spriteRenderer.sprite == mongzi.config.GetPose("lean_sleep"), mongzi.motion.spriteRenderer.sprite?.name);
    Check("F02 done", await UntilDone() && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && said.Count == 3);
    Check("F02 still on sofa", Using(mongzi, sofa) && Using(umong, sofa));

    // ---------- 10. 흔들의자 양보 (걸어온 친구 + 앉은 친구) ----------
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); await Frames(2);
    var f05 = fi.Find("F05_U");
    foreach (var d in fi.interactions) d.autoChance = 0f;
    f05.autoChance = 1f;
    Sit(umong, rock, "U006");
    mongzi.transform.position = new Vector3(table.transform.position.x, table.transform.position.y - 1.2f, mongzi.transform.position.z);
    Doing(mongzi, "M004");
    Check("F05 waits until Mongzi is free", !fi.TryAutoStart() && !fi.Busy);
    Ready(mongzi); Sit(umong, rock, "U006"); await Frames(1);
    said.Clear(); outcomes.Clear();
    Check("F05 auto-starts", fi.TryAutoStart() && fi.Current?.data == f05, fi.Current?.data.id);
    Check("Mongzi walks over, Umong keeps sitting", mongzi.IsScriptedWalking && Using(umong, rock) && umong.InteractionPaused);
    Check("F05 done", await UntilDone());
    Check("F05 lines", said.Select(x => x.line).SequenceEqual(f05.VariantFor(1).beats.Select(b => b.line)), string.Join(" / ", said.Select(x => x.who + ":" + x.line)));
    Check("Mongzi ended beside chair", Vector2.Distance(mongzi.transform.position, umong.transform.position) < 1.7f, $"{Vector2.Distance(mongzi.transform.position, umong.transform.position):0.00}");
    Check("F05 completed, bond +2", outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && bonds.Get("Mongzi", "Umong") == 2);
    Check("Umong still rocking, Mongzi free", Using(umong, rock) && !umong.InteractionPaused && !mongzi.IsScripted && mongzi.CurrentPhase == CharacterController2D.Phase.Waiting);

    // 저절로 시작이 Update에서 돈다
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    foreach (var d in fi.interactions) d.autoChance = 0f;
    f01.autoChance = 1f;
    Sit(dam, table, "D008"); Sit(umong, table, "U007");
    fi.autoStart = true;
    float until = Time.realtimeSinceStartup + 2f;
    while (!fi.Busy && Time.realtimeSinceStartup < until) await Frames(2);
    Check("Update auto-starts pair scene", fi.Busy && fi.Current.data == f01);
    fi.autoStart = false; fi.Cancel();
    Check("cancel unpauses", !dam.InteractionPaused && !umong.InteractionPaused && Using(dam, table));

    // ---------- 11. 스스로 거는 장면 (C단계) ----------
    var lastEnd = typeof(FriendInteractions).GetField("_lastSceneEnd", BindingFlags.Instance | BindingFlags.NonPublic);
    var exec = typeof(CharacterController2D).GetMethod("Execute", BindingFlags.Instance | BindingFlags.NonPublic);
    var sch = BehaviorScheduler.I;
    var s03 = fi.Find("S03");
    Check("walk-up scenes are scheduled, furniture ones are not",
        new[] { "S01", "S02", "S03", "S04" }.All(id => fi.Find(id).scheduleWeight > 0f)
        && fi.interactions.Where(d => d.kind == InteractionKind.Pair || d.partnerKeepsActivity).All(d => d.scheduleWeight == 0f));
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); await Frames(2);
    umong.SetEmotion(Emotion.Worry, 10f);
    Check("S03 schedulable when Umong idle", fi.CanSchedule(s03, dam, out var pu, out var c1) && pu == umong, c1);
    Check("only the initiator schedules it", !fi.CanSchedule(s03, mongzi, out _, out var c2) && c2 == "주도 아님", c2);
    Check("pair scene never scheduled", !fi.CanSchedule(fi.Find("F01_UD"), dam, out _, out var c2b) && c2b == "고르지 않는 장면", c2b);
    Doing(umong, "U008");
    Check("eating partner is not interrupted", !fi.CanSchedule(s03, dam, out _, out var c3) && c3 == "상대가 바쁨", c3);
    Doing(umong, "U016");
    Check("meditating partner can be joined", fi.CanSchedule(s03, dam, out _, out var c4), c4);
    Doing(umong, "U003");
    Check("reading partner can be joined", fi.CanSchedule(s03, dam, out _, out var c5), c5);
    Ready(umong); umong.SetEmotion(Emotion.Worry, 10f);

    // 할 일 고르기 후보에 들어간다
    dam.State.needs[(int)NeedType.Social] = 10f;
    float lo = sch.SceneScore(dam, s03, umong);
    dam.State.needs[(int)NeedType.Social] = 90f;
    float hi = sch.SceneScore(dam, s03, umong);
    bonds.Set("Dam", "Umong", 80);
    float st3 = sch.SceneScore(dam, s03, umong);
    bonds.Set("Dam", "Umong", 0);
    Check("scene score: lonelier and closer score higher", lo > hi && st3 > hi, $"{lo:0.00} {hi:0.00} {st3:0.00}");
    dam.State.needs[(int)NeedType.Social] = 10f;
    int hits = 0; bool logged = false;
    for (int k = 0; k < 40; k++)
    {
        var plan = sch.Choose(dam);
        if (plan.furniture) plan.furniture.Release(dam);
        if (plan.kind == PlanKind.Scene && plan.scene == s03) hits++;
        logged |= sch.GetLastDecision(dam).Contains("S03");
    }
    Check("scheduler picks the scene sometimes", hits > 0 && hits < 40, $"{hits}/40");
    Check("decision log lists the scene", logged);
    Check("plan label", new ActionPlan { kind = PlanKind.Scene, scene = s03 }.Label == "S03 우몽 걱정 들어주기");

    // 고른 장면을 친구가 실행한다
    said.Clear(); outcomes.Clear();
    exec.Invoke(dam, new object[] { new ActionPlan { kind = PlanKind.Scene, scene = s03 } });
    Check("Execute starts the scene", fi.Busy && fi.Current.data == s03 && dam.IsScripted && umong.IsScripted);
    Check("S03 done", await UntilDone() && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && umong.State.emotion != Emotion.Worry, $"{umong.State.emotion}");
    var s01b = fi.Find("S01");
    Doing(umong, "U003"); mongzi.State.needs[(int)NeedType.Play] = 20f;
    bool c6ok = !fi.CanSchedule(s01b, mongzi, out _, out var c6);
    Check("room-wide gap after a scene", fi.SceneGapLeft > fi.sceneGapSeconds - 60 && c6ok && c6 == "빈도 상한", $"{fi.SceneGapLeft:0} {c6}");
    lastEnd.SetValue(fi, double.NegativeInfinity);
    Check("other pair after the gap", fi.CanSchedule(s01b, mongzi, out _, out var c7), c7);
    // 담·우몽 장면을 한 번 더 해서 '마지막 쌍'으로 남긴다 (ClearCooldowns는 쌍 기록도 지우므로 먼저)
    Ready(umong); fi.ClearCooldowns(); umong.SetEmotion(Emotion.Worry, 10f);
    Check("S03 once more", fi.TryStart("S03", false, true) && await UntilDone());
    lastEnd.SetValue(fi, double.NegativeInfinity);
    var cd = typeof(FriendInteractions).GetField("_cooldownUntil", BindingFlags.Instance | BindingFlags.NonPublic);
    ((Dictionary<string, double>)cd.GetValue(fi)).Clear();
    umong.SetEmotion(Emotion.Worry, 10f); mongzi.SetEmotion(Emotion.Sulky, 10f);
    Check("same pair not twice in a row", !fi.CanSchedule(s03, dam, out _, out var c8) && c8 == "같은 쌍 연속", c8);
    Check("another pair is fine", fi.CanSchedule(fi.Find("S02"), dam, out _, out var c9), c9);
    // 못 시작하면 잠깐 쉬었다 다시 고른다
    mongzi.SetEmotion(Emotion.Calm, 0f); outcomes.Clear();
    exec.Invoke(dam, new object[] { new ActionPlan { kind = PlanKind.Scene, scene = fi.Find("S02") } });
    Check("unstartable scene falls back to waiting", !fi.Busy && !dam.IsScripted && dam.CurrentPhase == CharacterController2D.Phase.Waiting);

    // 가구 짝 장면은 빈도 상한에 세지 않는다
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    Sit(dam, table, "D008"); Sit(umong, table, "U007");
    Check("pair scene ran", fi.TryStart("F01_UD") && await UntilDone());
    Check("pair scene: no gap, but remembered as last pair", fi.SceneGapLeft == 0.0 && fi.WasLastPair(umong, dam));
    // 흔들의자 양보(걸어오는 장면)는 빈도 상한을 따른다
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    foreach (var d in fi.interactions) d.autoChance = 0f;
    f05.autoChance = 1f;
    lastEnd.SetValue(fi, GameClock.I.GameSeconds);
    Sit(umong, rock, "U006");
    Check("F05 waits for the room-wide gap", !fi.TryAutoStart() && !fi.Busy);
    f05.autoChance = 0f;

    // ---------- 12. 지나가며 인사 (S05) ----------
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); await Frames(2);
    Vector2 G(float x, float y) => grid.NearestFreePoint(new Vector2(x, y));
    var gp = G(wr.xMin + wr.width * 0.5f, wr.yMin + wr.height * 0.2f);
    mongzi.transform.position = new Vector3(gp.x, gp.y, 0); umong.transform.position = new Vector3(gp.x + 0.5f, gp.y, 0);
    Check("greetings authored for all 6 directions", fi.greetings.Length == 6 && fi.greetings.All(x => x.stage2.Length > 0 && x.stage3.Length > 0));
    Check("no greeting when nobody walks", !fi.CanGreet(mongzi, umong, out var gr1) && gr1 == "걷는 친구 없음", gr1);
    phaseProp.SetValue(mongzi, CharacterController2D.Phase.Moving);
    Check("no greeting while awkward (stage 1)", !fi.CanGreet(mongzi, umong, out var g2) && g2 == "친밀도 부족", g2);
    bonds.Set("Mongzi", "Umong", 40);
    mongzi.State.needs[(int)NeedType.Social] = 50f; umong.State.needs[(int)NeedType.Social] = 50f;
    said.Clear();
    var gl = fi.TryGreet(mongzi, umong);
    Check("walker greets with a stage-2 line", gl != null && fi.FindGreeting("Mongzi", "Umong").stage2.Contains(gl) && said.Count == 1 && said[0] == ("Mongzi", gl), gl);
    Check("greeting: social +3 both", Mathf.Abs(mongzi.State.needs[3] - 53f) < 0.5f && Mathf.Abs(umong.State.needs[3] - 53f) < 0.5f, $"{mongzi.State.needs[3]:0.0} {umong.State.needs[3]:0.0}");
    await Frames(3);
    Check("greeting bubble", BubbleText(mongzi) == gl, BubbleText(mongzi));
    Check("pair greet cooldown", fi.TryGreet(mongzi, umong) == null && fi.GreetCooldownLeft(umong, mongzi) > 500.0);
    fi.ClearCooldowns(); bonds.Set("Mongzi", "Umong", 80);
    Ready(mongzi); Ready(umong);   // 앞에서 걷던 몽지가 움직였으니 다시 나란히
    mongzi.transform.position = new Vector3(gp.x, gp.y, 0); umong.transform.position = new Vector3(gp.x + 0.5f, gp.y, 0);
    phaseProp.SetValue(umong, CharacterController2D.Phase.Moving); said.Clear(); fi.CanGreet(mongzi, umong, out var gr0);
    Check("stage 3: Umong walking greets Mongzi", fi.TryGreet(mongzi, umong) == "…몽지, 볼에 과자 묻었어." && said[0].who == "Umong", gr0 + " " + string.Join("/", said) + $" d={Vector2.Distance(mongzi.transform.position, umong.transform.position):0.00}");
    fi.ClearCooldowns();
    umong.transform.position = new Vector3(gp.x + 2.5f, gp.y, 0);
    Check("too far apart", !fi.CanGreet(mongzi, umong, out var g3) && g3 == "멂", g3);
    umong.transform.position = new Vector3(gp.x + 0.5f, gp.y, 0);
    mongzi.SetEmotion(Emotion.Sleepy, 5f);
    Check("sleepy friend not greeted", !fi.CanGreet(mongzi, umong, out var g4) && g4 == "자는 중", g4);
    mongzi.SetEmotion(Emotion.Calm, 0f);
    Ready(umong);

    // 실제로 걸어서 스치면 Update가 인사한다 (걸음은 멈추지 않는다)
    fi.ClearCooldowns(); bonds.Restore(null); bonds.Set("Dam", "Mongzi", 40); ReadyAll(); await Frames(2);
    var a0 = G(wr.xMin + wr.width * 0.2f, wr.yMin + wr.height * 0.25f);
    var b0 = G(wr.xMin + wr.width * 0.5f, wr.yMin + wr.height * 0.25f);
    var a1 = G(wr.xMin + wr.width * 0.8f, wr.yMin + wr.height * 0.25f);
    dam.transform.position = new Vector3(b0.x, b0.y, 0);
    mongzi.transform.position = new Vector3(a0.x, a0.y, 0);
    planProp.SetValue(mongzi, new ActionPlan { kind = PlanKind.Walk, target = a1 });
    typeof(CharacterController2D).GetMethod("BeginMove", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mongzi, null);
    said.Clear(); fi.greetEnabled = true;
    bool walkedOn = true;
    float gEnd = Time.realtimeSinceStartup + 10f;
    while (said.Count == 0 && Time.realtimeSinceStartup < gEnd) await Frames(2);
    if (said.Count > 0) walkedOn = mongzi.CurrentPhase == CharacterController2D.Phase.Moving && !mongzi.IsScripted;
    fi.greetEnabled = false;
    Check("greeting fires when walking past", said.Count == 1 && (said[0].who == "Mongzi" || said[0].who == "Dam"), string.Join("/", said));
    Check("walker keeps walking", walkedOn);

    // ---------- 13. 꺼져 있던 동안에는 오르지 않는다 (장면은 앱이 켜져 있을 때만) ----------
    Check("no offline bond growth", typeof(FriendBonds).GetMethod("GrowOffline") == null && typeof(FriendBonds).GetMethod("OfflineGain") == null);

    // ---------- 14. 셋이서 · 시간대 · 방 (D단계) ----------
    var day = DayCycle.I;
    void Hour(float hour, bool instant = true) { var n = clock.Now; clock.hourOffset += hour - (n.Hour + n.Minute / 60f + n.Second / 3600f); day.Tick(instant); }
    void Only(params string[] keep) { foreach (var d in fi.interactions) d.trigger = keep.Contains(d.id) ? trig0[d] : InteractionTrigger.None; }
    Vector2 Pos(CharacterController2D c) => c.transform.position;
    Vector2 Cell(float x, float y) => grid.NearestFreePoint(new Vector2(wr.xMin + wr.width * x, wr.yMin + wr.height * y));
    void At(CharacterController2D c, Vector2 p) => c.transform.position = new Vector3(p.x, p.y, c.transform.position.z);
    async Task<bool> UntilPlaying(float max = 15f)
    {
        float end = Time.realtimeSinceStartup + max;
        while (fi.Busy && fi.Current.step != FriendInteractions.Step.Playing && Time.realtimeSinceStartup < end) await Frames(2);
        return fi.Busy && fi.Current.step == FriendInteractions.Step.Playing;
    }
    string Said() => string.Join("/", said.Select(x => x.who + ":" + x.line));
    foreach (var d in fi.interactions) d.autoChance = 0f;
    Hour(13f);

    // G01 작은 음악회: 담·몽지는 레코드 플레이어에서 그대로, 우몽이 걸어와 앞에 서서 박수
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); await Frames(2);
    var g01 = fi.Find("G01");
    var rp = Put("record_player", Cell(0.25f, 0.6f));
    Sit(dam, rp, "D005"); Sit(mongzi, rp, "M005"); At(umong, Cell(0.7f, 0.3f));
    bool g01a = fi.CanStart(g01, out var q14a);
    Check("G01 needs all three to be close (stage 2)", !g01a && q14a == "친밀도 부족", q14a);
    bonds.Set("Dam", "Mongzi", 40); bonds.Set("Mongzi", "Umong", 40); bonds.Set("Dam", "Umong", 40);
    bool g01b = fi.CanStart(g01, out var q14b);
    Check("G01 startable", g01b, q14b);
    said.Clear(); outcomes.Clear();
    Check("G01 starts: the pair keep playing, Umong walks over", fi.TryStart("G01") && fi.Current.third == umong && umong.IsScripted
        && !dam.IsScripted && dam.InteractionPaused && mongzi.InteractionPaused && fi.Current.step == FriendInteractions.Step.Gathering);
    bool g01p = await UntilPlaying();
    Vector2 rpPos = rp.transform.position;
    Check("Umong stands in front of the player", g01p && Pos(umong).y < rpPos.y && Mathf.Abs(Pos(umong).x - rpPos.x) < 0.8f, $"{Pos(umong) - rpPos}");
    Check("G01 done", await UntilDone() && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }), string.Join(",", outcomes));
    Check("G01 lines: Dam, Mongzi, Umong claps, Dam", said.Select(x => x.who).SequenceEqual(new[] { "Dam", "Mongzi", "Umong", "Dam" }) && said[2].line == "…(짝짝짝)", Said());
    Check("G01: all three joyful, the pair still playing", dam.State.emotion == Emotion.Joy && mongzi.State.emotion == Emotion.Joy && umong.State.emotion == Emotion.Joy
        && Using(dam, rp) && Using(mongzi, rp));
    Check("G01: +3 for every pair", bonds.Get("Dam", "Mongzi") == 43 && bonds.Get("Mongzi", "Umong") == 43 && bonds.Get("Dam", "Umong") == 43,
        $"{bonds.Get("Dam", "Mongzi")} {bonds.Get("Mongzi", "Umong")} {bonds.Get("Dam", "Umong")}");
    // 저절로: 우몽이 한가하면 F03 대신 음악회, 밥 먹는 중이면 F03
    var f03 = fi.Find("F03");
    fi.ClearCooldowns(); Ready(umong); Sit(dam, rp, "D005"); Sit(mongzi, rp, "M005"); await Frames(1);
    g01.autoChance = 1f; f03.autoChance = 1f;
    Check("auto: concert wins over F03 when Umong is free", fi.TryAutoStart() && fi.Current?.data == g01, fi.Current?.data.id);
    fi.Cancel(); fi.ClearCooldowns(); Sit(dam, rp, "D005"); Sit(mongzi, rp, "M005"); Doing(umong, "U008"); await Frames(1);
    Check("auto: Umong eating → just F03", fi.TryAutoStart() && fi.Current?.data == f03, fi.Current?.data.id);
    fi.Cancel(); g01.autoChance = 0f; f03.autoChance = 0f;
    Ready(dam); Ready(mongzi); rp.Release(dam); rp.Release(mongzi);

    // G02 잘 자 인사: 밤이 시작되고 30분 안, 담 양옆으로 모인다 → 휴식 ↑, 하루 한 번
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); await Frames(1);
    At(dam, Cell(0.5f, 0.22f)); At(mongzi, Cell(0.1f, 0.1f)); At(umong, Cell(0.9f, 0.12f));
    Only("G02");
    var g02 = fi.Find("G02");
    Hour(day.phaseStart[(int)DayPhase.Night] + 0.1f);
    Check("night just began", day.Phase == DayPhase.Night && FriendInteractions.InPhaseWindow(g02), $"{day.Phase} {day.HoursIntoPhase:0.00}");
    said.Clear(); outcomes.Clear();
    Check("G02 starts by itself at night", fi.TryAutoStart() && fi.Current?.data == g02 && !dam.IsScriptedWalking, fi.Current?.data.id);
    bool g02p = await UntilPlaying();
    Check("Mongzi and Umong on either side of Dam", g02p && (Pos(mongzi).x - Pos(dam).x) * (Pos(umong).x - Pos(dam).x) < 0f
        && Vector2.Distance(Pos(mongzi), Pos(dam)) < 1.8f && Vector2.Distance(Pos(umong), Pos(dam)) < 1.8f, $"{Pos(mongzi) - Pos(dam)} {Pos(umong) - Pos(dam)}");
    Check("G02 done", await UntilDone() && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && said.Count == 4 && said[2] == ("Umong", "…잘 자, 몽지. 잘 자, 담."), Said());
    Check("G02: rest is picked more for a while", sch.BoostFor(dam, BehaviorCategory.Rest) == 2.5f && sch.BoostFor(mongzi, BehaviorCategory.Rest) == 2.5f
        && sch.BoostFor(umong, BehaviorCategory.Rest) == 2.5f && sch.BoostFor(dam, BehaviorCategory.Clean) == 1f);
    ReadyAll(); ((Dictionary<string, double>)cd.GetValue(fi)).Clear(); await Frames(1);
    Check("G02 only once a night", !fi.TryAutoStart() && !fi.Busy);
    fi.ClearCooldowns(); Hour(day.phaseStart[(int)DayPhase.Night] + 1.5f);
    Check("not after the first 30 minutes", !FriendInteractions.InPhaseWindow(g02) && !fi.TryAutoStart());

    // G03 좋은 아침: 몽지가 자는 우몽을 깨우러 가고, 담은 우몽 반대편으로
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    At(umong, Cell(0.5f, 0.4f)); At(mongzi, Cell(0.15f, 0.2f)); At(dam, Cell(0.85f, 0.25f));
    Only("G03");
    Hour(day.phaseStart[(int)DayPhase.Morning] + 0.1f);
    Doing(umong, "U004");
    Check("Umong is asleep", umong.IsSleeping);
    said.Clear(); outcomes.Clear();
    Check("G03: Mongzi goes to wake Umong", fi.TryAutoStart() && fi.Current?.data.id == "G03" && umong.IsScripted && !umong.IsSleeping, fi.Current?.data.id);
    bool g03p = await UntilPlaying();
    Check("Mongzi and Dam on either side of Umong", g03p && (Pos(mongzi).x - Pos(umong).x) * (Pos(dam).x - Pos(umong).x) < 0f, $"{Pos(mongzi) - Pos(umong)} {Pos(dam) - Pos(umong)}");
    Check("G03 done", await UntilDone() && said.Select(x => x.who).SequenceEqual(new[] { "Mongzi", "Umong", "Dam" }) && said[1].line == "…오 분만 더.", Said());

    // G04 새 가구 구경: 놓은 직후 셋이 가구 앞으로, 분위기별 한마디, 한 가구에 한 번, 깔개는 아님
    fi.ClearCooldowns(); bonds.Restore(null); ReadyAll(); Hour(13f); await Frames(1);
    Only("G04_Cozy", "G04_Lively", "G04_Music", "G04_Garden", "G04");
    Check("nothing new: no look", !fi.TryAutoStart());
    var rug = Put("rug_oval", Cell(0.5f, 0.15f));
    FurnitureManager.I.NotifyPlaced(rug);
    Check("a rug is not worth a look", !fi.TryAutoStart() && !fi.Busy);
    string G04Why()
    {
        var d = fi.Find("G04_Cozy"); fi.CanStart(d, out var r);
        bool rp2 = fi.ResolvePoint(d, umong, out var pt, out var tg);
        return $"can={r} pt={rp2}:{pt}:{(tg ? tg.data.id : "-")} " + string.Join(" ", new[] { umong, mongzi, dam }.Select(c => $"{c.config.id}:{c.CurrentPhase}/{c.CurrentPlan.kind}/{FriendInteractions.Interruptible(null, c)}"));
    }
    var cozyData = SaveSystem.I.furnitureCatalog.First(x => x.mood == MoodTag.Cozy && !x.flatOnFloor && !x.nightLight && x.id != "rocking_chair");
    var nf = Put(cozyData.id, Cell(0.5f, 0.55f));
    FurnitureManager.I.NotifyPlaced(nf);
    var trialer = new[] { umong, mongzi, dam }.FirstOrDefault(c => c.CurrentPhase == CharacterController2D.Phase.Moving);
    if (trialer) Check("someone is off to try it: the look waits", !fi.TryAutoStart());
    ReadyAll(); await Frames(1);   // 써 보기가 끝난 셈 치고
    said.Clear(); outcomes.Clear();
    Check("G04: they come to see the new cozy furniture", fi.TryAutoStart() && fi.Current?.data.id == "G04_Cozy" && fi.Current.target == nf, fi.Current?.data.id + " " + cozyData.id + " " + string.Join(",", outcomes) + " " + G04Why());
    bool g04p = await UntilPlaying();
    Vector2 nfp = nf.transform.position;
    Check("gathered around it (sides + front), each on its own spot", g04p && new[] { umong, mongzi, dam }.All(c => Vector2.Distance(Pos(c), nfp) < 2.4f)   // 테스트 방은 가구가 빽빽해 옆 칸으로 밀린다
        && new[] { umong, mongzi, dam }.Count(c => Pos(c).x < nfp.x - 0.4f) >= 1 && new[] { umong, mongzi, dam }.Count(c => Pos(c).x > nfp.x + 0.4f) >= 1
        && Vector2.Distance(Pos(umong), Pos(mongzi)) > 0.3f && Vector2.Distance(Pos(mongzi), Pos(dam)) > 0.3f && Vector2.Distance(Pos(dam), Pos(umong)) > 0.3f, string.Join(" ", new[] { umong, mongzi, dam }.Select(c => $"{Pos(c) - nfp}")));
    Check("G04 done", await UntilDone() && said.Count == 3 && said[0] == ("Umong", "…여기 앉아 보고 싶어.") && said[1].who == "Mongzi" && said[2].who == "Dam", Said() + " " + string.Join(",", outcomes) + " " + fi.LastCancel);
    Check("G04: +1 every pair", bonds.Get("Umong", "Mongzi") == 1 && bonds.Get("Mongzi", "Dam") == 1 && bonds.Get("Dam", "Umong") == 1);
    ReadyAll(); ((Dictionary<string, double>)cd.GetValue(fi)).Clear(); await Frames(1);
    Check("once per furniture", !fi.TryAutoStart() && !fi.Busy);

    // G05 다 같이 청소: 먼지 5개부터 → 한동안 청소 ↑
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    Only("G05");
    var dm = DustManager.I; dm.ClearAll(); await Frames(2);
    for (int k = 0; k < 4; k++) dm.Spawn(null, false);
    Check("4 dust: not yet", dm.Count == 4 && !fi.TryAutoStart(), $"{dm.Count}");
    dm.Spawn(null, false);
    said.Clear(); outcomes.Clear();
    Check("5 dust: Dam calls everyone to clean", fi.TryAutoStart() && fi.Current?.data.id == "G05", fi.Current?.data.id);
    Check("G05 done", await UntilDone() && outcomes.SequenceEqual(new[] { FriendInteractions.Outcome.Completed }) && said.Count == 3 && said[0].line == "먼지가 많아졌네~ 다 같이 치울까~?", Said() + " " + string.Join(",", outcomes) + " " + string.Join(" ", new[] { umong, mongzi, dam }.Select(c => $"{c.CurrentPhase}/{c.IsScripted}/{c.IsScriptedWalking}")));
    Check("G05: cleaning picked much more", new[] { umong, mongzi, dam }.All(c => sch.BoostFor(c, BehaviorCategory.Clean) == 4f));
    dm.ClearAll();

    // F08 창밖 구경 (저녁): 몽지·담이 창문 아래로
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    At(mongzi, Cell(0.2f, 0.2f)); At(dam, Cell(0.8f, 0.25f));
    Only("F08_Evening");
    Hour(day.phaseStart[(int)DayPhase.Evening] + 0.1f);
    var wp = FriendInteractions.WindowPoint();
    Check("window point under the window", wp.HasValue && wp.Value.y > wr.yMax - 1f, $"{wp}");
    said.Clear(); outcomes.Clear();
    Check("F08 evening starts: Mongzi and Dam", fi.TryAutoStart() && fi.Current?.data.id == "F08_Evening" && fi.Current.partner == dam && !fi.Current.third, fi.Current?.data.id);
    bool f08p = await UntilPlaying();
    Check("both at the window", f08p && wp.HasValue && Vector2.Distance(Pos(mongzi), wp.Value) < 1.2f && Vector2.Distance(Pos(dam), wp.Value) < 1.2f);
    Check("F08 done", await UntilDone() && said.Count == 2 && said[0] == ("Mongzi", "와, 하늘이 주황색!"), Said());

    // O01 스탠드: 어두워지면 담이 스탠드로 걸어가고, 닿는 순간 불이 들어온다
    fi.ClearCooldowns(); ReadyAll(); Hour(13f); await Frames(2);
    Only("O01_On_Dam", "O01_On_Mongzi", "O01_Off_Umong");
    var lampF = Put("floor_lamp", Cell(0.85f, 0.6f));
    At(dam, Cell(0.2f, 0.25f));
    await Frames(2);
    Check("midday: lamp off", !day.IsLampOn(lampF));
    said.Clear(); outcomes.Clear();
    fi.autoStart = true; Hour(20.5f, false); fi.autoStart = false;   // 어두워짐 → DayCycle.LampsWanted(true)
    Check("dark: Dam walks to the lamp, the lamp waits", fi.Busy && fi.Current.data.id == "O01_On_Dam" && fi.Current.target == lampF && fi.Current.holdsLamps
        && day.LampSwitchHeld && !day.IsLampOn(lampF), fi.Current?.data.id);
    await Frames(5);
    Check("still dark while Dam walks", !day.IsLampOn(lampF) && dam.IsScriptedWalking);
    bool o1p = await UntilPlaying();
    float lEnd = Time.realtimeSinceStartup + 3f;
    while (!day.IsLampOn(lampF) && Time.realtimeSinceStartup < lEnd) await Frames(2);
    Vector2 lp = lampF.transform.position;
    Check("click: lamp on when Dam reaches it (beside the lamp)", o1p && day.IsLampOn(lampF) && !day.LampSwitchHeld && Vector2.Distance(Pos(dam), lp) < 1.3f && Mathf.Abs(Pos(dam).x - lp.x) > 0.4f,
        $"{Pos(dam) - lp}");
    Check("O01 done", await UntilDone() && said.Count == 1 && said[0] == ("Dam", "어두워졌네~ 불 켜 줄게~"), Said());
    // 밝아지면 우몽이 끈다
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    said.Clear();
    fi.autoStart = true; Hour(9.5f, false); fi.autoStart = false;
    Check("bright: Umong goes to switch it off, lamp stays on meanwhile", fi.Current?.data.id == "O01_Off_Umong" && day.IsLampOn(lampF), fi.Current?.data.id);
    bool o3 = await UntilDone();
    lEnd = Time.realtimeSinceStartup + 3f;
    while (day.IsLampOn(lampF) && Time.realtimeSinceStartup < lEnd) await Frames(2);
    Check("…and it goes off", o3 && !day.IsLampOn(lampF) && said.Count == 1 && said[0] == ("Umong", "…이제 밝아."), Said());
    // 담이 밥 먹는 중이면 몽지가 켠다
    fi.ClearCooldowns(); ReadyAll(); await Frames(1);
    Doing(dam, "D007");
    fi.autoStart = true; Hour(20.5f, false); fi.autoStart = false;
    Check("Dam eating → Mongzi turns it on", fi.Current?.data.id == "O01_On_Mongzi", fi.Current?.data.id);
    await UntilDone();
    // 아무도 못 가면 저절로 켜진다
    fi.ClearCooldowns(); ReadyAll(); Hour(13f); await Frames(2);
    Doing(dam, "D007"); Doing(mongzi, "M007");
    fi.autoStart = true; Hour(20.5f, false); fi.autoStart = false;
    lEnd = Time.realtimeSinceStartup + 3f;
    while (!day.IsLampOn(lampF) && Time.realtimeSinceStartup < lEnd) await Frames(2);
    Check("nobody free: lamp switches on by itself", !fi.Busy && !day.LampSwitchHeld && day.IsLampOn(lampF));
    ReadyAll(); bonds.Restore(null);
}
finally
{
    FriendInteractions.Said -= onSay; FriendInteractions.Finished -= onFin;
    fi.Cancel();
    fi.autoStart = auto0; fi.greetEnabled = greet0;
    foreach (var kv in trig0) kv.Key.trigger = kv.Value;   // 저절로 일어나는 때를 되돌린다
    Time.timeScale = timeScale0;
    GameClock.I.hourOffset = hourOff0; if (DayCycle.I) DayCycle.I.Tick(true);
    foreach (var kv in autoChance0) kv.Key.autoChance = kv.Value;   // 장면 에셋 값을 되돌린다
    foreach (var c in new[] { umong, mongzi, dam }) { if (c.IsHeld) c.EndHold(); c.BeginScripted(); c.EndScripted(1f); }
    foreach (var f in spawned) if (f) FurnitureManager.I.Remove(f);
}
log.Add($"pass={pass} fail={fail}");
return string.Join("\n", log);
