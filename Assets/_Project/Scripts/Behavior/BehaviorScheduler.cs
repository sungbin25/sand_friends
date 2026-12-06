using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 행동 후보 평가 (보완서 '행동 선택 공식').
    /// Score = W성격 × (1 + (100 − 욕구)/100) × M시간대 × M감정 × P반복 + B미발견
    /// 점수 상위 N개 안에서 점수 비례 가중 랜덤으로 하나를 고른다.
    /// </summary>
    public class BehaviorScheduler : MonoBehaviour
    {
        public static BehaviorScheduler I { get; private set; }

        public GameBalance balance;

        struct Candidate
        {
            public ActionPlan plan;
            public float score;
        }

        struct Forced
        {
            public BehaviorData behavior;
            public Furniture furniture;
            public double deadline;
        }

        readonly Dictionary<CharacterController2D, Forced> _forced = new Dictionary<CharacterController2D, Forced>();
        readonly Dictionary<CharacterController2D, string> _lastDecision = new Dictionary<CharacterController2D, string>();
        readonly List<Candidate> _cands = new List<Candidate>();
        readonly Dictionary<CharacterController2D, (BehaviorCategory cat, float mult, double until)> _boost =
            new Dictionary<CharacterController2D, (BehaviorCategory, float, double)>();

        /// <summary>한동안 이 행동 종류를 더 잘 고른다 (잘 자 인사 뒤 휴식, 다 같이 청소 뒤 청소). 게임 분.</summary>
        public void Boost(CharacterController2D c, BehaviorCategory cat, float multiplier, float minutes)
        {
            if (!c || multiplier == 1f || minutes <= 0f) return;
            _boost[c] = (cat, multiplier, Now + minutes * 60.0);
        }

        /// <summary>새 가구를 써 보기로 한 친구가 아직 고르지 않았는지 (구매 직후 보장). 새 가구 구경은 그 뒤에.</summary>
        public bool TrialPending => _forced.Count > 0;

        public float BoostFor(CharacterController2D c, BehaviorCategory cat) =>
            c && _boost.TryGetValue(c, out var b) && b.cat == cat && Now < b.until ? b.mult : 1f;

        double Now => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            if (FurnitureManager.I) FurnitureManager.I.FurniturePlaced += OnFurniturePlaced;
        }

        public string GetLastDecision(CharacterController2D c) =>
            _lastDecision.TryGetValue(c, out var s) ? s : "";

        public ActionPlan Choose(CharacterController2D c)
        {
            double now = Now;
            var st = c.State;

            // 구매 직후 보장: 운에 맡기지 않는다
            if (_forced.TryGetValue(c, out var f))
            {
                _forced.Remove(c);
                if (f.furniture && f.furniture.HasFreeSlot())
                {
                    int slot = f.furniture.Reserve(c, c.transform.position);
                    if (slot >= 0)
                    {
                        _lastDecision[c] = $"[보장] {f.behavior.id} {f.behavior.displayName}";
                        return new ActionPlan { kind = PlanKind.Behavior, behavior = f.behavior, furniture = f.furniture, slot = slot, forced = true };
                    }
                }
            }

            _cands.Clear();
            if (c.config.freeBehaviors != null)
                foreach (var b in c.config.freeBehaviors)
                {
                    if (!b || st.OnCooldown(b.id, now)) continue;
                    _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Behavior, behavior = b }, score = Score(c, b, false) });
                }

            if (FurnitureManager.I)
                foreach (var fu in FurnitureManager.I.Placed)
                {
                    if (!fu || !fu.data || fu.data.advertisements == null || !fu.HasFreeSlot()) continue;
                    float dist = Vector2.Distance(c.transform.position, fu.transform.position);
                    float distMul = 1f / (1f + balance.distanceWeight * dist);
                    foreach (var b in fu.data.advertisements)
                    {
                        if (!b || b.characterId != c.config.id || st.OnCooldown(b.id, now)) continue;
                        _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Behavior, behavior = b, furniture = fu }, score = Score(c, b, true, distMul, fu) });
                    }
                }

            // 친구에게 걸어가 하는 장면 (조건·빈도 상한·같은 쌍 연속·상대를 끊어도 되는지는 FriendInteractions가 판정)
            var fi = FriendInteractions.I;
            if (fi && fi.interactions != null)
                foreach (var d in fi.interactions)
                {
                    if (!d || d.scheduleWeight <= 0f || d.initiatorId != c.config.id) continue;
                    if (!fi.CanSchedule(d, c, out var partner, out _)) continue;
                    _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Scene, scene = d }, score = SceneScore(c, d, partner) });
                }

            _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Walk }, score = balance.walkScore });
            _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Idle }, score = balance.idleScore });

            _cands.Sort((a, b) => b.score.CompareTo(a.score));
            int n = Mathf.Min(Mathf.Max(1, balance.topCandidates), _cands.Count);
            float total = 0f;
            for (int i = 0; i < n; i++) total += _cands[i].score;

            float r = Random.value * total;
            int pick = n - 1;
            for (int i = 0; i < n; i++)
            {
                r -= _cands[i].score;
                if (r <= 0f) { pick = i; break; }
            }

            var sb = new StringBuilder();
            for (int i = 0; i < n; i++)
                sb.Append(i == pick ? "▶" : "  ").Append(_cands[i].plan.Label)
                  .Append($" {_cands[i].score:F2} ({_cands[i].score / total:P0})\n");
            _lastDecision[c] = sb.ToString();

            var plan = _cands[pick].plan;
            if (plan.furniture)
            {
                plan.slot = plan.furniture.Reserve(c, c.transform.position);
                if (plan.slot < 0) return new ActionPlan { kind = PlanKind.Idle };
            }
            return plan;
        }

        /// <summary>
        /// 보완서 공식에 거리 가중(distMul)을 곱한다. 미발견 보너스는 거리와 상관없이 더해
        /// 새 가구를 멀리 놓아도 첫 사용을 보러 오게 한다.
        /// </summary>
        public float Score(CharacterController2D c, BehaviorData b, bool usesFurniture, float distMul = 1f, Furniture furniture = null)
        {
            var st = c.State;
            float w = c.config.GetWeight(b.category);
            float needTerm = 1f + (100f - st.GetNeed(b.need)) / 100f;
            float score = w * needTerm * TimeMultiplier(c, b.category) * EmotionMultiplier(st.emotion, b.category)
                          * st.RepeatPenalty(b.id, balance) * distMul * BoostFor(c, b.category);
            if (furniture)
            {
                if (c.config.LikesFurniture(furniture.data)) score *= balance.favoriteFurnitureScoreMultiplier;   // 좋아하는 가구
                if (DustManager.I && DustManager.I.IsDustyNear(furniture.transform.position)) score *= balance.dustyFurnitureMultiplier;   // 먼지 뭉치 근처는 피한다
            }
            // 청소하는 친구는 먼지가 많으면 청소부터
            if (b.category == BehaviorCategory.Clean && DustManager.I && DustManager.I.WantsCleaning(c)) score *= balance.cleanerScoreMultiplier;
            if (usesFurniture && !st.discovered.Contains(b.id)) score += balance.undiscoveredBonus;
            return score;
        }

        /// <summary>
        /// 장면 점수 = W성격(Social) × (1 + (100 − 사교 욕구)/100) × M시간대 × M감정 × 친밀도 보정 × 장면 가중치.
        /// </summary>
        public float SceneScore(CharacterController2D c, InteractionData d, CharacterController2D partner)
        {
            var st = c.State;
            float w = c.config.GetWeight(BehaviorCategory.Social);
            float needTerm = 1f + (100f - st.GetNeed(NeedType.Social)) / 100f;
            var fi = FriendInteractions.I;
            int stage = FriendInteractions.StageBetween(c, partner);
            float bond = 1f + (fi ? fi.stageScoreBonus : 0.15f) * (stage - 1);
            return w * needTerm * TimeMultiplier(c, BehaviorCategory.Social) * EmotionMultiplier(st.emotion, BehaviorCategory.Social) * bond * d.scheduleWeight;
        }

        float TimeMultiplier(CharacterController2D c, BehaviorCategory cat)
        {
            if (!GameClock.I) return 1f;
            var period = GameClock.I.Period;
            float m = 1f;
            if (period == TimeOfDay.Night)
            {
                if (cat == BehaviorCategory.Rest) m *= balance.nightRestMultiplier;
                if (cat == BehaviorCategory.HobbyActive) m *= balance.nightActiveMultiplier;
            }
            if (period == c.config.preferredPeriod && c.config.GetWeight(cat) >= balance.preferredWeightThreshold)
                m *= balance.preferredPeriodMultiplier;
            return m;
        }

        float EmotionMultiplier(Emotion e, BehaviorCategory cat)
        {
            if (e == Emotion.Angry && cat == BehaviorCategory.Social) return balance.angrySocialMultiplier;
            if (e == Emotion.Joy && cat == BehaviorCategory.HobbyActive) return balance.joyPlayMultiplier;
            if (e == Emotion.Sleepy && cat == BehaviorCategory.Rest) return 1.5f;
            return 1f;
        }

        /// <summary>
        /// 산책 목적지: 다른 친구·그 목적지·가구 사용 지점에서 떨어진 바닥 지점.
        /// maxRange를 주면 현재 위치 근처에서만 찾는다 (가구에서 내려올 때).
        /// </summary>
        public Vector2 PickFreeSpot(CharacterController2D c, float maxRange = 0f)
        {
            var grid = RoomGrid.I;
            Vector2 here = c.transform.position;
            Vector2 best = grid ? grid.NearestFreePoint(grid.ClampToGrid(here)) : here;
            float bestScore = float.MinValue;
            float idealTravel = maxRange > 0f ? maxRange * 0.7f : 2f;
            for (int i = 0; i < 16; i++)
            {
                Vector2 p = maxRange > 0f ? here + Random.insideUnitCircle * maxRange
                          : grid ? grid.RandomFreePoint() : here + Random.insideUnitCircle * 2f;
                if (grid)
                {
                    p = grid.ClampToGrid(p);
                    if (!grid.IsFreeWorld(p)) continue; // 가구 칸에는 서지 않는다
                }
                float minD = float.MaxValue;
                foreach (var o in CharacterController2D.All)
                {
                    if (o == c) continue;
                    minD = Mathf.Min(minD, Vector2.Distance(p, o.transform.position));
                    if (o.CurrentPhase == CharacterController2D.Phase.Moving)
                        minD = Mathf.Min(minD, Vector2.Distance(p, o.CurrentPlan.target));
                }
                if (FurnitureManager.I)
                    foreach (var f in FurnitureManager.I.Placed)
                        for (int k = 0; k < f.SlotCount; k++)
                            minD = Mathf.Min(minD, Vector2.Distance(p, f.GetUsePoint(k)) + 0.3f);
                float travel = Vector2.Distance(p, here);
                // 가까운 친구·사용 지점은 피하고, 너무 멀거나 너무 가까운 산책은 덜 선호
                float s = Mathf.Min(minD, 2.5f) - Mathf.Abs(travel - idealTravel) * 0.3f;
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best;
        }

        // ---------- 구매 직후 보장 ----------

        void OnFurniturePlaced(Furniture f)
        {
            if (!f.data || f.data.advertisements == null) return;
            CharacterController2D bestC = null; BehaviorData bestB = null; float bestW = float.MinValue;
            foreach (var c in CharacterController2D.All)
                foreach (var b in f.data.advertisements)
                {
                    if (!b || b.characterId != c.config.id) continue;
                    float w = c.config.GetWeight(b.category);
                    if (w > bestW) { bestW = w; bestC = c; bestB = b; }
                }
            if (!bestC) return;
            _forced[bestC] = new Forced { behavior = bestB, furniture = f, deadline = Now + balance.placementGuaranteeSeconds };
            bestC.RequestDecisionWithin(balance.placementGuaranteeSeconds * 0.5f);
        }
    }
}
