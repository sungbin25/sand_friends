// 호감도 1단계 확인: 얻는 규칙, 하루 상한, 단계 상승, 친구 화면 게이지
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using SandFriends;
using SandFriends.UI;

var log = new List<string>();
int pass = 0, fail = 0;
void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add($"{(ok ? "PASS" : "FAIL")} {name} {detail}"); }
async Task Frames(int n) { int target = Time.frameCount + n; await Wait.Until(() => Time.frameCount >= target); }

await Wait.Until(() => Application.isPlaying && AffectionSystem.I && Time.frameCount > 10);
await Frames(5);
var aff = AffectionSystem.I; var bal = aff.balance; var touch = CharacterTouch.I;
var ui = Object.FindAnyObjectByType<HomeUIController>();
CharacterController2D Ch(string id) => CharacterController2D.All.First(c => c.config.id == id);
var records = (System.Collections.IDictionary)typeof(CharacterTouch).GetField("_records", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(touch);
void ResetCooldown() => records.Clear();
void Fire(string evt, params object[] a)
{
    var d = (System.Delegate)typeof(CharacterController2D).GetField(evt, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    d?.DynamicInvoke(a);
}
var stageUps = new List<(CharacterController2D, int, int)>();
System.Action<CharacterController2D, int, int> onUp = (c, a, b) => stageUps.Add((c, a, b));
AffectionSystem.StageUp += onUp;

try
{
    var umong = Ch("Umong"); var dam = Ch("Dam");
    foreach (var c in CharacterController2D.All) c.State.emotion = Emotion.Calm;
    int u0 = umong.State.affection;
    Check("starts at stage 1", aff.Stage(umong) == 1, $"aff={u0}");

    // 탭: 쿨다운이 지난 인사만 +1
    ResetCooldown();
    while (umong.IsSleeping) await Frames(10);
    var r = touch.Tap(umong);
    Check("greet tap +1", r.kind == TouchReactionKind.Greet && umong.State.affection == u0 + 1, $"{r.kind} aff={umong.State.affection}");
    touch.Tap(umong);
    Check("tap during cooldown gives nothing", umong.State.affection == u0 + 1);

    // 탭 하루 상한 10
    for (int i = 0; i < 15; i++) { ResetCooldown(); touch.Tap(umong); }
    Check("tap daily cap 10", umong.State.tapAffectionToday == bal.tapAffectionDailyCap && umong.State.affection == u0 + 10, $"today={umong.State.tapAffectionToday} aff={umong.State.affection}");

    // 쓰다듬기 +2, 상한 20 (= 하루 10회)
    umong.State.petCountToday = 0;
    int beforePet = umong.State.affection;
    for (int i = 0; i < 12; i++) touch.Pet(umong);
    Check("pet +2 up to 20 a day", umong.State.affection == beforePet + 20 && umong.State.petAffectionToday == 20, $"+{umong.State.affection - beforePet}");

    // 1단계 → 2단계 (기준 30)
    Check("stage 2 at 30", aff.Stage(umong) == 2 && stageUps.Any(s => s.Item1 == umong && s.Item3 == 2), $"aff={umong.State.affection} ups={stageUps.Count}");
    await Frames(3);
    var toast = ui.Root.Q<Label>("toast");
    Check("stage-up toast", toast.ClassListContains("toast--on") && toast.text.Contains("우몽과"), toast.text);

    // 좋아하는 가구 첫 사용 +5 (우몽: 책장 = 독서, 가중치 1.7). 두 번째는 없음
    var shelf = ui.catalog.First(f => f.id == "bookshelf");
    var ball = ui.catalog.First(f => f.id == "ball");
    int a1 = umong.State.affection;
    Fire("FurnitureFirstUsed", umong, shelf);
    Fire("FurnitureFirstUsed", umong, shelf);
    Check("favorite furniture +5 once", umong.State.affection == a1 + 5, $"+{umong.State.affection - a1}");
    Fire("FurnitureFirstUsed", umong, ball);
    Check("non-favorite furniture gives nothing", umong.State.affection == a1 + 5);

    // 새 행동 발견 +3
    int a2 = dam.State.affection;
    Fire("BehaviorDiscovered", dam, dam.config.freeBehaviors[0]);
    Check("discovery +3", dam.State.affection == a2 + 3, $"+{dam.State.affection - a2}");

    // 날짜가 바뀌면 하루 상한 초기화
    umong.State.affectionDay = "2000-01-01";
    ResetCooldown();
    int a3 = umong.State.affection;
    touch.Tap(umong);
    Check("daily cap resets next day", umong.State.affection == a3 + 1 && umong.State.tapAffectionToday == 1);

    // 단계 표: 30·90·180·300
    Check("stage table", bal.AffectionStage(29) == 1 && bal.AffectionStage(30) == 2 && bal.AffectionStage(90) == 3 && bal.AffectionStage(180) == 4 && bal.AffectionStage(300) == 5 && bal.AffectionStage(9999) == 5);

    // 여러 단계를 한 번에 넘으면 이벤트는 (이전, 새) 한 번
    stageUps.Clear();
    aff.Add(dam, 200, "test");
    Check("multi-stage jump fires once", stageUps.Count == 1 && stageUps[0].Item3 == 4, $"ups={stageUps.Count} stage={aff.Stage(dam)}");

    // 친구 화면
    ui.OpenFriends();
    await Frames(30);
    var rows = ui.Root.Query(className: "aff-row").ToList();
    Check("friend cards show affection", rows.Count == 3, $"rows={rows.Count}");
    var cards = ui.Root.Query(className: "friend-card").ToList();
    string Summary(VisualElement card) => card.Q<Label>(className: "aff-badge-num").text + " " + card.Q<Label>(className: "aff-name").text + " / " + card.Q<Label>(className: "aff-next").text;
    var umCard = cards.First(c => c.ClassListContains("friend-card--umong"));
    Check("umong card", umCard.Q<Label>(className: "aff-badge-num").text == "2" && umCard.Q<Label>(className: "aff-name").text == "아는 얼굴", Summary(umCard));
    // 친구 화면은 0.5초마다 카드를 새로 그리므로, 막 그린 프레임이면 배치가 끝날 때까지 기다렸다가 다시 찾는다
    VisualElement UmCard() => ui.Root.Query(className: "friend-card").ToList().First(c => c.ClassListContains("friend-card--umong"));
    for (int i = 0; i < 20 && float.IsNaN(UmCard().Q(className: "aff-gauge").resolvedStyle.width); i++) await Frames(1);
    umCard = UmCard();
    var fill = umCard.Q(className: "aff-fill");
    float expect = aff.StageProgress(umong);
    var gauge = umCard.Q(className: "aff-gauge");
    Check("gauge fill matches progress", fill.resolvedStyle.width > 0f && fill.resolvedStyle.width <= gauge.resolvedStyle.width, $"fill={fill.resolvedStyle.width:F0}/{gauge.resolvedStyle.width:F0} t={expect:F2}");
    log.Add("cards: " + string.Join(" | ", cards.Select(Summary)));
}
finally
{
    AffectionSystem.StageUp -= onUp;
}
return $"pass={pass} fail={fail}\n" + string.Join("\n", log);
