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
    /// <summary>호감도 단계별 터치 반응 (1단계부터). 비어 있으면 기본값(greetPose·greetings·petPose)을 쓴다.</summary>
    /// <summary>이 친구가 특히 반기는 선물 (목록에 없으면 보통).</summary>
    [System.Serializable]
    public class GiftTaste
    {
        public GiftData gift;
        public GiftLevel level = GiftLevel.Liked;
    }

    /// <summary>선물을 받은 마음에 따른 반응 (받아 든 뒤 이어지는 포즈·모션·대사).</summary>
    [System.Serializable]
    public class GiftReaction
    {
        public string pose;
        public MotionType motion = MotionType.Bounce;
        public string[] lines;
    }

    [System.Serializable]
    public class StageReaction
    {
        public string greetPose;
        public string[] greetLines;
        public string petPose;
        public string[] petLines;
    }

    public class CharacterConfig : ScriptableObject
    {
        public string id;
        public string displayName;
        public Color themeColor = Color.white;

        [Header("성격 가중치 (1.0 보통, 1.5↑ 좋아함, 0.6↓ 잘 안 함)")]
        public CategoryWeight[] weights;

        [Header("선호 (친구 화면에서 처음엔 ???로 숨김)")]
        [Tooltip("선호 시간대. 이 시간대에 행동을 한 번 마치면 공개된다")]
        public TimeOfDay preferredPeriod = TimeOfDay.Day;
        [Tooltip("성격 한 줄 소개")]
        [TextArea] public string personality;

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

        [Header("터치 반응")]
        [Tooltip("탭 인사 포즈 (U017 / M018 / D012)")]
        public string greetPose = "greet";
        [Tooltip("쓰다듬을 때 포즈")]
        public string petPose = "happy";
        [Tooltip("자는 중에 탭했을 때 말풍선 (깨우지 않음)")]
        public string sleepLine = "쿨…";
        [Tooltip("연속 탭 반응: 판정 시간 안에 이 횟수를 넘게 탭하면. 0이면 늘 같은 인사")]
        public int spamTaps;
        public string spamPose = "sulk";
        public string spamLine;
        [Tooltip("연속 탭 뒤 잠시 남는 감정 (Calm이면 없음)")]
        public Emotion spamEmotion = Emotion.Calm;
        public float spamEmotionMinutes = 1.5f;

        [Header("호감도 단계별 반응")]
        [Tooltip("index 0 = 1단계")]
        public StageReaction[] stageReactions;
        [Tooltip("이 단계부터 연속 탭에 삐치지 않고 장난으로 받아 준다 (0이면 늘 기본 연속 탭 반응)")]
        public int friendlySpamFromStage = 4;
        public string friendlySpamPose = "happy";
        public string friendlySpamLine;
        [Tooltip("이 단계부터 자는 중에 탭하면 잠꼬대를 한다 (0이면 없음)")]
        public int sleepTalkFromStage = 5;
        public string[] sleepTalkLines;
        [Tooltip("쓰다듬기 하루 한도를 넘었을 때 말풍선")]
        public string petLimitLine;
        [Tooltip("호감도 단계가 오를 때 포즈와 말")]
        public string stageUpPose = "gift";
        public string[] stageUpLines;

        [Header("잡기 (꾹 누른 채 끌기)")]
        public string heldPose = "held";
        public string[] grabLines;
        [Tooltip("호감도가 이 단계 이상이면 grabLinesClose를 쓴다 (0 = 안 씀)")]
        public int grabCloseFromStage = 4;
        public string[] grabLinesClose;
        [Tooltip("오래 매달려 있을 때 가끔")]
        public string[] dangleLines;
        public string[] dropLines;
        [Tooltip("내려놓은 뒤 잠깐 보이는 포즈")]
        public string landPose = "stand";
        public MotionType landMotion = MotionType.Bounce;
        public Emotion grabEmotion = Emotion.Calm;
        public float grabEmotionMinutes = 1f;

        [Header("선물")]
        public GiftTaste[] giftTastes;
        [Tooltip("선물을 받아 드는 포즈 (상자를 안은 모습)")]
        public string giftReceivePose = "gift";
        [Tooltip("보통 / 좋아함 / 아주 좋아함 순서")]
        public GiftReaction[] giftReactions;
        [Tooltip("오늘 이미 선물을 받았을 때")]
        public string giftLimitLine;

        [Header("방 취향 (방 만족도 → 행복도)")]
        [Tooltip("좋아하는 분위기: 이 분위기 가구가 방에 있으면 만족도가 오른다")]
        public MoodTag[] favoriteMoods;
        [Tooltip("좋아하는 가구: 방에 있으면 만족도가 오르고, 이 가구로 하는 행동을 더 자주 한다")]
        public FurnitureData[] favoriteFurniture;
        [Tooltip("먼지 민감도 (1 보통, 1.5 깔끔쟁이, 0.5 신경 안 씀)")]
        public float dustSensitivity = 1f;
        [Tooltip("청소 행동을 마치면 먼지를 하나 치운다")]
        public bool cleansDust;

        [Header("먼지 반응")]
        [Tooltip("2단계(솔솔) / 3단계(뭉치)일 때 가끔 하는 말")]
        public string[] dustLines2;
        public string[] dustLines3;
        [Tooltip("먼지를 다 치웠을 때")]
        public string[] dustClearedLines;
        [Tooltip("먼지에 반응할 때 포즈·모션 (재채기 등)")]
        public string dustReactPose = "surprise";
        public MotionType dustReactMotion = MotionType.Shake;
        [Tooltip("먼지 대사 중 이 비율로 재채기처럼 하던 일을 잠깐 멈춘다")]
        [Range(0f, 1f)] public float dustInterruptChance;
        [Tooltip("다 치웠을 때 포즈")]
        public string dustClearedPose = "happy";

        public bool LikesFurniture(FurnitureData f)
        {
            if (!f || favoriteFurniture == null) return false;
            foreach (var x in favoriteFurniture) if (x == f) return true;
            return false;
        }

        public bool LikesMood(MoodTag m)
        {
            if (m == MoodTag.None || favoriteMoods == null) return false;
            foreach (var x in favoriteMoods) if (x == m) return true;
            return false;
        }

        public GiftLevel GetGiftLevel(GiftData g)
        {
            if (giftTastes != null)
                foreach (var t in giftTastes) if (t != null && t.gift == g) return t.level;
            return GiftLevel.Normal;
        }

        public GiftReaction GetGiftReaction(GiftLevel level) =>
            giftReactions != null && giftReactions.Length > 0
                ? giftReactions[Mathf.Clamp((int)level, 0, giftReactions.Length - 1)] : null;

        public StageReaction GetStageReaction(int stage) =>
            stageReactions != null && stageReactions.Length > 0
                ? stageReactions[Mathf.Clamp(stage - 1, 0, stageReactions.Length - 1)] : null;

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

        /// <summary>같은 키의 포즈가 여럿이면 그중 하나를 고른다 (행동마다 조금씩 다른 모습).</summary>
        public Sprite GetPoseVariant(string key)
        {
            if (poses == null) return GetPose(key);
            int n = 0;
            foreach (var p in poses) if (p.key == key && p.sprite) n++;
            if (n <= 1) return GetPose(key);
            int pick = UnityEngine.Random.Range(0, n);
            foreach (var p in poses)
                if (p.key == key && p.sprite && pick-- == 0) return p.sprite;
            return GetPose(key);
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
