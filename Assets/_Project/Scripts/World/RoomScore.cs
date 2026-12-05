using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 방 점수: 놓인 가구 점수 합 + 꾸밈 보너스(벽지·바닥, 분위기 세트) × 청결도(먼지).
    /// 방 점수 → 방 등급 → 생산 배율. 친구마다 취향에 따라 '방 만족도'가 행복도에 더해진다.
    /// 먼지는 행복·생산을 직접 깎지 않고, 청결도와 만족도(민감도)를 통해서만 작용한다.
    /// 값은 필요할 때 계산하고 한 프레임 동안 재사용한다 (가구 최대 8개라 가볍다).
    /// </summary>
    public class RoomScore : MonoBehaviour
    {
        public static RoomScore I { get; private set; }

        public GameBalance balance;

        /// <summary>(이전 등급, 새 등급).</summary>
        public static event Action<int, int> GradeChanged;

        public struct Breakdown
        {
            public float furniture;     // 가구 점수 합
            public float setBonus;      // 분위기 세트 보너스 (점수)
            public float themeBonus;    // 벽지·바닥
            public float cleanliness;   // 0..1
            public float score;         // (가구 + 세트 + 꾸밈) × 청결도
            public int grade;
            public float multiplier;
        }

        int _frame = -1;
        Breakdown _cached;
        int _lastGrade;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start() => _lastGrade = Current.grade;

        void Update()
        {
            int g = Current.grade;
            if (g != _lastGrade)
            {
                int was = _lastGrade;
                _lastGrade = g;
                GradeChanged?.Invoke(was, g);
            }
        }

        // ---------- 가구 1개 ----------

        public static float FurnitureScore(FurnitureData d, GameBalance b)
        {
            if (!d || !b) return 0f;
            float s = Mathf.Round(d.price / Mathf.Max(1f, b.furnitureScorePriceDivisor));
            if (d.tier != FurnitureTier.Common) s = Mathf.Round(s * b.furnitureScoreTierMultiplier);
            return s;
        }

        public float FurnitureScore(FurnitureData d) => FurnitureScore(d, balance);

        // ---------- 방 전체 ----------

        public Breakdown Current
        {
            get
            {
                if (_frame != Time.frameCount) { _cached = Compute(DustCount); _frame = Time.frameCount; }
                return _cached;
            }
        }

        static int DustCount => DustManager.I ? DustManager.I.Count : 0;

        public int Grade => Current.grade;
        public float Score => Current.score;
        public float ProductionMultiplier => balance ? Current.multiplier : 1f;

        /// <summary>다음 등급까지 남은 점수 (최고 등급이면 0).</summary>
        public float ToNextGrade
        {
            get
            {
                var c = Current;
                if (!balance || c.grade - 1 >= balance.roomGradeThresholds.Length) return 0f;
                return Mathf.Max(0f, balance.roomGradeThresholds[c.grade - 1] - c.score);
            }
        }

        /// <summary>지금 배치에 먼지 수만 바꿔서 계산 (오프라인 보상용).</summary>
        public Breakdown Compute(int dust)
        {
            var r = new Breakdown { cleanliness = 1f, grade = 1, multiplier = 1f };
            if (!balance) return r;
            var moods = new Dictionary<MoodTag, int>();
            foreach (var f in PlacedFurniture())
            {
                r.furniture += FurnitureScore(f.data);
                if (f.data.mood != MoodTag.None) { moods.TryGetValue(f.data.mood, out int n); moods[f.data.mood] = n + 1; }
            }
            float setRate = 0f;
            foreach (var kv in moods)
                for (int i = balance.moodSetCounts.Length - 1; i >= 0; i--)
                    if (kv.Value >= balance.moodSetCounts[i]) { setRate = Mathf.Max(setRate, balance.moodSetBonus[i]); break; }
            r.setBonus = Mathf.Round(r.furniture * setRate);
            var theme = RoomTheme.I;
            if (theme)
            {
                if (theme.WallIndex > 0) r.themeBonus += balance.themeScoreBonus;
                if (theme.FloorIndex > 0) r.themeBonus += balance.themeScoreBonus;
            }
            r.cleanliness = balance.Cleanliness(dust);
            r.score = Mathf.Round((r.furniture + r.setBonus + r.themeBonus) * r.cleanliness);
            r.grade = balance.RoomGrade(r.score);
            r.multiplier = balance.RoomGradeMultiplier(r.grade);
            return r;
        }

        /// <summary>가장 많은 분위기와 그 개수 (세트 표시용).</summary>
        public (MoodTag mood, int count) TopMood()
        {
            var moods = new Dictionary<MoodTag, int>();
            foreach (var f in PlacedFurniture())
                if (f.data.mood != MoodTag.None) { moods.TryGetValue(f.data.mood, out int n); moods[f.data.mood] = n + 1; }
            var best = (MoodTag.None, 0);
            foreach (var kv in moods) if (kv.Value > best.Item2) best = (kv.Key, kv.Value);
            return best;
        }

        static IEnumerable<Furniture> PlacedFurniture()
        {
            if (!FurnitureManager.I) yield break;
            foreach (var f in FurnitureManager.I.Placed)
                if (f && f.data && f.gameObject.activeInHierarchy) yield return f;
        }

        // ---------- 친구별 만족도 ----------

        public struct Satisfaction
        {
            public float mood, favorite, grade, dust;
            public float Total => mood + favorite + grade + dust;
        }

        public Satisfaction SatisfactionOf(CharacterConfig cfg) => SatisfactionOf(cfg, DustCount, Current.grade);

        public Satisfaction SatisfactionOf(CharacterConfig cfg, int dust, int grade)
        {
            var s = new Satisfaction();
            if (!balance || !cfg) return s;
            int moodN = 0;
            var favs = new HashSet<FurnitureData>();
            foreach (var f in PlacedFurniture())
            {
                if (cfg.LikesMood(f.data.mood)) moodN++;
                if (cfg.LikesFurniture(f.data)) favs.Add(f.data);
            }
            s.mood = Mathf.Min(balance.satisfactionMoodMax, moodN * balance.satisfactionPerMood);
            s.favorite = Mathf.Min(balance.satisfactionFavoriteMax, favs.Count * balance.satisfactionPerFavorite);
            s.grade = (grade - 1) * balance.satisfactionPerGrade;
            s.dust = -dust * balance.satisfactionPerDust * cfg.dustSensitivity;
            return s;
        }

        /// <summary>이 가구를 좋아하는 친구들 (상점·꾸미기 표시용).</summary>
        public static List<CharacterController2D> FansOf(FurnitureData d)
        {
            var list = new List<CharacterController2D>();
            foreach (var c in CharacterController2D.All)
                if (c.config && (c.config.LikesFurniture(d) || c.config.LikesMood(d ? d.mood : MoodTag.None))) list.Add(c);
            return list;
        }

        public static string MoodName(MoodTag m) => m switch
        {
            MoodTag.Cozy => "아늑",
            MoodTag.Lively => "활기",
            MoodTag.Music => "음악",
            MoodTag.Garden => "정원",
            _ => "",
        };
    }
}
