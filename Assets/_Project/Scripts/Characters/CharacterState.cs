using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>캐릭터 런타임 상태: 욕구 4종, 감정, 행동 기록. (저장 대상)</summary>
    [System.Serializable]
    public class CharacterState
    {
        public float[] needs = { 70f, 70f, 70f, 70f };
        public Emotion emotion = Emotion.Calm;
        public double emotionUntil;
        public List<string> history = new List<string>();          // 최근 행동 ID (0 = 직전)
        // 아래 두 필드는 Phase 5 저장 스키마(JSON)에서 따로 직렬화한다
        [System.NonSerialized] public Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        [System.NonSerialized] public HashSet<string> discovered = new HashSet<string>();  // 한 번이라도 한 행동 ID
        public List<double> preferredCompletions = new List<double>(); // 선호 행동 완료 시각 (게임 초)
        public bool preferredPeriodRevealed;                         // 친구 화면 '선호 시간대' 공개 여부
        [System.NonSerialized] public Dictionary<string, int> furnitureUses = new Dictionary<string, int>(); // 가구 ID → 사용 횟수

        public void RecordFurnitureUse(string furnitureId)
        {
            furnitureUses.TryGetValue(furnitureId, out var n);
            furnitureUses[furnitureId] = n + 1;
        }

        public bool HasUsed(string furnitureId) => furnitureUses.ContainsKey(furnitureId);

        public float GetNeed(NeedType n) => needs[(int)n];

        public void AddNeed(NeedType n, float amount) =>
            needs[(int)n] = Mathf.Clamp(needs[(int)n] + amount, 0f, 100f);

        public void Decay(float gameMinutes, GameBalance b, CharacterConfig c)
        {
            for (int i = 0; i < 4; i++)
            {
                var n = (NeedType)i;
                needs[i] = Mathf.Max(0f, needs[i] - b.GetDecay(n) * c.GetDecayMultiplier(n) * gameMinutes);
            }
        }

        /// <summary>행복도 = 욕구 평균 × 0.7 + 최근 1시간 선호 행동 완료 수 × 3 (최대 30).</summary>
        public float Happiness(GameBalance b, double now)
        {
            preferredCompletions.RemoveAll(t => now - t > 3600.0);
            float avg = (needs[0] + needs[1] + needs[2] + needs[3]) / 4f;
            float bonus = Mathf.Min(b.preferredCompletionCap, preferredCompletions.Count * b.preferredCompletionBonus);
            return Mathf.Clamp(avg * b.happinessNeedWeight + bonus, 0f, 100f);
        }

        public static HappinessBand Band(float happiness, GameBalance b) =>
            happiness < b.gloomyBelow ? HappinessBand.Gloomy
            : happiness >= b.excitedFrom ? HappinessBand.Excited
            : HappinessBand.Normal;

        public void SetEmotion(Emotion e, double now, float minutes)
        {
            emotion = e;
            emotionUntil = now + minutes * 60.0;
        }

        public void TickEmotion(double now)
        {
            if (emotion != Emotion.Calm && now >= emotionUntil) emotion = Emotion.Calm;
        }

        public void RecordBehavior(string id, double now, float cooldown)
        {
            history.Insert(0, id);
            if (history.Count > 3) history.RemoveAt(3);
            cooldowns[id] = now + cooldown;
            discovered.Add(id);
        }

        public bool OnCooldown(string id, double now) =>
            cooldowns.TryGetValue(id, out var until) && now < until;

        /// <summary>P 반복: 직전 0.4, 2~3번째 전 0.7, 그 외 1.0.</summary>
        public float RepeatPenalty(string id, GameBalance b)
        {
            if (history.Count > 0 && history[0] == id) return b.repeatPenaltyLast;
            for (int i = 1; i < history.Count; i++) if (history[i] == id) return b.repeatPenaltyRecent;
            return 1f;
        }
    }
}
