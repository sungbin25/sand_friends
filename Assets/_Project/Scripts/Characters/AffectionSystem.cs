using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 플레이어와 각 친구 사이의 호감도 (친구끼리의 친밀도와는 별개).
    /// 누적값은 떨어지지 않고 단계도 내려가지 않는다. 탭·쓰다듬기는 친구별 하루 상한이 있어
    /// 몰아서 누르기보다 자주 들여다보는 쪽이 유리하다.
    /// </summary>
    public class AffectionSystem : MonoBehaviour
    {
        public static AffectionSystem I { get; private set; }

        public GameBalance balance;

        /// <summary>(누구, 실제로 오른 양, 이유: "tap", "pet", "favorite", "discover", "gift" …).</summary>
        public static event Action<CharacterController2D, int, string> Gained;
        /// <summary>(누구, 이전 단계, 새 단계).</summary>
        public static event Action<CharacterController2D, int, int> StageUp;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void OnEnable()
        {
            CharacterTouch.Reacted += OnReacted;
            CharacterController2D.BehaviorDiscovered += OnDiscovered;
            CharacterController2D.FurnitureFirstUsed += OnFurnitureFirstUsed;
        }

        void OnDisable()
        {
            CharacterTouch.Reacted -= OnReacted;
            CharacterController2D.BehaviorDiscovered -= OnDiscovered;
            CharacterController2D.FurnitureFirstUsed -= OnFurnitureFirstUsed;
        }

        // ---------- 조회 ----------

        public int Stage(CharacterController2D c) => balance ? balance.AffectionStage(c.State.affection) : 1;

        /// <summary>지금 단계 안에서의 진행도 (0..1). 최고 단계면 1.</summary>
        public float StageProgress(CharacterController2D c)
        {
            int stage = Stage(c);
            if (stage >= balance.MaxAffectionStage) return 1f;
            int lo = balance.affectionThresholds[stage - 1], hi = balance.affectionThresholds[stage];
            return Mathf.Clamp01((c.State.affection - lo) / (float)(hi - lo));
        }

        /// <summary>다음 단계까지 남은 호감도. 최고 단계면 0.</summary>
        public int ToNextStage(CharacterController2D c)
        {
            int stage = Stage(c);
            return stage >= balance.MaxAffectionStage ? 0 : balance.affectionThresholds[stage] - c.State.affection;
        }

        // ---------- 얻기 ----------

        /// <summary>호감도를 올린다 (상한 없음). 실제로 오른 양을 돌려준다.</summary>
        public int Add(CharacterController2D c, int amount, string reason)
        {
            if (!balance || amount <= 0) return 0;
            int before = Stage(c);
            c.State.affection += amount;
            Gained?.Invoke(c, amount, reason);
            int after = Stage(c);
            if (after > before) StageUp?.Invoke(c, before, after);
            return amount;
        }

        /// <summary>하루 상한이 있는 얻기 (탭·쓰다듬기).</summary>
        int AddDaily(CharacterController2D c, int amount, int cap, bool pet, string reason)
        {
            var s = c.State;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (s.affectionDay != today) { s.affectionDay = today; s.tapAffectionToday = 0; s.petAffectionToday = 0; }
            int used = pet ? s.petAffectionToday : s.tapAffectionToday;
            int give = Mathf.Min(amount, cap - used);
            if (give <= 0) return 0;
            if (pet) s.petAffectionToday += give; else s.tapAffectionToday += give;
            return Add(c, give, reason);
        }

        void OnReacted(CharacterController2D c, TouchReaction r)
        {
            if (!balance || !r.counted) return;
            if (r.kind == TouchReactionKind.Greet) AddDaily(c, balance.tapAffection, balance.tapAffectionDailyCap, false, "tap");
            else if (r.kind == TouchReactionKind.Pet) AddDaily(c, balance.petAffection, balance.petAffectionDailyCap, true, "pet");
        }

        // 앱이 백그라운드면 Update가 돌지 않아 행동도 진행되지 않으므로, 이 이벤트는 화면을 보고 있을 때만 생긴다
        void OnDiscovered(CharacterController2D c, BehaviorData b)
        {
            if (balance) Add(c, balance.discoverAffection, "discover");
        }

        void OnFurnitureFirstUsed(CharacterController2D c, FurnitureData f)
        {
            if (!balance || !IsFavorite(c.config, f) || c.State.favoriteFurnitureRewarded.Contains(f.id)) return;
            c.State.favoriteFurnitureRewarded.Add(f.id);
            Add(c, balance.favoriteFurnitureAffection, "favorite");
        }

        /// <summary>좋아하는 가구: 친구 설정의 목록. 목록이 비어 있으면 예전 규칙(선호 가중치 행동이 있는 가구).</summary>
        public bool IsFavorite(CharacterConfig cfg, FurnitureData f)
        {
            if (cfg.favoriteFurniture != null && cfg.favoriteFurniture.Length > 0) return cfg.LikesFurniture(f);
            if (!f || f.advertisements == null) return false;
            foreach (var b in f.advertisements)
                if (b && b.characterId == cfg.id && cfg.GetWeight(b.category) >= balance.preferredWeightThreshold) return true;
            return false;
        }
    }
}
