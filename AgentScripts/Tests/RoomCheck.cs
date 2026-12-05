// 방 점수 · 먼지 개편 · 오프라인 보상
using System; using System.Collections.Generic; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEngine; using UnityEngine.UIElements; using SandFriends; using SandFriends.UI;
var log = new List<string>(); int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int t = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= t); }
async Task Secs(float s) { float end = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < end) await Frames(1); }
await Wait.Until(() => Application.isPlaying && RoomScore.I && Time.frameCount > 20);
await Secs(0.5f);
var rs = RoomScore.I; var b = rs.balance; var dm = DustManager.I;
var ui = UnityEngine.Object.FindAnyObjectByType<HomeUIController>();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var umong = Ch("Umong"); var mongzi = Ch("Mongzi"); var dam = Ch("Dam");
var cat = SaveSystem.I.furnitureCatalog;
FurnitureData F(string id) => cat.First(f => f.id == id);
var completedField = typeof(CharacterController2D).GetField("BehaviorCompleted", BindingFlags.NonPublic | BindingFlags.Static);
void Complete(CharacterController2D c, BehaviorData bd) => ((Delegate)completedField.GetValue(null))?.DynamicInvoke(c, bd);
float oldOnline = b.dustOnlineMinutes, oldActive = b.dustActiveChance;
dm.ClearAll();
await Frames(3);

try
{
    // ---------- 1. 가구 점수 ----------
    Check("cushion score 6", Mathf.Approximately(rs.FurnitureScore(F("cushion")), 6f));
    var piano = F("piano");
    Check("premium x1.5", Mathf.Approximately(rs.FurnitureScore(piano), Mathf.Round(Mathf.Round(piano.price / 20f) * 1.5f)), $"{rs.FurnitureScore(piano)} price={piano.price}");
    var b0 = rs.Current;
    float sum = FurnitureManager.I.Placed.Sum(f => rs.FurnitureScore(f.data));
    Check("furniture sum", Mathf.Approximately(b0.furniture, sum), $"{b0.furniture} vs {sum}");
    Check("clean room 100%", Mathf.Approximately(b0.cleanliness, 1f) && Mathf.Approximately(b0.score, b0.furniture + b0.setBonus + b0.themeBonus));

    // ---------- 2. 분위기 세트 · 꾸밈 보너스 ----------
    int cozy = FurnitureManager.I.Placed.Count(f => f.data.mood == MoodTag.Cozy);
    var added = new List<Furniture>();
    foreach (var id in new[] { "snack_plate", "tea_table", "rug_oval", "sofa" })
    {
        if (cozy >= 5) break;
        var p = RoomGrid.I.NearestFreePoint(new Vector2(UnityEngine.Random.Range(-2f, 2f), -3.5f));
        added.Add(FurnitureManager.I.Spawn(F(id), p));
        cozy++;
    }
    await Frames(2);
    var b1 = rs.Current;
    Check("mood set bonus", cozy >= 5 ? Mathf.Approximately(b1.setBonus, Mathf.Round(b1.furniture * 0.2f)) : b1.setBonus > 0, $"cozy={cozy} set={b1.setBonus} furn={b1.furniture}");
    int gradeEvents = 0; Action<int, int> onG = (a, c) => gradeEvents++; RoomScore.GradeChanged += onG;
    RoomTheme.I.SetWall(1); RoomTheme.I.SetFloor(2);
    await Frames(2);
    Check("theme bonus +10", Mathf.Approximately(rs.Current.themeBonus, 2 * b.themeScoreBonus));
    Check("grade from score", rs.Grade == b.RoomGrade(rs.Score) && rs.ProductionMultiplier == b.RoomGradeMultiplier(rs.Grade), $"score={rs.Score} grade={rs.Grade}");

    // ---------- 3. 먼지 → 청결도 → 방 점수 ----------
    float clean = rs.Current.score;
    for (int i = 0; i < 5; i++) dm.Spawn();
    await Frames(3);
    var b2 = rs.Current;
    Check("5 dust → cleanliness 70%", Mathf.Approximately(b2.cleanliness, 0.7f), $"{b2.cleanliness}");
    Check("score scaled by cleanliness", Mathf.Approximately(b2.score, Mathf.Round((b2.furniture + b2.setBonus + b2.themeBonus) * 0.7f)), $"{clean} → {b2.score}");
    Check("stage 2 at 5", dm.Stage == 2);
    Check("grade event when grade changes", b.RoomGrade(clean) == b2.grade || gradeEvents > 0, $"events={gradeEvents} {b.RoomGrade(clean)}→{b2.grade}");

    // ---------- 4. 생산 = 기본 × 행복 배율 × 방 등급 배율 ----------
    foreach (var c in CharacterController2D.All)
    {
        float expect = b.sandPerCharacterPerMinute * b.ProductionMultiplier(CharacterState.Band(c.Happiness, b)) * b2.multiplier * (1f + DustManager.SparkleProductionBonus);
        Check($"{c.config.id} rate", Mathf.Abs(SandProducer.I.Rate(c) - expect) < 0.001f, $"{SandProducer.I.Rate(c):F3} vs {expect:F3}");
    }

    // ---------- 5. 친구별 방 만족도 ----------
    var su = rs.SatisfactionOf(umong.config); var sm = rs.SatisfactionOf(mongzi.config); var sd = rs.SatisfactionOf(dam.config);
    Check("umong dust x1.5", Mathf.Approximately(su.dust, -5 * 2f * 1.5f), $"{su.dust}");
    Check("mongzi dust x0.5", Mathf.Approximately(sm.dust, -5 * 2f * 0.5f), $"{sm.dust}");
    Check("dam dust x1", Mathf.Approximately(sd.dust, -10f), $"{sd.dust}");
    bool shelfPlaced = FurnitureManager.I.Placed.Any(f => f.data.id == "bookshelf");
    Check("umong likes bookshelf", !shelfPlaced || su.favorite >= 4f, $"fav={su.favorite}");
    Check("umong cozy mood", su.mood == Mathf.Min(10f, cozy * 2f), $"mood={su.mood} cozy={cozy}");
    Check("grade satisfaction", Mathf.Approximately(su.grade, (rs.Grade - 1) * 2f));
    await Frames(2);
    float expectHap = Mathf.Clamp(umong.State.Happiness(b, GameClock.I.GameSeconds) + su.Total, 0f, 100f);
    Check("happiness includes satisfaction", Mathf.Abs(umong.Happiness - expectHap) < 1.5f, $"{umong.Happiness:F1} vs {expectHap:F1}");

    // ---------- 6. 행동 선택 ----------
    var sched = BehaviorScheduler.I;
    var shelf = FurnitureManager.I.Placed.FirstOrDefault(f => f.data.id == "bookshelf");
    if (shelf)
    {
        var read = shelf.data.advertisements.First(x => x.characterId == "Umong");
        float plain = sched.Score(umong, read, true, 1f, null), fav = sched.Score(umong, read, true, 1f, shelf);
        float undiscovered = umong.State.discovered.Contains(read.id) ? 0f : b.undiscoveredBonus;
        Check("favorite furniture x1.3", Mathf.Abs((fav - undiscovered) - (plain - undiscovered) * 1.3f) < 0.01f, $"{plain:F2}→{fav:F2}");
        // 뭉치(7+) + 근처 먼지 → 피한다
        while (dm.Count < 7) dm.Spawn();
        dm.Bunnies.First(x => x).transform.position = shelf.transform.position;
        float dusty = sched.Score(umong, read, true, 1f, shelf);
        Check("dusty furniture x0.5", dm.IsDustyNear(shelf.transform.position) && Mathf.Abs((dusty - undiscovered) - (plain - undiscovered) * 1.3f * 0.5f) < 0.01f, $"{dusty:F2}");
    }
    else log.Add("SKIP favorite/dusty (no bookshelf)");
    var clean9 = umong.config.freeBehaviors.FirstOrDefault(x => x.category == BehaviorCategory.Clean);
    if (clean9)
    {
        umong.State.dustCleanDay = null;
        float boosted = sched.Score(umong, clean9, false);
        umong.State.dustCleanDay = DateTime.Now.ToString("yyyy-MM-dd"); umong.State.dustCleansToday = b.cleanerDailyClears;
        float spent = sched.Score(umong, clean9, false);
        Check("cleaner prefers cleaning when dusty", Mathf.Abs(boosted - spent * b.cleanerScoreMultiplier) < 0.01f, $"{spent:F2}→{boosted:F2}");
        // 청소를 마치면 하나 치운다 (하루 2번)
        umong.State.dustCleanDay = null;
        int before = dm.Count; int sand0 = Wallet.I.Sand;
        Complete(umong, clean9); await Frames(2);
        Check("umong cleaning clears one", dm.Count == before - 1 && umong.State.dustCleansToday == 1, $"{before}→{dm.Count}");
        Complete(umong, clean9); Complete(umong, clean9); await Frames(2);
        Check("daily limit 2", dm.Count == before - 2 && umong.State.dustCleansToday == 2, $"{dm.Count}");
        var mclean = mongzi.config.freeBehaviors.FirstOrDefault(x => x.category == BehaviorCategory.Clean);
        if (mclean) { int c0 = dm.Count; Complete(mongzi, mclean); await Frames(2); Check("mongzi cleaning doesn't clear", dm.Count == c0); }
    }
    else log.Add("SKIP cleaner (no clean behavior)");

    // ---------- 7. 게임 중에도 쌓인다 ----------
    dm.ClearAll(); await Frames(3);
    b.dustOnlineMinutes = 0.5f / 60f * (GameClock.I.TimeScale);   // 실제 약 0.5초마다
    await Secs(1.6f);
    b.dustOnlineMinutes = oldOnline;
    Check("online build-up", dm.Count >= 2, $"{dm.Count}");
    dm.ClearAll(); await Frames(3);
    b.dustActiveChance = 1f;
    var active = mongzi.config.freeBehaviors.Concat(FurnitureManager.I.Placed.SelectMany(f => f.data.advertisements)).FirstOrDefault(x => x && x.characterId == "Mongzi" && (x.category == BehaviorCategory.HobbyActive || x.category == BehaviorCategory.Eat));
    if (active) { Complete(mongzi, active); await Frames(2); Check("active behavior raises dust", dm.Count == 1, $"{active.id} {dm.Count}"); }
    b.dustActiveChance = oldActive;
    dm.ClearAll(); await Frames(3);
    Check("cap 10", b.dustMax == 10 && dm.SimulateAway(100f) == 10 && dm.SimulateAway(100f) == 0);
    Check("offline dust curve", b.OfflineDustFor(1f) == 0 && b.OfflineDustFor(2.5f) == 1 && b.OfflineDustFor(16f) == 10);
    Check("stage 3 at 7+", b.DustStage(7) == 3 && b.DustStage(6) == 2 && b.DustStage(3) == 1 && b.DustStage(0) == 0);
    var hudDust = ui.Root.Q("hud-dust");
    await Frames(2);
    Check("hud dust stage class", hudDust.ClassListContains("hud-dust--s3") && ui.Root.Q<Label>("hud-dust-value").text.Contains("청결 40%"), ui.Root.Q<Label>("hud-dust-value").text);

    // ---------- 8. 먼지 대사 ----------
    var remarks = new List<(CharacterController2D c, string line)>();
    Action<CharacterController2D, string> onRemark = (c, l) => remarks.Add((c, l));
    DustManager.Remark += onRemark;
    dm.ResetRemarkTimers();
    float until = Time.realtimeSinceStartup + 12f;
    while (remarks.Count == 0 && Time.realtimeSinceStartup < until) await Frames(5);
    Check("dust remark (stage 3)", remarks.Count > 0 && remarks[0].c.config.dustLines3.Contains(remarks[0].line), remarks.Count > 0 ? $"{remarks[0].c.config.id}: {remarks[0].line}" : "none");

    // ---------- 9. 콤보 · 반짝반짝 ----------
    var combos = new List<(int reward, int combo)>();
    Action<Vector3, int, int> onC = (p, r, c) => combos.Add((r, c));
    DustManager.Cleared += onC;
    int peaked = 0; Action<int> onAll = n => peaked = n; DustManager.AllCleared += onAll;
    remarks.Clear();
    var list = dm.Bunnies.Where(x => x && !x.Clearing).ToList();
    foreach (var d in list) { dm.ClearOne(d); await Frames(1); }
    DustManager.Cleared -= onC; DustManager.AllCleared -= onAll;
    Check("combo counts up", combos.Count == 10 && combos[0].combo == 1 && combos[2].combo == 3 && combos[9].combo == 10, string.Join(",", combos.Select(x => x.combo)));
    Check("combo bonus from 3rd", combos[0].reward == 5 && combos[1].reward == 5 && combos[2].reward == 6, string.Join(",", combos.Select(x => x.reward)));
    Check("all cleared → sparkle", peaked == 10 && dm.SparkleActive && Mathf.Abs(dm.SparkleMinutesLeft - 30f) < 0.5f, $"peak={peaked} left={dm.SparkleMinutesLeft:F1}");
    Check("sparkle in production", Mathf.Approximately(SandProducer.RoomFactor, rs.ProductionMultiplier * 1.1f));
    Check("cleared lines", remarks.Any(r => r.c.config.dustClearedLines.Contains(r.line)), string.Join(" / ", remarks.Select(r => r.line)));
    await Frames(3);
    Check("sparkle toast", ui.Root.Q<Label>("toast").text.Contains("반짝반짝"), ui.Root.Q<Label>("toast").text);
    Check("hud sparkle pill", !ui.Root.Q("hud-sparkle").ClassListContains("hidden"), ui.Root.Q<Label>("hud-sparkle-value").text);
    Check("save keeps sparkle", SaveSystem.I.Capture().sparkleUntil > GameClock.I.GameSeconds);
    // 적게 쌓인 것을 치우면 버프 없음
    var sp = dm.SparkleUntil;
    dm.Spawn(); dm.Spawn(); dm.ClearAll(); await Frames(2);
    Check("small clear no new sparkle", Math.Abs(dm.SparkleUntil - sp) < 0.001);
    DustManager.Remark -= onRemark;

    // ---------- 10. 오프라인 보상 ----------
    var off = OfflineReward.I;
    float ph = off.BasePerHour();
    Check("base per hour", Mathf.Approximately(ph, 3 * b.sandPerCharacterPerMinute * b.productionMultiplier.y * 60f * b.offlineBaseFactor), $"{ph}");
    var r1 = off.Calculate(1f, 0);
    float m0 = rs.Compute(0).multiplier;
    Check("1h full efficiency, no dust loss", r1.total == Mathf.RoundToInt(ph * m0) && r1.timeLoss == 0 && r1.dustLoss == 0, $"{r1.total} vs {ph * m0:F0}");
    var r8 = off.Calculate(8f, 0); var r24 = off.Calculate(24f, 0); var r30 = off.Calculate(30f, 0);
    Check("efficiency drops with time", r8.total / 8f < r1.total && r24.total / 24f < r8.total / 8f, $"1h={r1.total} 8h={r8.total} 24h={r24.total}");
    Check("24h cap", r30.total == r24.total && r30.countedHours == 24f);
    Check("breakdown adds up", r8.baseAmount - r8.timeLoss - r8.dustLoss == r8.total && r8.timeLoss > 0, $"{r8.baseAmount}-{r8.timeLoss}-{r8.dustLoss}={r8.total}");
    var r16 = off.Calculate(16f, 0);
    Check("offline dust reduces reward", r16.dustLoss > 0 || rs.Compute(10).grade == rs.Compute(0).grade, $"dustLoss={r16.dustLoss}");
    var rDirty = off.Calculate(8f, 8);
    Check("leaving dust behind costs more", rDirty.total <= r8.total, $"{rDirty.total} vs {r8.total}");

    // 받기 화면 + 먼지 알림은 그 뒤에
    int sandBefore = Wallet.I.Sand;
    off.Begin(true, 5f, 0, 37);
    until = Time.realtimeSinceStartup + 3f;
    while (!ui.OfflineOpen && Time.realtimeSinceStartup < until) await Frames(3);
    int pending = off.PendingAmount;
    Check("offline popup opens", ui.OfflineOpen && !ui.Root.Q("offline").ClassListContains("hidden"));
    Check("popup amount", ui.Root.Q<Label>("offline-amount").text == pending.ToString("N0") && pending == off.Last.total + 37, $"{ui.Root.Q<Label>("offline-amount").text} pending={pending}");
    Check("popup rows", ui.Root.Q("offline-rows").childCount >= 3, $"{ui.Root.Q("offline-rows").childCount}");
    Check("save keeps pending", SaveSystem.I.Capture().pendingOffline == pending);
    await Secs(0.4f);
    dm.SimulateAway(5f);
    await Frames(3);
    Check("dust toast waits for popup", !ui.Root.Q<Label>("toast").text.Contains("만이에요") || !ui.Root.Q<Label>("toast").ClassListContains("toast--on"));
    ui.ClaimOffline();
    await Frames(2);
    Check("claim adds sand", Wallet.I.Sand >= sandBefore + pending && off.PendingAmount == 0 && !ui.OfflineOpen, $"{sandBefore}→{Wallet.I.Sand} (+{pending})");
    await Secs(1.3f);
    Check("dust toast after claim", ui.Root.Q<Label>("toast").text.Contains("만이에요"), ui.Root.Q<Label>("toast").text);
    dm.ClearAll();

    // ---------- 11. UI ----------
    await Frames(3);
    Check("hud room pill", ui.Root.Q<Label>("hud-room-grade").text == $"★{rs.Grade}" && ui.Root.Q<Label>("hud-room-value").text == b.RoomGradeName(rs.Grade));
    ui.OpenDecorate(); await Frames(3);
    var dr = ui.Root.Q<Label>("deco-room").text;
    Check("decorate shows score", dr.Contains("방 점수") && dr.Contains($"★{rs.Grade}"), dr);
    Check("decorate next grade", ui.Root.Q<Label>("deco-room-next").text.Length > 0, ui.Root.Q<Label>("deco-room-next").text);
    DecorateMode.I.Select(FurnitureManager.I.Placed.First(f => f.data.id == "bookshelf" || f.data.mood == MoodTag.Cozy));
    await Frames(2);
    Check("selected shows points+fans", ui.Root.Q<Label>("sel-hint").text.Contains("점") && ui.Root.Q<Label>("sel-hint").text.Contains("좋아해요"), ui.Root.Q<Label>("sel-hint").text);
    ui.CancelDecorate(); await Frames(2);
    ui.OpenShop(); await Frames(3);
    var metas = ui.Root.Query<Label>(className: "shop-meta").ToList();
    Check("shop cards show score", metas.Count > 0 && metas.All(l => l.text.Contains("점")), metas.Count > 0 ? metas[0].text : "none");
    Check("shop shows fans", ui.Root.Query<Label>(className: "shop-fans").ToList().Count > 0);
    ui.CloseShop(); await Frames(2);
    ui.OpenFriends(); await Secs(0.7f);
    var keys = ui.Root.Query<Label>(className: "friend-key").ToList();
    Check("friend card room satisfaction", keys.Count(k => k.text == "방 만족도") == 3);
    ui.CloseFriends();
}
finally
{
    b.dustOnlineMinutes = oldOnline; b.dustActiveChance = oldActive;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
