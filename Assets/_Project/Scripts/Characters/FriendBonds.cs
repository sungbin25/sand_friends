using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 친구 사이 친밀도: 쌍마다 0~100, 함께 장면을 마치면 오르고 떨어지지 않는다.
    /// 장면은 앱이 켜져 있을 때만 일어나므로 꺼져 있던 동안에는 오르지 않는다.
    /// 1단계 어색한 사이 · 2단계 친한 사이 · 3단계 단짝. 장면 대사와 해금이 단계를 따른다.
    /// </summary>
    public class FriendBonds : MonoBehaviour
    {
        public static FriendBonds I { get; private set; }

        public const int Max = 100;
        [Tooltip("2단계·3단계가 시작하는 친밀도")]
        public int[] stageFrom = { 30, 70 };
        [Tooltip("한 쌍이 하루에 오를 수 있는 최대치")]
        public int dailyCap = 20;
        public string[] stageNames = { "어색한 사이", "친한 사이", "단짝" };

        class Pair { public int value; public string day; public int today; }

        readonly Dictionary<string, Pair> _pairs = new Dictionary<string, Pair>();

        /// <summary>(친구 a, 친구 b, 새 값).</summary>
        public static event Action<string, string, int> Changed;
        /// <summary>(친구 a, 친구 b, 새 단계).</summary>
        public static event Action<string, string, int> StageUp;
        /// <summary>(친구 a, 친구 b, 오른 양): 장면으로 실제로 올랐을 때만 (Set은 알리지 않음).</summary>
        public static event Action<string, string, int> Gained;

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        /// <summary>순서와 상관없는 쌍 이름 ("Dam|Mongzi").</summary>
        public static string Key(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        public int Get(string a, string b) => _pairs.TryGetValue(Key(a, b), out var p) ? p.value : 0;

        public int StageOf(int value)
        {
            int s = 1;
            foreach (var f in stageFrom) if (value >= f) s++;
            return s;
        }

        public int Stage(string a, string b) => StageOf(Get(a, b));

        public string StageName(int stage) => stageNames != null && stage >= 1 && stage <= stageNames.Length ? stageNames[stage - 1] : stage.ToString();

        static string Today => GameClock.I ? GameClock.I.Now.ToString("yyyy-MM-dd") : DateTime.Now.ToString("yyyy-MM-dd");

        /// <summary>친밀도를 올린다 (하루 상한 안에서). 실제로 오른 양을 돌려준다.</summary>
        public int Add(string a, string b, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b) return 0;
            string key = Key(a, b);
            if (!_pairs.TryGetValue(key, out var p)) _pairs[key] = p = new Pair();
            string today = Today;
            if (p.day != today) { p.day = today; p.today = 0; }
            int gain = Mathf.Min(amount, Mathf.Max(0, dailyCap - p.today), Max - p.value);
            if (gain <= 0) return 0;
            int before = StageOf(p.value);
            p.value += gain;
            p.today += gain;
            Changed?.Invoke(a, b, p.value);
            Gained?.Invoke(a, b, gain);
            int after = StageOf(p.value);
            if (after > before) StageUp?.Invoke(a, b, after);
            return gain;
        }

        /// <summary>테스트·디버그: 값을 바로 정한다 (하루 상한 무시).</summary>
        public void Set(string a, string b, int value)
        {
            string key = Key(a, b);
            if (!_pairs.TryGetValue(key, out var p)) _pairs[key] = p = new Pair();
            p.value = Mathf.Clamp(value, 0, Max);
            Changed?.Invoke(a, b, p.value);
        }

        // ---------- 저장 ----------

        public List<BondSave> Capture()
        {
            var list = new List<BondSave>();
            foreach (var kv in _pairs)
                list.Add(new BondSave { pair = kv.Key, value = kv.Value.value, day = kv.Value.day, today = kv.Value.today });
            return list;
        }

        public void Restore(List<BondSave> saved)
        {
            _pairs.Clear();
            if (saved == null) return;
            foreach (var s in saved)
                if (s != null && !string.IsNullOrEmpty(s.pair))
                    _pairs[s.pair] = new Pair { value = Mathf.Clamp(s.value, 0, Max), day = s.day, today = s.today };
        }
    }
}
