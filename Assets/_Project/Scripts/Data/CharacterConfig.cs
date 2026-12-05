using System;
using UnityEngine;

namespace SandFriends
{
    [Serializable]
    public struct CategoryWeight
    {
        public BehaviorCategory category;
        public float weight;
    }

    [Serializable]
    public struct NeedValue
    {
        public NeedType need;
        public float value;
    }

    [Serializable]
    public struct PoseEntry
    {
        public string key;
        public Sprite sprite;
    }

    /// <summary>캐릭터 1명의 성격·욕구·포즈 데이터.</summary>
    [CreateAssetMenu(menuName = "Sand Friends/Character", fileName = "Character")]
    public class CharacterConfig : ScriptableObject
    {
        public string id;
        public string displayName;
        public Color themeColor = Color.white;

        [Header("성격 가중치 (1.0 보통, 1.5↑ 좋아함, 0.6↓ 잘 안 함)")]
        public CategoryWeight[] weights;

        [Header("욕구 감소 배율")]
        public NeedValue[] needDecayMultipliers;
        [Range(0f, 100f)] public float startingNeed = 70f;

        [Header("움직임")]
        public float walkSpeed = 1.1f;
        [Tooltip("절차적 모션 속도 배율 (몽지 빠름, 우몽 느림)")]
        public float motionTempo = 1f;

        [Header("포즈")]
        public PoseEntry[] poses;

        [Header("가구 없이 하는 행동")]
        public BehaviorData[] freeBehaviors;

        [Header("말풍선 (최대 12자)")]
        public string[] greetings;

        public float GetWeight(BehaviorCategory category)
        {
            if (weights != null)
                foreach (var w in weights)
                    if (w.category == category) return w.weight;
            return 1f;
        }

        public float GetDecayMultiplier(NeedType need)
        {
            if (needDecayMultipliers != null)
                foreach (var n in needDecayMultipliers)
                    if (n.need == need) return n.value;
            return 1f;
        }

        public Sprite GetPose(string key)
        {
            Sprite fallback = null;
            if (poses != null)
                foreach (var p in poses)
                {
                    if (p.key == key && p.sprite) return p.sprite;
                    if (p.key == "stand") fallback = p.sprite;
                }
            return fallback;
        }

        public bool HasPose(string key)
        {
            if (poses != null)
                foreach (var p in poses)
                    if (p.key == key && p.sprite) return true;
            return false;
        }
    }
}
