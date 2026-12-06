using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 친구끼리 하는 장면 실행기 (혼자·둘·셋).
    /// Approach: 걸어서 모인다 (주도 → 상대 곁, 상대·셋째 → 주도 곁, 또는 모두 한 곳으로) → 마주 보기 → 말풍선 차례로 → 결과.
    /// Pair: 같은 가구를 함께 쓰는 두 친구가 자리에 앉은 채 주고받는다 (짝 행동, 하던 일은 잠깐 멈춤). 셋째가 있으면 걸어와 곁에 선다.
    /// 방 전체에서 한 번에 한 장면만 진행한다. 저절로 시작하는 것: 가구 짝 장면·흔들의자 양보(autoChance),
    /// 시간대 시작·새 가구·먼지·스탠드(trigger). 걸어가서 하는 장면(S01~)은 BehaviorScheduler가 할 일 후보로 넣는다 (CanSchedule).
    /// 지나가며 인사(S05)는 장면이 아닌 한 줄: 걸음을 멈추지 않는다. 장면은 앱이 켜져 있을 때만 일어난다.
    /// 기획: Docs/Design/FriendInteractions.md
    /// </summary>
    public class FriendInteractions : MonoBehaviour
    {
        public static FriendInteractions I { get; private set; }

        public InteractionData[] interactions = Array.Empty<InteractionData>();
        [Tooltip("모이는 데 기다리는 최대 시간 (초, Time.timeScale을 따름). 넘기면 취소")]
        public float gatherTimeout = 20f;
        [Tooltip("말풍선 사이 틈 (초)")]
        public float beatGap = 0.15f;
        [Tooltip("장면이 끝나고 서 있는 시간 (게임 초)")]
        public float endWait = 3f;
        [Tooltip("거절당한 주도 친구의 시무룩한 감정 (게임 분)")]
        public float refusedSulkMinutes = 1.5f;
        [Tooltip("저절로 시작할 장면을 살피는 간격 (초)")]
        public float autoInterval = 0.5f;
        [Tooltip("저절로 시작하기: 짝 장면·시간대·새 가구·먼지·스탠드 (테스트에서 끈다). 스스로 거는 장면은 BehaviorScheduler가 고른다")]
        public bool autoStart = true;

        [Header("스스로 거는 장면 (C단계)")]
        [Tooltip("방 전체에서 걸어가서 하는 장면 사이 최소 간격 (게임 초). 가구 짝 장면은 세지 않는다")]
        public float sceneGapSeconds = 900f;
        [Tooltip("친밀도 단계마다 장면 점수에 더하는 비율")]
        public float stageScoreBonus = 0.15f;

        [Header("새 가구 구경 · 스탠드 (D단계)")]
        [Tooltip("가구를 놓고 이 시간(게임 초) 안에 셋이 모일 수 있으면 구경하러 온다")]
        public float newFurnitureWindow = 600f;
        [Tooltip("친구가 스탠드를 켜러 가는 동안 스탠드가 기다려 주는 최대 시간 (실제 초)")]
        public float lampHoldSeconds = 15f;

        [Header("지나가며 인사 (S05)")]
        public Greeting[] greetings = Array.Empty<Greeting>();
        [Tooltip("이 거리 안으로 스치면 인사 (월드 단위, 1칸 = 0.5)")]
        public float greetDistance = 0.75f;
        [Tooltip("같은 쌍이 다시 인사하기까지 (게임 초)")]
        public float greetCooldown = 600f;
        public float greetSocial = 3f;
        [Tooltip("인사가 나오는 최소 친밀도 단계")]
        public int greetMinStage = 2;
        [Tooltip("인사 말풍선 시간 (실제 초)")]
        public float greetSeconds = 2.4f;
        public bool greetEnabled = true;

        /// <summary>지나가며 인사 한 줄: from이 to에게, 단계별 후보 중 무작위.</summary>
        [Serializable]
        public class Greeting
        {
            public string from, to;
            public string[] stage2 = Array.Empty<string>();
            public string[] stage3 = Array.Empty<string>();
            public string[] For(int stage) => stage >= 3 && stage3 != null && stage3.Length > 0 ? stage3 : stage2;
        }

        public enum Step { Gathering, Playing }
        public enum Outcome { Completed, Refused, Cancelled }

        /// <summary>진행 중인 장면.</summary>
        public class Scene
        {
            public InteractionData data;
            public CharacterController2D initiator, partner, third;   // partner·third는 없을 수 있다 (혼자·둘)
            public Furniture furniture;          // 짝 장면의 가구 (흔들의자 양보는 상대가 앉은 가구)
            public Furniture target;             // 모이는 곳의 가구 (새 가구·스탠드)
            public Vector2? point;               // 모이는 곳 (ToPoint)
            public bool accepted;
            public int stage;
            public InteractionBeat[] beats;
            public Step step;
            public int beat = -1;
            public float beatEnd, gatherEnd;
            public bool holdsLamps;              // 친구가 스탠드를 켜러 가는 중 (도착하면 놓아 준다)

            public CharacterController2D Of(InteractionRole r) => r == InteractionRole.Initiator ? initiator : r == InteractionRole.Partner ? partner : third;
            public IEnumerable<(CharacterController2D c, InteractionRole role)> Members()
            {
                if (initiator) yield return (initiator, InteractionRole.Initiator);
                if (partner) yield return (partner, InteractionRole.Partner);
                if (third) yield return (third, InteractionRole.Third);
            }
        }

        public Scene Current { get; private set; }
        /// <summary>마지막으로 취소된 까닭 (디버그·테스트).</summary>
        public string LastCancel { get; private set; }
        public bool Busy => Current != null;

        /// <summary>말풍선 (친구, 대사, 보일 시간 실제 초). UI가 연결한다.</summary>
        public static event Action<CharacterController2D, string, float> Said;
        public static event Action<Scene> Started;
        public static event Action<Scene, Outcome> Finished;
        /// <summary>지나가며 인사 (말한 친구, 들은 친구, 대사).</summary>
        public static event Action<CharacterController2D, CharacterController2D, string> Greeted;

        readonly Dictionary<string, double> _cooldownUntil = new Dictionary<string, double>();
        // 저절로 시작: 같이 앉은 한 번(가구 사용 한 번)마다 한 번만 굴린다
        readonly Dictionary<string, (ActionPlan a, ActionPlan b)> _rolled = new Dictionary<string, (ActionPlan, ActionPlan)>();
        readonly HashSet<string> _triggerDone = new HashSet<string>();   // 시간대 장면: "G02@2026-12-06"
        float _autoNext, _greetNext;
        double _lastSceneEnd = double.NegativeInfinity;   // 마지막 장면이 끝난 게임 시각 (빈도 상한)
        string _lastPair;                                  // 마지막 장면의 쌍 (같은 쌍 연속 금지)
        readonly Dictionary<string, double> _greetUntil = new Dictionary<string, double>();
        Furniture _newFurniture;                           // 막 놓은 가구 (구경하러 갈 곳)
        double _newFurnitureUntil;

        static double Now => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;

        void Awake() => I = this;

        void OnEnable() => DayCycle.LampsWanted += OnLampsWanted;

        void OnDisable() => DayCycle.LampsWanted -= OnLampsWanted;

        void Start()
        {
            if (FurnitureManager.I) FurnitureManager.I.FurniturePlaced += OnFurniturePlaced;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (FurnitureManager.I) FurnitureManager.I.FurniturePlaced -= OnFurniturePlaced;
        }

        // ---------- 찾기 ----------

        public InteractionData Find(string id)
        {
            foreach (var d in interactions) if (d && d.id == id) return d;
            return null;
        }

        public static CharacterController2D Character(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var c in CharacterController2D.All) if (c && c.config && c.config.id == id) return c;
            return null;
        }

        public double CooldownLeft(string id) => _cooldownUntil.TryGetValue(id, out var t) ? Math.Max(0.0, t - Now) : 0.0;

        public static int StageBetween(CharacterController2D a, CharacterController2D b) =>
            FriendBonds.I && a && b ? FriendBonds.I.Stage(a.config.id, b.config.id) : 1;

        /// <summary>장면 친구들 사이 가장 낮은 친밀도 단계 (혼자면 1).</summary>
        static int LowestStage(CharacterController2D a, CharacterController2D b, CharacterController2D c)
        {
            int s = 3; bool any = false;
            void P(CharacterController2D x, CharacterController2D y) { if (x && y) { s = Mathf.Min(s, StageBetween(x, y)); any = true; } }
            P(a, b); P(a, c); P(b, c);
            return any ? s : 1;
        }

        /// <summary>이 친구는 장면 동안 하던 일(가구 사용)을 계속하며 그 자리에서 말하는지. 짝 장면의 셋째는 걸어온다.</summary>
        public static bool KeepsActivity(InteractionData d, InteractionRole role) =>
            d && ((d.kind == InteractionKind.Pair && role != InteractionRole.Third) || (role == InteractionRole.Partner && d.partnerKeepsActivity));

        /// <summary>장면 조건에 맞는 가구를 쓰는 중인지.</summary>
        public static bool UsingFurniture(CharacterController2D c, InteractionData d)
        {
            if (!c || c.CurrentPhase != CharacterController2D.Phase.Interacting) return false;
            var f = c.CurrentPlan.furniture;
            if (!f || !f.data) return false;
            return d.furnitureIds == null || d.furnitureIds.Length == 0 || Array.IndexOf(d.furnitureIds, f.data.id) >= 0;
        }

        static bool DoingOneOf(CharacterController2D c, string[] ids)
        {
            if (ids == null || ids.Length == 0) return true;
            var b = c.CurrentPhase == CharacterController2D.Phase.Interacting ? c.CurrentPlan.behavior : null;
            return b && Array.IndexOf(ids, b.id) >= 0;
        }

        // ---------- 판정 ----------

        /// <summary>장면에 들어올 수 있는 상태인지 (잡혀 있음·연출·잠이 아님). allowSleeping이면 자는 친구도 된다.</summary>
        public bool Available(CharacterController2D c, out string reason, bool allowSleeping = false)
        {
            reason = null;
            if (!c || !c.config) reason = "없음";
            else if (c.IsHeld || c.IsDropping) reason = "잡혀 있음";
            else if (c.IsScripted || c.CurrentPhase == CharacterController2D.Phase.Event) reason = "연출 중";
            else if (c.IsSleeping && !allowSleeping) reason = "자는 중";
            return reason == null;
        }

        /// <summary>
        /// 장면을 시작할 수 있는지. 셋째(thirdId)는 데이터에서 찾는다. partnerId가 비면 혼자 하는 장면.
        /// force면 장면 조건(행동·감정·시간대·단계·욕구·쿨다운)은 건너뛴다 (가구 자리 조건은 그대로).
        /// </summary>
        public bool CanStart(InteractionData d, CharacterController2D init, CharacterController2D partner, out string reason, bool force = false)
        {
            reason = null;
            if (!d) { reason = "장면 없음"; return false; }
            if (Busy) { reason = "다른 장면 중"; return false; }
            if (PrologueController.Active || (DecorateMode.I && DecorateMode.I.Active)) { reason = "지금은 안 됨"; return false; }
            bool solo = string.IsNullOrEmpty(d.partnerId);
            var third = string.IsNullOrEmpty(d.thirdId) ? null : Character(d.thirdId);
            if (!init || (!solo && (!partner || init == partner)) || (!string.IsNullOrEmpty(d.thirdId) && (!third || third == init || third == partner)))
            { reason = "친구 없음"; return false; }
            bool keepI = KeepsActivity(d, InteractionRole.Initiator), keepP = KeepsActivity(d, InteractionRole.Partner);
            if (!Available(init, out reason, keepI && d.allowSleeping)) return false;
            if (partner && !Available(partner, out reason, d.allowSleeping)) return false;   // 걸어오는 친구는 깨워서 데려온다 (좋은 아침)
            if (third && !Available(third, out reason, d.allowSleeping)) return false;
            if (keepI && !UsingFurniture(init, d)) { reason = "주도 가구"; return false; }
            if (keepP && !UsingFurniture(partner, d)) { reason = "상대 가구"; return false; }
            if (d.kind == InteractionKind.Pair && init.CurrentPlan.furniture != partner.CurrentPlan.furniture) { reason = "다른 가구"; return false; }
            if (force) return true;

            if (CooldownLeft(d.id) > 0.0) { reason = "쿨다운"; return false; }
            if (LowestStage(init, partner, third) < d.minStage) { reason = "친밀도 부족"; return false; }
            if (d.phases != null && d.phases.Length > 0)
            {
                if (!DayCycle.I || Array.IndexOf(d.phases, DayCycle.I.Phase) < 0) { reason = "시간대"; return false; }
            }
            if (!DoingOneOf(init, d.initiatorBehaviors)) { reason = "주도 행동"; return false; }
            if (partner && !DoingOneOf(partner, d.partnerBehaviors)) { reason = "상대 행동"; return false; }
            if (d.requirePartnerEmotion && (!partner || partner.State.emotion != d.requiredEmotion)) { reason = "상대 감정"; return false; }
            if (d.needBelow > 0f && init.State.GetNeed(d.initiatorNeed) >= d.needBelow) { reason = "욕구"; return false; }
            return true;
        }

        public bool CanStart(InteractionData d, out string reason, bool force = false) =>
            CanStart(d, d ? Character(d.initiatorId) : null, d ? Character(d.partnerId) : null, out reason, force);

        /// <summary>상대가 받아 줄지 (감정·친밀도). force거나 상대가 없으면 언제나 받아 준다.</summary>
        public bool RollAccept(InteractionData d, CharacterController2D partner, int stage, bool force)
        {
            if (force || !partner) return true;
            if (d.refuseEmotions != null && Array.IndexOf(d.refuseEmotions, partner.State.emotion) >= 0) return false;
            return UnityEngine.Random.value < d.AcceptChance(stage);
        }

        // ---------- 스스로 거는 장면 (C단계) ----------

        /// <summary>마지막 장면 뒤로 빈도 상한이 남았는지 (게임 초).</summary>
        public double SceneGapLeft => Math.Max(0.0, _lastSceneEnd + sceneGapSeconds - Now);

        /// <summary>방금 장면을 한 쌍인지.</summary>
        public bool WasLastPair(CharacterController2D a, CharacterController2D b) =>
            a && b && _lastPair != null && _lastPair == FriendBonds.Key(a.config.id, b.config.id);

        /// <summary>
        /// 장면에 끌어들여도 되는 친구인지: 그 행동을 노리는 장면(우몽 독서 중 놀래기)이면 언제나,
        /// 아니면 대기·산책·휴식·조용한 취미 중일 때만 (밥 먹는 중엔 술래잡기를 걸지 않는다).
        /// </summary>
        public static bool Interruptible(InteractionData d, CharacterController2D partner)
        {
            if (!partner) return false;
            if (d && d.partnerBehaviors != null && d.partnerBehaviors.Length > 0) return true;
            switch (partner.CurrentPhase)
            {
                case CharacterController2D.Phase.Waiting: return true;
                case CharacterController2D.Phase.Moving: return partner.CurrentPlan.kind == PlanKind.Walk || partner.CurrentPlan.kind == PlanKind.Idle;
                case CharacterController2D.Phase.Interacting:
                    var b = partner.CurrentPlan.behavior;
                    return b && (b.category == BehaviorCategory.Rest || b.category == BehaviorCategory.HobbyQuiet);
            }
            return false;
        }

        /// <summary>
        /// 주도 친구가 할 일을 고를 때 이 장면을 후보로 넣을지 (BehaviorScheduler가 부른다).
        /// 장면 조건 + 빈도 상한 + 같은 쌍 연속 금지 + 상대를 끊어도 되는지.
        /// </summary>
        public bool CanSchedule(InteractionData d, CharacterController2D init, out CharacterController2D partner, out string reason)
        {
            partner = d ? Character(d.partnerId) : null;
            reason = null;
            if (!d || d.scheduleWeight <= 0f || d.kind != InteractionKind.Approach || d.partnerKeepsActivity || d.trigger != InteractionTrigger.None) { reason = "고르지 않는 장면"; return false; }
            if (!init || !init.config || init.config.id != d.initiatorId) { reason = "주도 아님"; return false; }
            if (SceneGapLeft > 0.0) { reason = "빈도 상한"; return false; }
            if (WasLastPair(init, partner)) { reason = "같은 쌍 연속"; return false; }
            if (!CanStart(d, init, partner, out reason)) return false;
            if (!Interruptible(d, partner)) { reason = "상대가 바쁨"; return false; }
            return true;
        }

        // ---------- 시작 ----------

        /// <summary>장면 id로 시작 (기본 주도·상대). force: 조건과 거절을 건너뛴다 (디버그·테스트).</summary>
        public bool TryStart(string id, bool force = false, bool? accept = null)
        {
            var d = Find(id);
            return d && TryStart(d, Character(d.initiatorId), Character(d.partnerId), force, accept);
        }

        /// <summary>장면을 시작한다. accept를 주면 수락 판정 대신 그 값을 쓴다. 모이는 곳이 필요한 장면은 알맞은 곳을 찾는다.</summary>
        public bool TryStart(InteractionData d, CharacterController2D init, CharacterController2D partner, bool force = false, bool? accept = null)
        {
            if (!d) return false;
            Vector2? point = null; Furniture target = null;
            if (d.gather == InteractionGather.ToPoint && !ResolvePoint(d, init, out point, out target)) return false;
            return TryStartAt(d, init, partner, point, target, force, accept);
        }

        /// <summary>모이는 곳(point·target)을 정해 시작한다.</summary>
        public bool TryStartAt(InteractionData d, CharacterController2D init, CharacterController2D partner, Vector2? point, Furniture target, bool force = false, bool? accept = null)
        {
            if (!CanStart(d, init, partner, out _, force)) return false;
            var third = Character(d.thirdId);
            int stage = LowestStage(init, partner, third);
            bool ok = accept ?? RollAccept(d, partner, stage, force);
            var v = d.VariantFor(stage);
            var beats = ok ? v?.beats : d.refuseBeats;
            if (beats == null || beats.Length == 0) return false;

            bool keepI = KeepsActivity(d, InteractionRole.Initiator), keepP = KeepsActivity(d, InteractionRole.Partner);
            var s = Current = new Scene
            {
                data = d, initiator = init, partner = partner, third = third, accepted = ok, stage = stage, beats = beats,
                furniture = keepP ? partner.CurrentPlan.furniture : keepI ? init.CurrentPlan.furniture : null,
                target = target, point = point,
                step = Step.Gathering, gatherEnd = Time.time + gatherTimeout,
            };
            // 하던 일을 계속하는 친구는 사용 시간만 멈추고, 아니면 연출로 넘긴다 (책 읽다 놀라는 식으로 포즈는 그대로)
            foreach (var (c, role) in s.Members())
                if (KeepsActivity(d, role)) c.InteractionPaused = true; else c.BeginScripted();

            if (!Gather(s)) { LastCancel = "길 없음"; Finish(Outcome.Cancelled); return false; }
            Started?.Invoke(s);
            if (d.kind == InteractionKind.Pair && !s.third)
            {
                s.step = Step.Playing;   // 이미 나란히 앉아 있다: 바로 말한다
                NextBeat(s);
            }
            return true;
        }

        /// <summary>걸어야 할 친구들을 모이는 자리로 보낸다. 길이 없고 너무 멀면 false.</summary>
        bool Gather(Scene s)
        {
            var d = s.data;
            var used = new List<Vector2>();   // 자리가 겹치지 않게 (가구 옆 칸이 막혀 같은 칸으로 몰리면 옆으로 비킨다)
            foreach (var (c, role) in s.Members()) if (KeepsActivity(d, role)) used.Add(c.transform.position);
            Vector2 Free(Vector2 want)
            {
                var first = Spot(want);
                foreach (var dx in new[] { 0f, 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f })
                    foreach (var dy in new[] { 0f, -0.5f })
                    {
                        var p = dx == 0f && dy == 0f ? first : Spot(want + new Vector2(dx, dy));
                        if (used.TrueForAll(u => Vector2.Distance(u, p) > 0.35f)) { used.Add(p); return p; }
                    }
                used.Add(first);
                return first;
            }
            bool Send(CharacterController2D c, Vector2 to, Vector2 near)
            {
                if (Vector2.Distance(c.transform.position, to) <= 0.05f || c.ScriptedWalkTo(to)) return true;
                return Vector2.Distance(c.transform.position, near) <= Mathf.Max(d.distance, 0.6f) * 2.5f;   // 길이 없으면 그 자리에서 (가까우면)
            }
            if (d.kind == InteractionKind.Pair)
                return !s.third || Send(s.third, Free(ThirdSpot(s.furniture, s.third, d.distance)), s.furniture.transform.position);

            switch (d.gather)
            {
                case InteractionGather.ToPoint:
                {
                    var p = s.point ?? (Vector2)s.initiator.transform.position;
                    var walkers = new List<CharacterController2D>();
                    foreach (var (c, _) in s.Members()) walkers.Add(c);
                    walkers.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));   // 왼쪽 친구는 왼쪽 자리로
                    if (s.target)
                    {
                        // 가구 둘레: 양옆에 서고, 셋째는 앞쪽 아래 (가구를 가리지 않게). 혼자면 가까운 옆
                        Vector2 f = s.target.transform.position;
                        float half = s.target.Renderer && s.target.Renderer.sprite ? s.target.Renderer.bounds.extents.x : 0.5f;
                        float side = Mathf.Max(0.8f, half + 0.55f);
                        Vector2 L = new Vector2(-side, -0.2f), R = new Vector2(side, -0.2f);
                        var offs = walkers.Count == 1 ? new[] { walkers[0].transform.position.x < f.x ? L : R }
                                 : walkers.Count == 2 ? new[] { L, R } : new[] { L, new Vector2(0f, -1.15f), R };
                        for (int i = 0; i < walkers.Count; i++)
                            if (!Send(walkers[i], Free(f + offs[Mathf.Min(i, offs.Length - 1)]), f)) return false;
                        return true;
                    }
                    float gap = Mathf.Max(0.9f, d.distance);
                    for (int i = 0; i < walkers.Count; i++)
                    {
                        float off = (i - (walkers.Count - 1) * 0.5f) * gap;
                        if (!Send(walkers[i], Free(p + new Vector2(off, 0f)), p)) return false;
                    }
                    return true;
                }
                case InteractionGather.ToInitiator:
                {
                    Vector2 a = s.initiator.transform.position;
                    used.Add(a);
                    int side = s.partner && s.partner.transform.position.x < a.x ? -1 : 1;
                    if (s.partner && !Send(s.partner, Free(a + new Vector2(side * d.distance, 0f)), a)) return false;
                    if (s.third && !Send(s.third, Free(a + new Vector2(-side * d.distance, 0f)), a)) return false;
                    return true;
                }
                default:   // ToPartner
                {
                    if (!s.partner) return true;
                    used.Add(s.partner.transform.position);
                    Vector2 meet = Free(MeetPoint(d, s.initiator, s.partner));
                    if (!Send(s.initiator, meet, s.partner.transform.position)) return false;
                    if (s.third)
                    {
                        Vector2 p = s.partner.transform.position;
                        float other = meet.x < p.x ? 1f : -1f;
                        if (!Send(s.third, Free(p + new Vector2(other * d.distance, 0f)), p)) return false;
                    }
                    return true;
                }
            }
        }

        static Vector2 Spot(Vector2 want)
        {
            var grid = RoomGrid.I;
            if (!grid) return want;
            var r = grid.WorldRect;
            want.x = Mathf.Clamp(want.x, r.xMin + 0.3f, r.xMax - 0.3f);
            want.y = Mathf.Clamp(want.y, r.yMin + 0.3f, r.yMax - 0.3f);
            return grid.NearestFreePoint(want);
        }

        /// <summary>짝 장면을 보러 온 셋째 자리: 가구 앞(조금 아래, 셋째가 온 쪽으로 살짝). 앉은 두 친구를 가리지 않게.</summary>
        static Vector2 ThirdSpot(Furniture f, CharacterController2D third, float distance)
        {
            Vector2 p = f.transform.position;
            int side = third.transform.position.x < p.x ? -1 : 1;
            return Spot(p + new Vector2(side * 0.25f, -Mathf.Max(0.6f, distance * 0.7f)));
        }

        /// <summary>주도 친구가 설 자리: 상대 옆(가까운 쪽) 또는 상대가 보는 반대쪽(뒤).</summary>
        public static Vector2 MeetPoint(InteractionData d, CharacterController2D init, CharacterController2D partner)
        {
            Vector2 p = partner.transform.position;
            int side = d.approach == InteractionApproach.Behind
                ? -partner.motion.Facing
                : (init.transform.position.x < p.x ? -1 : 1);
            var grid = RoomGrid.I;
            Vector2 want = p + new Vector2(side * d.distance, 0f);
            if (grid)
            {
                var r = grid.WorldRect;
                if (want.x < r.xMin + 0.3f || want.x > r.xMax - 0.3f) want = p + new Vector2(-side * d.distance, 0f);   // 벽에 붙어 있으면 반대쪽
                want = grid.NearestFreePoint(want);
            }
            return want;
        }

        /// <summary>모이는 곳: 창문 아래(시간대 장면), 새 가구 앞, 가까운 스탠드 앞. 찾지 못하면 false.</summary>
        public bool ResolvePoint(InteractionData d, CharacterController2D init, out Vector2? point, out Furniture target)
        {
            point = null; target = null;
            switch (d.trigger)
            {
                case InteractionTrigger.NewFurniture:
                    target = _newFurniture;
                    if (!target && FurnitureManager.I)
                        for (int i = FurnitureManager.I.Placed.Count - 1; i >= 0 && !target; i--)
                            if (FurnitureManager.I.Placed[i] && !FurnitureManager.I.Placed[i].data.flatOnFloor) target = FurnitureManager.I.Placed[i];
                    break;
                case InteractionTrigger.LampsOn:
                case InteractionTrigger.LampsOff:
                    target = NearestLamp(init ? (Vector2)init.transform.position : Vector2.zero);
                    break;
                default:
                    point = WindowPoint();
                    return point != null;
            }
            if (!target) return false;
            point = FrontOf(target);
            return true;
        }

        /// <summary>가구 앞 바닥 (조금 아래).</summary>
        public static Vector2 FrontOf(Furniture f) =>
            f.data && f.data.onWall && RoomGrid.I
                ? Spot(new Vector2(f.transform.position.x, RoomGrid.I.WorldRect.yMax - 0.4f))   // 벽 장식은 그 아래 바닥
                : Spot((Vector2)f.transform.position + new Vector2(0f, -0.55f));

        /// <summary>창문 아래 바닥.</summary>
        public static Vector2? WindowPoint()
        {
            var day = DayCycle.I; var grid = RoomGrid.I;
            if (!day || !day.frameRenderer || !grid) return null;
            return Spot(new Vector2(day.frameRenderer.bounds.center.x, grid.WorldRect.yMax - 0.4f));
        }

        static Furniture NearestLamp(Vector2 from)
        {
            Furniture best = null; float bd = float.MaxValue;
            if (FurnitureManager.I)
                foreach (var f in FurnitureManager.I.Placed)
                {
                    if (!f || !f.data || !f.data.nightLight || !f.gameObject.activeInHierarchy) continue;
                    float dd = Vector2.Distance(from, f.transform.position);
                    if (dd < bd) { bd = dd; best = f; }
                }
            return best;
        }

        /// <summary>장면을 멈춘다 (결과 없음).</summary>
        public void Cancel()
        {
            if (Busy) { LastCancel = "취소"; Finish(Outcome.Cancelled); }
        }

        // ---------- 저절로 시작 ----------

        /// <summary>
        /// 저절로 시작할 장면을 살핀다 (목록 순서가 우선순위).
        /// trigger 장면: 시간대 시작·새 가구·먼지. autoChance 장면: 같이 앉은 한 번(Approach는 상대가 앉은 한 번)마다 한 번만 굴린다.
        /// 걸어오는 장면은 주도 친구가 한가할 때만.
        /// </summary>
        public bool TryAutoStart()
        {
            if (Busy || interactions == null) return false;
            foreach (var d in interactions)
            {
                if (!d) continue;
                if (d.trigger != InteractionTrigger.None) { if (TryTrigger(d)) return true; continue; }
                if (d.autoChance <= 0f) continue;
                var init = Character(d.initiatorId);
                var partner = Character(d.partnerId);
                if (!init || !partner) continue;
                if (d.kind == InteractionKind.Approach && (init.CurrentPhase != CharacterController2D.Phase.Waiting || SceneGapLeft > 0.0 || WasLastPair(init, partner))) continue;
                if (!CanStart(d, init, partner, out _)) continue;
                var third = Character(d.thirdId);
                if (third && !Interruptible(null, third)) continue;   // 셋째가 밥 먹는 중이면 부르지 않는다

                var token = (d.kind == InteractionKind.Pair ? init.CurrentPlan : null, partner.CurrentPlan);
                if (_rolled.TryGetValue(d.id, out var t) && ReferenceEquals(t.a, token.Item1) && ReferenceEquals(t.b, token.Item2)) continue;
                _rolled[d.id] = token;
                if (UnityEngine.Random.value >= d.autoChance) continue;
                if (TryStart(d, init, partner)) return true;
            }
            return false;
        }

        /// <summary>시간대 시작 장면을 오늘 이미 했는지의 열쇠.</summary>
        static string DayKey(InteractionData d) => d.id + "@" + (GameClock.I ? GameClock.I.Now.ToString("yyyy-MM-dd") : "");

        /// <summary>시간대가 시작하고 windowMinutes 안인지 (그 시간대 장면만).</summary>
        public static bool InPhaseWindow(InteractionData d)
        {
            var day = DayCycle.I;
            return day && d.phases != null && Array.IndexOf(d.phases, day.Phase) >= 0 && day.HoursIntoPhase * 60f <= d.windowMinutes;
        }

        /// <summary>trigger 장면 하나를 살펴 조건이 맞으면 시작한다.</summary>
        bool TryTrigger(InteractionData d)
        {
            var init = Character(d.initiatorId);
            var partner = Character(d.partnerId);
            if (!init) return false;
            Vector2? point = null; Furniture target = null;
            switch (d.trigger)
            {
                case InteractionTrigger.PhaseStart:
                    if (!InPhaseWindow(d) || _triggerDone.Contains(DayKey(d))) return false;
                    break;
                case InteractionTrigger.NewFurniture:
                    if (!_newFurniture || !_newFurniture.gameObject.activeInHierarchy || Now > _newFurnitureUntil) return false;
                    if (d.furnitureMood != MoodTag.None && _newFurniture.data.mood != d.furnitureMood) return false;
                    if (BehaviorScheduler.I && BehaviorScheduler.I.TrialPending) return false;   // 한 친구가 먼저 써 보고 나서 구경
                    foreach (var c in new[] { init, partner, Character(d.thirdId) }) if (c && c.CurrentPlan.forced) return false;
                    break;
                case InteractionTrigger.Dust:
                    if (!DustManager.I || DustManager.I.Count < d.dustAtLeast) return false;
                    break;
                default:
                    return false;   // 스탠드는 DayCycle이 부른다 (OnLampsWanted)
            }
            if (!CanStart(d, init, partner, out _)) return false;
            foreach (var c in new[] { init, partner, Character(d.thirdId) })
            {
                if (!c || (d.allowSleeping && c.IsSleeping)) continue;
                if (!Interruptible(null, c)) return false;   // 누가 밥 먹는 중이면 조금 뒤에 (새 가구를 써 보는 친구가 다 쓰면 그때 모여 구경)
            }
            if (d.gather == InteractionGather.ToPoint && !ResolvePoint(d, init, out point, out target)) return false;
            if (!TryStartAt(d, init, partner, point, target)) return false;
            if (d.trigger == InteractionTrigger.PhaseStart) _triggerDone.Add(DayKey(d));
            if (d.trigger == InteractionTrigger.NewFurniture) _newFurniture = null;   // 한 가구에 한 번
            return true;
        }

        void OnFurniturePlaced(Furniture f)
        {
            if (!f || !f.data || f.data.flatOnFloor) return;   // 깔개는 구경하러 오지 않는다
            _newFurniture = f;
            _newFurnitureUntil = Now + newFurnitureWindow;
        }

        /// <summary>방이 어두워져(밝아져) 스탠드를 켤(끌) 때: 한가한 친구가 직접 켜러 간다. 아무도 못 가면 저절로.</summary>
        void OnLampsWanted(bool on)
        {
            if (!autoStart || Busy || interactions == null) return;
            var want = on ? InteractionTrigger.LampsOn : InteractionTrigger.LampsOff;
            foreach (var d in interactions)
            {
                if (!d || d.trigger != want) continue;
                var init = Character(d.initiatorId);
                if (!init || !CanStart(d, init, Character(d.partnerId), out _) || !Interruptible(null, init)) continue;
                if (!ResolvePoint(d, init, out var point, out var target)) return;   // 스탠드가 없다
                if (!TryStartAt(d, init, Character(d.partnerId), point, target)) continue;
                Current.holdsLamps = true;
                DayCycle.I.HoldLampSwitch(lampHoldSeconds);   // 친구가 스위치에 닿을 때까지 기다린다
                return;
            }
        }

        // ---------- 진행 ----------

        void Update()
        {
            var s = Current;
            if (s == null)
            {
                if (autoStart && Time.time >= _autoNext)
                {
                    _autoNext = Time.time + autoInterval;
                    TryAutoStart();
                }
                if (greetEnabled && !Busy && Time.time >= _greetNext)
                {
                    _greetNext = Time.time + 0.25f;
                    TryAnyGreeting();
                }
                return;
            }
            foreach (var (c, role) in s.Members())
                if (!Valid(s, c, role)) { LastCancel = $"{c?.config.id} 자리 이탈 ({role})"; Finish(Outcome.Cancelled); return; }
            if (PrologueController.Active || (DecorateMode.I && DecorateMode.I.Active)) { LastCancel = "지금은 안 됨"; Finish(Outcome.Cancelled); return; }

            if (s.step == Step.Gathering)
            {
                foreach (var (c, _) in s.Members())
                    if (c.IsScriptedWalking)
                    {
                        if (Time.time > s.gatherEnd) { LastCancel = $"{c.config.id} 도착 못 함 ({(Vector2)c.transform.position} → {c.CurrentPlan.target})"; Finish(Outcome.Cancelled); }
                        return;
                    }
                FaceIn(s);
                if (!string.IsNullOrEmpty(s.data.holdPose))
                    foreach (var (c, role) in s.Members()) if (!KeepsActivity(s.data, role)) SetPose(c, s.data.holdPose, MotionType.Breathe);
                s.step = Step.Playing;
                if (s.holdsLamps && DayCycle.I) DayCycle.I.ReleaseLampSwitch();   // 딸깍: 스탠드에 닿았다
                NextBeat(s);
                return;
            }
            if (Time.time >= s.beatEnd) NextBeat(s);
        }

        /// <summary>장면이 이어질 수 있는지: 연출 친구는 연출 그대로, 하던 일을 계속하는 친구는 그 가구에 그대로.</summary>
        static bool Valid(Scene s, CharacterController2D c, InteractionRole role)
        {
            if (!c || c.IsHeld || c.IsDropping) return false;
            if (!KeepsActivity(s.data, role)) return c.IsScripted;
            return !c.IsScripted && c.InteractionPaused
                && c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.furniture == s.furniture;
        }

        /// <summary>
        /// 모인 뒤 서로 보기: 둘이면 마주 보고, 셋 이상이면 가운데(모인 곳·주도·상대)를 본다. 앉은 친구는 가구 방향 그대로.
        /// </summary>
        static void FaceIn(Scene s)
        {
            var d = s.data;
            Vector2 center;
            if (s.target) center = s.target.transform.position;
            else if (d.kind == InteractionKind.Pair && s.furniture) center = s.furniture.transform.position;
            else if (d.gather == InteractionGather.ToPoint && s.point.HasValue && !s.partner) center = s.point.Value;
            else if (!s.third && s.partner)
            {
                float dx = s.partner.transform.position.x - s.initiator.transform.position.x;
                int dir = Mathf.Abs(dx) < 0.01f ? 1 : (int)Mathf.Sign(dx);
                if (!KeepsActivity(d, InteractionRole.Initiator)) s.initiator.motion.SetFacing(dir);
                if (!KeepsActivity(d, InteractionRole.Partner)) s.partner.motion.SetFacing(-dir);
                return;
            }
            else
            {
                center = Vector2.zero; int n = 0;
                foreach (var (c, _) in s.Members()) { center += (Vector2)c.transform.position; n++; }
                center /= Mathf.Max(1, n);
            }
            foreach (var (c, role) in s.Members())
            {
                if (KeepsActivity(d, role)) continue;
                float dx = center.x - c.transform.position.x;
                if (Mathf.Abs(dx) > 0.08f) c.motion.SetFacing((int)Mathf.Sign(dx));
            }
        }

        void NextBeat(Scene s)
        {
            s.beat++;
            if (s.beat >= s.beats.Length) { Finish(s.accepted ? Outcome.Completed : Outcome.Refused); return; }
            var b = s.beats[s.beat];
            var c = s.Of(b.who) ?? s.initiator;
            float len = BeatSeconds(b);
            if (KeepsActivity(s.data, b.who))
            {
                // 앉은 채로: 포즈를 비우면 하던 포즈 그대로 톡 튀고, 정하면 그 마디 동안만 바꿨다가 돌아온다
                if (string.IsNullOrEmpty(b.pose)) c.PlayReaction(null, MotionType.None, len);
                else c.PlayReaction(b.pose, b.motion, len);
            }
            else SetPose(c, b.pose, b.motion);
            s.beatEnd = Time.time + len;
            if (!string.IsNullOrEmpty(b.line)) Said?.Invoke(c, b.line, Mathf.Max(0.5f, len - beatGap) / Mathf.Max(1f, Time.timeScale));   // 말풍선은 실제 시간으로 보인다
        }

        /// <summary>마디 길이 (초, 배속을 따른다): 정해 두지 않았으면 2.2초 + 글자당 0.05초, 최대 3.5초. 말이 없으면 1.2초.</summary>
        public static float BeatSeconds(InteractionBeat b)
        {
            if (b.seconds > 0f) return b.seconds;
            if (string.IsNullOrEmpty(b.line)) return 1.2f;
            return Mathf.Clamp(2.2f + 0.05f * b.line.Length, 2.2f, 3.5f);
        }

        static void SetPose(CharacterController2D c, string key, MotionType m)
        {
            var cfg = c.config;
            if (!string.IsNullOrEmpty(key))   // 비우면 지금 포즈 그대로 (모인 뒤 포즈·하던 포즈)
            {
                var pose = cfg.HasPose(key) ? cfg.GetPoseVariant(key) : cfg.GetPose("stand");
                if (pose) c.motion.SetPose(pose);
            }
            c.motion.SetMotion(m);
        }

        void Finish(Outcome o)
        {
            var s = Current;
            if (s == null) return;
            Current = null;
            var d = s.data;
            double now = Now;
            if (s.holdsLamps && DayCycle.I) DayCycle.I.ReleaseLampSwitch();
            if (o == Outcome.Completed)
            {
                ApplyResults(s);
                _cooldownUntil[d.id] = now + d.cooldownSeconds;
            }
            else if (o == Outcome.Refused)
            {
                if (s.initiator) s.initiator.SetEmotion(Emotion.Sulky, refusedSulkMinutes);
                _cooldownUntil[d.id] = now + d.cooldownSeconds * 0.5;
            }
            if (o != Outcome.Cancelled && s.initiator && s.partner)
            {
                if (!s.third) _lastPair = FriendBonds.Key(s.initiator.config.id, s.partner.config.id);
                if (d.kind == InteractionKind.Approach) _lastSceneEnd = now;   // 가구 짝 장면은 빈도 상한에 세지 않는다
            }
            foreach (var (c, role) in s.Members()) Release(c, KeepsActivity(d, role));
            Finished?.Invoke(s, o);
        }

        void Release(CharacterController2D c, bool keeps)
        {
            if (!c) return;
            if (keeps) c.InteractionPaused = false;   // 하던 일을 마저 한다
            else c.EndScripted(endWait);
        }

        void ApplyResults(Scene s)
        {
            var d = s.data;
            var a = s.initiator;
            var all = new List<CharacterController2D>();
            foreach (var (c, _) in s.Members()) all.Add(c);
            var others = all.FindAll(c => c != a);   // 상대와 셋째는 같은 결과를 받는다
            if (d.initiatorRestore != 0f) a.State.AddNeed(d.initiatorRestoreNeed, d.initiatorRestore);
            if (d.partnerRestore != 0f) foreach (var o in others) o.State.AddNeed(d.partnerRestoreNeed, d.partnerRestore);
            if (d.socialRestore != 0f && all.Count > 1) foreach (var c in all) c.State.AddNeed(NeedType.Social, d.socialRestore);
            if (d.clearsPartnerEmotion && s.partner) s.partner.SetEmotion(Emotion.Calm, 0f);
            if (d.initiatorEmotion != Emotion.Calm) a.SetEmotion(d.initiatorEmotion, d.emotionMinutes);
            if (d.partnerEmotion != Emotion.Calm) foreach (var o in others) o.SetEmotion(d.partnerEmotion, d.emotionMinutes);
            if (d.boostMinutes > 0f && BehaviorScheduler.I) foreach (var c in all) BehaviorScheduler.I.Boost(c, d.boostCategory, d.boostMultiplier, d.boostMinutes);
            if (FriendBonds.I && d.bondGain > 0)
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        FriendBonds.I.Add(all[i].config.id, all[j].config.id, d.bondGain);
        }

        // ---------- 지나가며 인사 (S05) ----------

        public Greeting FindGreeting(string from, string to)
        {
            if (greetings != null) foreach (var g in greetings) if (g != null && g.from == from && g.to == to) return g;
            return null;
        }

        public double GreetCooldownLeft(CharacterController2D a, CharacterController2D b) =>
            a && b && _greetUntil.TryGetValue(FriendBonds.Key(a.config.id, b.config.id), out var t) ? Math.Max(0.0, t - Now) : 0.0;

        static bool Walking(CharacterController2D c) => c.CurrentPhase == CharacterController2D.Phase.Moving;

        /// <summary>둘이 인사할 수 있는지: 한 명 이상 걷는 중, 1칸 남짓 안, 친한 사이 이상, 쌍 쿨다운 끝.</summary>
        public bool CanGreet(CharacterController2D a, CharacterController2D b, out string reason)
        {
            reason = null;
            if (!a || !b || a == b) { reason = "친구 없음"; return false; }
            if (Busy) { reason = "장면 중"; return false; }
            if (PrologueController.Active || (DecorateMode.I && DecorateMode.I.Active)) { reason = "지금은 안 됨"; return false; }
            if (!Available(a, out reason) || !Available(b, out reason)) return false;
            if (!Walking(a) && !Walking(b)) { reason = "걷는 친구 없음"; return false; }
            if (Vector2.Distance(a.transform.position, b.transform.position) > greetDistance) { reason = "멂"; return false; }
            if (StageBetween(a, b) < greetMinStage) { reason = "친밀도 부족"; return false; }
            if (GreetCooldownLeft(a, b) > 0.0) { reason = "쿨다운"; return false; }
            return true;
        }

        /// <summary>인사 한 줄: 걷는 친구가 말한다 (둘 다 걸으면 무작위). 말한 대사를 돌려준다 (못 하면 null).</summary>
        public string TryGreet(CharacterController2D a, CharacterController2D b)
        {
            if (!CanGreet(a, b, out _)) return null;
            var speaker = Walking(a) && Walking(b) ? (UnityEngine.Random.value < 0.5f ? a : b) : Walking(a) ? a : b;
            var listener = speaker == a ? b : a;
            var g = FindGreeting(speaker.config.id, listener.config.id);
            var lines = g?.For(StageBetween(a, b));
            if (lines == null || lines.Length == 0) return null;
            string line = lines[UnityEngine.Random.Range(0, lines.Length)];
            _greetUntil[FriendBonds.Key(a.config.id, b.config.id)] = Now + greetCooldown;
            if (greetSocial != 0f) { a.State.AddNeed(NeedType.Social, greetSocial); b.State.AddNeed(NeedType.Social, greetSocial); }
            Said?.Invoke(speaker, line, greetSeconds);
            Greeted?.Invoke(speaker, listener, line);
            return line;
        }

        void TryAnyGreeting()
        {
            var all = CharacterController2D.All;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (TryGreet(all[i], all[j]) != null) return;   // 한 번에 한 마디
        }

        /// <summary>테스트: 쿨다운·저절로 시작 기록·빈도 상한·인사 쿨다운·시간대 장면 기록·새 가구를 지운다.</summary>
        public void ClearCooldowns()
        {
            _cooldownUntil.Clear();
            _rolled.Clear();
            _greetUntil.Clear();
            _triggerDone.Clear();
            _lastSceneEnd = double.NegativeInfinity;
            _lastPair = null;
            _newFurniture = null;
        }
    }
}
