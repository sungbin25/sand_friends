// 추억 앨범: 데이터, 해금 조건, 찰칵 연출 대기열, 화면, 숨은 모래알, 저장
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && AlbumSystem.I && Time.frameCount > 20);
var al = AlbumSystem.I; var data = al.data;
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
var cat = SaveSystem.I.furnitureCatalog;
FurnitureData F(string id) => cat.First(f => f.id == id);
BehaviorData B(string id) => UnityEditor.AssetDatabase.FindAssets("t:BehaviorData").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<BehaviorData>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).First(b => b.id == id);
void FireStatic(Type t, string evt, params object[] a) => ((Delegate)t.GetField(evt, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null))?.DynamicInvoke(a);
var captured = new List<string>(); Action<AlbumEntry> onCap = e => captured.Add(e.id); AlbumSystem.Captured += onCap;
var phaseProp = typeof(CharacterController2D).GetProperty("CurrentPhase");
var planProp = typeof(CharacterController2D).GetProperty("CurrentPlan");
int Sand() => Wallet.I.Sand;
var nextAnn = typeof(AlbumSystem).GetField("_nextAnnounce", BindingFlags.Instance | BindingFlags.NonPublic);
void AnnounceNow() => nextAnn.SetValue(al, 0f);
int albumSand = 0; Action<int, string> onW = (d, r) => { if (r == "album") albumSand += d; }; Wallet.I.Changed += onW;

try
{
    // ---------- 1. 데이터 ----------
    Check("15 entries", data.entries.Length == 15, $"{data.entries.Length}");
    Check("new entries U3 M3 D3 T3 R3", new[] { "U3", "M3", "D3", "T3", "R3" }.All(id => data.Find(id)?.image != null));
    Check("all images", data.entries.All(e => e.image != null), string.Join(",", data.entries.Where(e => !e.image).Select(e => e.id)));
    Check("image 1024", data.entries.All(e => e.image && e.image.texture.width == 1024), data.entries[0].image ? $"{data.entries[0].image.texture.width}" : "");
    Check("grains inside", data.entries.All(e => e.grain.x > 0 && e.grain.x < 1 && e.grain.y > 0 && e.grain.y < 1));
    Check("notes and titles", data.entries.All(e => e.title.Length > 0 && e.note.Length > 0));
    Check("3 per chapter", Enum.GetValues(typeof(AlbumChapter)).Cast<AlbumChapter>().All(c => al.TotalIn(c) == 3));
    Check("nav album enabled", ui.Root.Q<Button>("nav-album").enabledSelf && ui.Root.Q("nav-album").Q(className: "nav-lock") == null);

    // ---------- 2. 첫 실행 → R1 찰칵 ----------
    int sand0 = Sand();
    // 테스트가 늦게 붙어도 처음부터 보도록: 기록을 지우고 첫 실행 조건을 다시 판정
    al.ResetAll(); captured.Clear(); AnnounceNow();
    float waitEnd = Time.realtimeSinceStartup + 6f;
    while (!captured.Contains("R1") && Time.realtimeSinceStartup < waitEnd) await Frames(1);
    Check("R1 unlocked on first run", al.IsUnlocked("R1"));
    Check("R1 announced", captured.Contains("R1"), string.Join(",", captured));
    await Frames(2);
    Check("fly animation", ui.AlbumFlyActive);
    Check("toast says captured", ui.Root.Q<Label>("toast").text.Contains("찰칵") && ui.Root.Q<Label>("toast").text.Contains("우리 방 첫날"), ui.Root.Q<Label>("toast").text);
    Check("NEW badge on nav", !ui.Root.Q("nav-album-new").ClassListContains("hidden"));
    Check("R2 not unlocked with starter furniture", !al.IsUnlocked("R2"), string.Join(",", FurnitureManager.I.Placed.Select(f => f.data.id)));
    await Secs(2f);
    Check("fly finished", !ui.AlbumFlyActive);

    // ---------- 3. 행동 첫 발견 ----------
    int s1 = albumSand;
    bool hadU1 = al.IsUnlocked("U1");
    FireStatic(typeof(CharacterController2D), "BehaviorDiscovered", umong, B("U003"));
    Check("U1 on reading discovered", al.IsUnlocked("U1"));
    Check("daily reward +30", hadU1 || albumSand - s1 == data.rewardDaily, $"{albumSand - s1}");
    FireStatic(typeof(CharacterController2D), "BehaviorDiscovered", dam, B("D005"));
    Check("D1 on singing discovered", al.IsUnlocked("D1"));
    FireStatic(typeof(CharacterController2D), "BehaviorDiscovered", mongzi, B("M005"));
    Check("M1 not on other behavior", !al.IsUnlocked("M1") || mongzi.State.discovered.Contains("M004"));
    FireStatic(typeof(CharacterController2D), "BehaviorDiscovered", mongzi, B("M004"));
    Check("M1 on ball play", al.IsUnlocked("M1"));

    // ---------- 4. 호감도 2단계 ----------
    int s2 = Sand();
    int needU = AffectionSystem.I.balance.affectionThresholds[1] - umong.State.affection;
    if (needU > 0) AffectionSystem.I.Add(umong, needU, "test");
    Check("U2 at affection stage 2", al.IsUnlocked("U2") && AffectionSystem.I.Stage(umong) >= 2, $"stage={AffectionSystem.I.Stage(umong)}");
    Check("special reward +80", Sand() - s2 == data.rewardSpecial, $"{Sand() - s2}");
    Check("D2 still locked", !al.IsUnlocked("D2"));
    dam.State.affection = AffectionSystem.I.balance.affectionThresholds[1];   // 저장에서 불러온 상태처럼: 이벤트 없이 판정
    al.Poll();
    Check("D2 by state poll", al.IsUnlocked("D2"));

    // ---------- 5. 연속 탭 삐침 ----------
    FireStatic(typeof(CharacterTouch), "Reacted", dam, new TouchReaction { kind = TouchReactionKind.Spam });
    Check("M2 not from dam", !al.IsUnlocked("M2"));
    FireStatic(typeof(CharacterTouch), "Reacted", mongzi, new TouchReaction { kind = TouchReactionKind.Greet });
    Check("M2 not from greet", !al.IsUnlocked("M2"));
    FireStatic(typeof(CharacterTouch), "Reacted", mongzi, new TouchReaction { kind = TouchReactionKind.Spam });
    Check("M2 on mongzi sulk", al.IsUnlocked("M2"));

    // ---------- 6. 같은 가구 동시 사용 ----------
    var sofa = FurnitureManager.I.Placed.FirstOrDefault(f => f.data.id == "sofa") ?? FurnitureManager.I.Spawn(F("sofa"), RoomGrid.I.NearestFreePoint(new Vector2(1.5f, -1.5f)));
    await Frames(2);
    void Sit(CharacterController2D c, Furniture f)
    {
        planProp.SetValue(c, new ActionPlan { kind = PlanKind.Behavior, furniture = f });
        phaseProp.SetValue(c, CharacterController2D.Phase.Interacting);
    }
    var oldU = (umong.CurrentPhase, umong.CurrentPlan); var oldM = (mongzi.CurrentPhase, mongzi.CurrentPlan);
    Sit(umong, sofa);
    bool one = AlbumSystem.SharedNow("sofa", 2);
    Sit(mongzi, sofa);
    bool two = AlbumSystem.SharedNow("sofa", 2);
    bool otherFurn = AlbumSystem.SharedNow("tea_table", 2);
    al.Poll();
    phaseProp.SetValue(umong, oldU.Item1); planProp.SetValue(umong, oldU.Item2);
    phaseProp.SetValue(mongzi, oldM.Item1); planProp.SetValue(mongzi, oldM.Item2);
    Check("one on sofa is not shared", !one);
    Check("two on sofa shared", two && !otherFurn);
    Check("T1 unlocked", al.IsUnlocked("T1"));
    Check("T2 locked", !al.IsUnlocked("T2"));

    // ---------- 7. 산 가구 배치 (소파는 처음 가구가 아니므로 이미 R2) ----------
    Check("R2 when non-starter placed", al.IsUnlocked("R2"));
    al.ResetAll();
    sofa.gameObject.SetActive(false); FurnitureManager.I.Unregister(sofa); UnityEngine.Object.Destroy(sofa.gameObject);
    await Frames(2);
    al.Poll();
    Check("R2 locked without bought furniture", !al.IsUnlocked("R2"), string.Join(",", FurnitureManager.I.Placed.Select(f => f.data.id)));
    Wallet.I.Add(5, "test"); Wallet.I.TrySpend(1, "shop:ball");   // 처음 가구도 다시 사면 산 가구
    Check("bought recorded", al.Capture().bought.Contains("ball"));
    al.Poll();
    Check("R2 when bought furniture placed", al.IsUnlocked("R2") == FurnitureManager.I.Placed.Any(f => f.data.id == "ball" && f.gameObject.activeInHierarchy), $"ball placed={FurnitureManager.I.Placed.Any(f => f.data.id == "ball")}");
    if (!al.IsUnlocked("R2"))
    {
        FurnitureManager.I.Spawn(F("ball"), RoomGrid.I.NearestFreePoint(new Vector2(-1f, -3f)));
        await Frames(2); al.Poll();
        Check("R2 after placing bought ball", al.IsUnlocked("R2"));
    }

    // ---------- 7b. 밤 행동 · 횟수 · 함께 · 꽉 찬 방 ----------
    bool PollLocked(string id) { al.Poll(); return !al.IsUnlocked(id); }
    var keep3 = CharacterController2D.All.Select(c => (c, c.CurrentPhase, c.CurrentPlan)).ToList();
    void Do(CharacterController2D c, string bid)
    {
        planProp.SetValue(c, new ActionPlan { kind = PlanKind.Behavior, behavior = B(bid) });
        phaseProp.SetValue(c, CharacterController2D.Phase.Interacting);
    }
    void Idle(CharacterController2D c) { planProp.SetValue(c, new ActionPlan()); phaseProp.SetValue(c, CharacterController2D.Phase.Waiting); }
    var clock = GameClock.I; float off0 = clock.hourOffset;
    void SetHour(float h) { var n = clock.Now; clock.hourOffset += h - (n.Hour + n.Minute / 60f + n.Second / 3600f); DayCycle.I.Tick(); }
    var spawned = new List<Furniture>();
    foreach (var f in FurnitureManager.I.Placed.Where(f => f.data.nightLight).ToList()) { FurnitureManager.I.Unregister(f); UnityEngine.Object.Destroy(f.gameObject); }
    await Frames(2);

    // D3: 담이 음악 감상(레코드)을 저녁·밤에
    SetHour(13f); Do(dam, "D006"); al.Poll();
    Check("D3 not at midday", !al.IsUnlocked("D3"));
    SetHour(21f); Idle(dam); Do(mongzi, "D006"); al.Poll();
    Check("D3 not by other friend", !al.IsUnlocked("D3"));
    Do(dam, "D006"); al.Poll();
    Check("D3 at night", al.IsUnlocked("D3"));

    // U3: 우몽이 밤에 낮잠, 스탠드가 켜져 있어야
    SetHour(22f); Do(umong, "U004"); al.Poll();
    Check("U3 needs a lamp", !al.IsUnlocked("U3") && !AlbumSystem.NightNow(true) && AlbumSystem.NightNow(false));
    spawned.Add(FurnitureManager.I.Spawn(F("floor_lamp"), RoomGrid.I.NearestFreePoint(new Vector2(-2f, -1f))));
    await Frames(2);
    SetHour(22f); Do(umong, "U004"); al.Poll();
    Check("U3 with lamp at night", al.IsUnlocked("U3") && AlbumSystem.NightNow(true));
    SetHour(9f);
    Check("lamp night check false in morning", !AlbumSystem.NightNow(true) && !AlbumSystem.NightNow(false));

    // M3: 몽지가 점프를 열 번 마침
    int jumps0 = al.CountOf("Mongzi", "M013");
    for (int k = jumps0; k < 9; k++) FireStatic(typeof(CharacterController2D), "BehaviorCompleted", mongzi, B("M013"));
    FireStatic(typeof(CharacterController2D), "BehaviorCompleted", mongzi, B("M004"));
    FireStatic(typeof(CharacterController2D), "BehaviorCompleted", umong, B("U003"));
    Check("M3 locked at 9 jumps", al.CountOf("Mongzi", "M013") == Math.Max(9, jumps0) && !al.IsUnlocked("M3"), $"{al.CountOf("Mongzi", "M013")}");
    Check("only listed behaviors counted", al.Capture().counts.All(c => c.key == "Mongzi:M013"), string.Join(",", al.Capture().counts.Select(c => c.key)));
    FireStatic(typeof(CharacterController2D), "BehaviorCompleted", mongzi, B("M013"));
    Check("M3 at 10 jumps", al.IsUnlocked("M3"), $"{al.CountOf("Mongzi", "M013")}");
    var cntJson = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { album = al.Capture() })).album;
    Check("jump count saved", cntJson.counts.Any(c => c.key == "Mongzi:M013" && c.n >= 10));

    // T3: 담 노래 + 몽지 춤을 동시에
    Idle(umong); Idle(mongzi); Do(dam, "D005"); al.Poll();
    Check("T3 not with singing alone", !al.IsUnlocked("T3"));
    Do(mongzi, "M005"); al.Poll();
    Check("T3 when sing + dance together", al.IsUnlocked("T3") && AlbumSystem.TogetherNow("D005, M005"));
    Check("together needs every listed behavior", !AlbumSystem.TogetherNow("D005,M005,U003"));

    // R3: 가구 8개 + 세 친구 모두 무언가를 하는 중
    Do(umong, "U003"); Do(mongzi, "M005"); Do(dam, "D005");
    int placedN = FurnitureManager.I.Placed.Count(f => f.gameObject.activeInHierarchy);
    Check("R3 not under 8 furniture", placedN >= 8 || (!AlbumSystem.FullRoomNow(8) && PollLocked("R3")), $"{placedN}");
    foreach (var id in new[] { "plant", "cushion", "bookshelf", "rug_oval", "chest", "plant_stand", "piano", "record_player", "desk" })
    {
        if (FurnitureManager.I.Placed.Count(f => f.gameObject.activeInHierarchy) >= 8) break;
        spawned.Add(FurnitureManager.I.Spawn(F(id), RoomGrid.I.NearestFreePoint(new Vector2(UnityEngine.Random.Range(-2.5f, 2.5f), UnityEngine.Random.Range(-4f, 0f)))));
    }
    await Frames(2);
    placedN = FurnitureManager.I.Placed.Count(f => f.gameObject.activeInHierarchy);
    Do(umong, "U003"); Do(mongzi, "M005"); Idle(dam);
    Check("R3 needs every friend busy", placedN >= 8 && !AlbumSystem.FullRoomNow(8), $"{placedN}");
    DecorateMode.I.Enter(); Do(dam, "D005");
    Check("R3 not while decorating", !AlbumSystem.FullRoomNow(8));
    DecorateMode.I.Cancel(); await Frames(2);
    Do(umong, "U003"); Do(mongzi, "M005"); Do(dam, "D005"); al.Poll();
    Check("R3 full room", al.IsUnlocked("R3"), $"{FurnitureManager.I.Placed.Count(f => f.gameObject.activeInHierarchy)}");
    Check("precious reward", data.Reward(data.Find("R3").grade) == data.rewardPrecious && data.Find("T3").grade == AlbumGrade.Precious);

    foreach (var (kc, kph, kpl) in keep3) { phaseProp.SetValue(kc, kph); planProp.SetValue(kc, kpl); }
    foreach (var f in spawned) if (f) { FurnitureManager.I.Unregister(f); UnityEngine.Object.Destroy(f.gameObject); }
    clock.hourOffset = off0; DayCycle.I.Tick();
    await Frames(2);

    // ---------- 8. 찰칵 대기열: 한 번에 하나, 바쁘면 미룸 ----------
    captured.Clear();
    al.ResetAll();
    foreach (var id in new[] { "U1", "M1", "D1" }) al.Unlock(id);
    Check("queued 3+", al.PendingAnnouncements >= 3, $"{al.PendingAnnouncements}");
    ui.OpenAlbum();
    ui.OpenAlbumDetail("U1");   // 크게 보는 중에는 미룬다 (같은 프레임에 열어 그 사이 연출이 나가지 않게)
    int pend = al.PendingAnnouncements;
    await Secs(1.2f);
    Check("busy holds announcements", al.PendingAnnouncements >= pend && captured.Count == 0, $"{pend}→{al.PendingAnnouncements} cap={captured.Count}");
    ui.CloseAlbumDetail();
    AnnounceNow();
    await Secs(1.0f);
    Check("one announced after busy", captured.Count == 1, string.Join(",", captured));
    await Secs(al.announceGap + 0.5f);
    Check("gap between announcements", captured.Count == 2, string.Join(",", captured));

    // ---------- 9. 앨범 화면 ----------
    var oldBusy = al.IsBusy; al.IsBusy = () => true;   // 화면 확인 중에는 찰칵 연출을 멈춘다
    await Frames(3);
    ui.CloseAlbum(); await Secs(0.3f); ui.OpenAlbum(); await Secs(0.4f);
    var root = ui.Root;
    Check("album open", ui.AlbumOpen && !root.Q("album").ClassListContains("hidden"));
    Check("count label", root.Q<Label>("album-count").text == $"{al.UnlockedCount}/15", root.Q<Label>("album-count").text);
    var chapters = root.Query<Label>(className: "album-chapter-name").ToList().Select(l => l.text).ToList();
    Check("5 chapters", chapters.Count == 5 && chapters[0] == "우몽" && chapters[4] == "방과 시간", string.Join(",", chapters));
    var cards = root.Query<Button>(className: "album-card").ToList();
    Check("15 cards", cards.Count == 15);
    var locked = cards.Where(c => c.ClassListContains("album-card--locked")).ToList();
    Check("locked count", locked.Count == 15 - al.UnlockedCount, $"{locked.Count}");
    Check("locked shows lock+hint", locked.All(c => c.Q(className: "album-lock") != null && c.Q<Label>(className: "album-card-title").text.Contains("???")));
    Check("locked shows no picture at all", locked.All(c => c.Q(className: "album-photo").resolvedStyle.backgroundImage.sprite == null
        && c.Q(className: "album-photo").resolvedStyle.backgroundImage.texture == null), string.Join(",", locked.Where(c => c.Q(className: "album-photo").resolvedStyle.backgroundImage.sprite != null).Select(c => c.name)));
    Check("unlocked shows picture", cards.Where(c => !c.ClassListContains("album-card--locked")).All(c => c.Q(className: "album-photo").resolvedStyle.backgroundImage.sprite != null));
    var lockedE = data.entries.First(e => !al.IsUnlocked(e.id));
    var u2 = root.Q<Button>("album-card-" + lockedE.id);
    Check("locked hint", u2.Q<Label>(className: "album-card-hint")?.text == lockedE.hint, lockedE.id);
    var m1 = root.Q<Button>("album-card-M1");
    Check("unlocked title", m1.Q<Label>(className: "album-card-title").text == "M1 · 공 하나면 충분해" && m1.Q(className: "album-card-new") != null);
    float photoW = m1.Q(className: "album-photo").layout.width, photoH = m1.Q(className: "album-photo").layout.height;
    Check("photo square", photoW > 300 && Mathf.Abs(photoW - photoH) < 2f, $"{photoW}x{photoH}");

    // 잠긴 카드를 누르면 힌트 토스트
    using (var ev = new NavigationSubmitEvent { target = u2 }) u2.SendEvent(ev);
    await Frames(2);
    Check("locked tap toast", root.Q<Label>("toast").text.Contains(lockedE.hint), root.Q<Label>("toast").text);

    // ---------- 10. 크게 보기 · 숨은 모래알 ----------
    ui.OpenAlbumDetail("M1"); await Secs(0.4f);
    Check("detail open", ui.AlbumDetailOpen && root.Q<Label>("album-detail-title").text == "공 하나면 충분해");
    Check("detail meta", root.Q<Label>("album-detail-meta").text.Contains("몽지 · 일상"), root.Q<Label>("album-detail-meta").text);
    Check("detail note", root.Q<Label>("album-detail-note").text.StartsWith("봤어?"));
    Check("seen after detail", al.Get("M1").seen);
    var ph = root.Q("album-detail-photo");
    Check("detail photo square", ph.layout.width > 600 && Mathf.Abs(ph.layout.width - ph.layout.height) < 2f, $"{ph.layout.width}x{ph.layout.height}");
    int s3 = Sand();
    Check("wrong spot no grain", !ui.TapAlbumPhoto(new Vector2(0.5f, 0.3f)) && Sand() == s3);
    var g = data.Find("M1").grain;
    Check("grain found", ui.TapAlbumPhoto(g + new Vector2(0.03f, -0.02f)) && Sand() - s3 == data.grainReward, $"{Sand() - s3}");
    await Frames(2);
    Check("grain mark shown", !root.Q("album-detail-grain").ClassListContains("hidden"));
    Check("grain hint found", root.Q<Label>("album-detail-grain-hint").text.Contains("찾았어요"));
    Check("grain once", !ui.TapAlbumPhoto(g) && Sand() - s3 == data.grainReward);
    Check("grain reward in hint", root.Q<Label>("album-detail-grain-hint").text.Contains($"+{data.grainReward}"));
    ui.CloseAlbumDetail(); await Secs(0.3f);
    Check("detail closed", !ui.AlbumDetailOpen && root.Q("album-detail").ClassListContains("hidden"));

    // ---------- 11. 저장 왕복 ----------
    al.MarkSeen("U1");
    var cap = al.Capture();
    string json = JsonUtility.ToJson(new SaveData { album = cap });
    var back = JsonUtility.FromJson<SaveData>(json).album;
    Check("save json roundtrip", back.unlocked.Count == al.UnlockedCount && back.bought.Contains("ball"), json.Length.ToString());
    int before = al.UnlockedCount;
    al.Begin(back);
    Check("restore unlocked", al.UnlockedCount == before && al.Get("M1").grainFound && al.Get("U1").seen && !al.Get("D1").seen);
    Check("restore no re-announce", al.PendingAnnouncements == 0);
    Check("NEW badge stays for unseen", al.HasUnseen);
    al.MarkAllSeen(); await Frames(2);
    Check("badge hidden when all seen", ui.Root.Q("nav-album-new").ClassListContains("hidden"));
    ui.CloseAlbum(); await Secs(0.3f);
    Check("album closed", !ui.AlbumOpen);
    al.IsBusy = oldBusy;
}
finally
{
    AlbumSystem.Captured -= onCap; Wallet.I.Changed -= onW;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
