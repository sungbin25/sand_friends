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
        [Tooltip("가구 세트 (테마)")]
        public FurnitureSetData[] sets;

        /// <summary>세트 가구를 처음으로 모두 놓았을 때.</summary>
        public static event Action<FurnitureSetData> SetCompleted;

        /// <summary>(이전 등급, 새 등급).</summary>
        public static event Action<int, int> GradeChanged;

        public struct Breakdown
        {
            public float furniture;     // 가구 점수 합
            public float setBonus;      // 분위기 세트 보너스 (점수)
            public float furnitureSetBonus; // 가구 세트(테마) 보너스 (점수)
            public float themeBonus;    // 벽지·바닥
            public float cleanliness;   // 0..1
            public float score;         // (가구 + 세트 + 테마 세트 + 꾸밈) × 청결도
            public int grade;
            public float multiplier;
        }

        int _frame = -1;
        Breakdown _cached;
        int _lastGrade;
        readonly HashSet<FurnitureSetData> _complete = new HashSet<FurnitureSetData>();
        bool _setsPrimed;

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
            UpdateSetCompletion();
        }

        /// <summary>세트가 완성되는 순간을 알린다. 첫 프레임(불러온 방)은 이미 완성된 것으로 친다.</summary>
        void UpdateSetCompletion()
        {
            if (sets == null) return;
            foreach (var s in sets)
            {
                if (!s) continue;
                bool full = s.Count > 0 && Progress(s).placed >= s.Count;
                if (!full) { _complete.Remove(s); continue; }
                if (_complete.Add(s) && _setsPrimed) SetCompleted?.Invoke(s);
            }
            _setsPrimed = true;
        }

        /// <summary>불러오기·새 게임 뒤: 지금 완성된 세트는 알리지 않는다.</summary>
        public void PrimeSets()
        {
            _setsPrimed = false;
            _complete.Clear();
            UpdateSetCompletion();
        }

        // ---------- 가구 1개 ----------

        public static float FurnitureScore(FurnitureData d, GameBalance b)
        {
            if (!d || !b) return 0f;
            float s = Mathf.Round(d.price / Mathf.Max(1f, b.furnitureScorePriceDivisor));
            if (d.tier == FurnitureTier.Theme) s = Mathf.Round(s * b.themeFurnitureScoreMultiplier);
            else if (d.tier != FurnitureTier.Common) s = Mathf.Round(s * b.furnitureScoreTierMultiplier);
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
            if (sets != null)
                foreach (var s in sets) if (s) r.furnitureSetBonus += Progress(s).bonus;
            var theme = RoomTheme.I;
            if (theme)
            {
                if (theme.WallIndex > 0) r.themeBonus += balance.themeScoreBonus;
                if (theme.FloorIndex > 0) r.themeBonus += balance.themeScoreBonus;
                if (theme.WindowIndex > 0) r.themeBonus += balance.themeScoreBonus;
            }
            r.cleanliness = balance.Cleanliness(dust);
            r.score = Mathf.Round((r.furniture + r.setBonus + r.furnitureSetBonus + r.themeBonus) * r.cleanliness);
            r.grade = balance.RoomGrade(r.score);
            r.multiplier = balance.RoomGradeMultiplier(r.grade);
            return r;
        }

        // ---------- 가구 세트 (테마) ----------

        public struct SetProgress
        {
            public int placed;        // 방에 놓인 서로 다른 세트 가구 수
            public int total;
            public bool wallMatch, floorMatch;
            public float bonus;       // 이 세트가 주는 방 점수
            public bool Active => bonus > 0f;
        }

        public SetProgress Progress(FurnitureSetData s) => Progress(s, balance);

        public static SetProgress Progress(FurnitureSetData s, GameBalance b)
        {
            var p = new SetProgress { total = s ? s.Count : 0 };
            if (!s || p.total == 0) return p;
            var seen = new HashSet<FurnitureData>();
            foreach (var f in PlacedFurniture())
                if (f.data.set == s && seen.Add(f.data)) p.placed++;
            var theme = RoomTheme.I;
            if (theme)
            {
                p.wallMatch = theme.walls != null && theme.WallIndex < theme.walls.Length && theme.walls[theme.WallIndex].id == s.wallId;
                p.floorMatch = theme.floors != null && theme.FloorIndex < theme.floors.Length && theme.floors[theme.FloorIndex].id == s.floorId;
            }
            if (!b || b.furnitureSetCounts == null) return p;
            for (int i = b.furnitureSetCounts.Length - 1; i >= 0; i--)
            {
                // 마지막 단계는 '세트 전부' (세트가 5개보다 적어도 다 모으면 최고 보너스)
                int count = i == b.furnitureSetCounts.Length - 1 ? Mathf.Min(b.furnitureSetCounts[i], p.total) : b.furnitureSetCounts[i];
                if (p.placed >= count && i < b.furnitureSetBonus.Length) { p.bonus = b.furnitureSetBonus[i]; break; }
            }
            if (p.bonus > 0f)
            {
                if (p.wallMatch) p.bonus += b.furnitureSetMatchBonus;
                if (p.floorMatch) p.bonus += b.furnitureSetMatchBonus;
            }
            return p;
        }

        /// <summary>보너스가 가장 큰 세트 (꾸미기 표시용). 없으면 가장 많이 놓은 세트.</summary>
        public (FurnitureSetData set, SetProgress progress) TopSet()
        {
            FurnitureSetData best = null; var bp = new SetProgress();
            if (sets == null) return (null, bp);
            foreach (var s in sets)
            {
                if (!s) continue;
                var p = Progress(s);
                if (p.placed == 0) continue;
                if (!best || p.bonus > bp.bonus || (p.bonus == bp.bonus && p.placed > bp.placed)) { best = s; bp = p; }
            }
            return (best, bp);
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
