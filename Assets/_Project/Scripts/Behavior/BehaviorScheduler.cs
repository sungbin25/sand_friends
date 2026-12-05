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
                    foreach (var b in fu.data.advertisements)
                    {
                        if (!b || b.characterId != c.config.id || st.OnCooldown(b.id, now)) continue;
                        _cands.Add(new Candidate { plan = new ActionPlan { kind = PlanKind.Behavior, behavior = b, furniture = fu }, score = Score(c, b, true) });
                    }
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

        public float Score(CharacterController2D c, BehaviorData b, bool usesFurniture)
        {
            var st = c.State;
            float w = c.config.GetWeight(b.category);
            float needTerm = 1f + (100f - st.GetNeed(b.need)) / 100f;
            float score = w * needTerm * TimeMultiplier(b.category) * EmotionMultiplier(st.emotion, b.category) * st.RepeatPenalty(b.id, balance);
            if (usesFurniture && !st.discovered.Contains(b.id)) score += balance.undiscoveredBonus;
            return score;
        }

        float TimeMultiplier(BehaviorCategory cat)
        {
            if (!GameClock.I || GameClock.I.Period != TimeOfDay.Night) return 1f;
            if (cat == BehaviorCategory.Rest) return balance.nightRestMultiplier;
            if (cat == BehaviorCategory.HobbyActive) return balance.nightActiveMultiplier;
            return 1f;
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
            var room = RoomArea.I;
            Vector2 here = c.transform.position;
            Vector2 best = here;
            float bestScore = float.MinValue;
            float idealTravel = maxRange > 0f ? maxRange * 0.7f : 2f;
            for (int i = 0; i < 16; i++)
            {
                Vector2 p = maxRange > 0f ? here + Random.insideUnitCircle * maxRange
                          : room ? room.RandomPoint() : here + Random.insideUnitCircle * 2f;
                if (room) p = room.Clamp(p);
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
