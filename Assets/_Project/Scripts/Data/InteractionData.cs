using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>장면에서 맡는 몫 (Third: 셋이 하는 장면의 셋째 친구).</summary>
    public enum InteractionRole { Initiator, Partner, Third }

    /// <summary>
    /// 걸어서 모이는 방법. ToPartner: 주도(와 셋째)가 상대 곁으로. ToInitiator: 상대·셋째가 주도 곁으로 (담이 셋을 부름).
    /// ToPoint: 모두 한 곳으로 (창문 아래·새 가구 앞·스탠드 앞).
    /// </summary>
    public enum InteractionGather { ToPartner, ToInitiator, ToPoint }

    /// <summary>
    /// 저절로 시작하는 때. PhaseStart: 시간대가 시작하고 windowMinutes 안 (하루 한 번). NewFurniture: 가구를 놓은 직후.
    /// Dust: 먼지가 dustAtLeast개 이상. LampsOn/LampsOff: 방이 어두워져(밝아져) 스탠드를 켤(끌) 때 친구가 직접.
    /// </summary>
    public enum InteractionTrigger { None, PhaseStart, NewFurniture, Dust, LampsOn, LampsOff }

    /// <summary>주도 친구가 상대 곁 어디로 가는지.</summary>
    public enum InteractionApproach { Beside, Behind }

    /// <summary>
    /// Approach: 주도 친구가 상대 곁으로 걸어가서 하는 장면.
    /// Pair: 같은 가구를 함께 쓰는 두 친구가 자리에 그대로 앉아 주고받는 장면 (짝 행동).
    /// </summary>
    public enum InteractionKind { Approach, Pair }

    /// <summary>장면 한 마디 (말풍선 하나).</summary>
    [Serializable]
    public class InteractionBeat
    {
        public InteractionRole who;
        [Tooltip("CharacterConfig 포즈 키 (없으면 stand)")]
        public string pose = "stand";
        public MotionType motion = MotionType.Breathe;
        [Tooltip("말풍선 (비우면 포즈만)")]
        public string line;
        [Tooltip("이 마디 길이 (실제 초). 0이면 글자 수로 정한다")]
        public float seconds;

        public InteractionBeat() { }
        public InteractionBeat(InteractionRole who, string pose, string line, MotionType motion = MotionType.Breathe, float seconds = 0f)
        {
            this.who = who; this.pose = pose; this.line = line; this.motion = motion; this.seconds = seconds;
        }
    }

    /// <summary>친구 사이 친밀도 단계별 대사 묶음.</summary>
    [Serializable]
    public class InteractionVariant
    {
        [Tooltip("이 묶음을 쓰는 가장 낮은 친밀도 단계 (1~3)")]
        [Range(1, 3)] public int minStage = 1;
        public InteractionBeat[] beats = Array.Empty<InteractionBeat>();
    }

    /// <summary>
    /// 친구끼리 하는 장면 하나 (기획서 Docs/Design/FriendInteractions.md 의 S·F·G 장면).
    /// 주도 친구가 상대 곁으로 걸어가 마주 보고, 말풍선을 차례로 주고받은 뒤 결과(욕구·감정·친밀도)를 남긴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Sand Friends/Interaction", fileName = "Interaction")]
    public class InteractionData : ScriptableObject
    {
        [Tooltip("기획서 장면 ID (S01, F01 …)")]
        public string id;
        public string displayName;
        [Tooltip("주도 친구 CharacterConfig.id")]
        public string initiatorId;
        [Tooltip("상대 친구 CharacterConfig.id")]
        public string partnerId;
        [Tooltip("셋째 친구 CharacterConfig.id (비우면 둘이서, 상대도 비우면 혼자)")]
        public string thirdId;
        public InteractionKind kind = InteractionKind.Approach;

        [Header("저절로 시작하는 때")]
        public InteractionTrigger trigger = InteractionTrigger.None;
        [Tooltip("PhaseStart: 시간대가 시작하고 이 시간(게임 분) 안에만")]
        public float windowMinutes = 30f;
        [Tooltip("NewFurniture: 이 분위기 가구일 때만 (None이면 아무 가구)")]
        public MoodTag furnitureMood = MoodTag.None;
        [Tooltip("Dust: 먼지가 이만큼 이상일 때")]
        public int dustAtLeast = 5;

        [Header("가구 · 하던 일")]
        [Tooltip("Pair: 두 친구가 이 가구 중 하나를 함께 쓰는 중 / Approach: 상대가 이 가구를 쓰는 중 (비우면 상관없음)")]
        public string[] furnitureIds = Array.Empty<string>();
        [Tooltip("주도 친구가 이 행동 중 하나를 하는 중이어야 (비우면 상관없음)")]
        public string[] initiatorBehaviors = Array.Empty<string>();
        [Tooltip("Approach: 상대는 하던 일을 계속하며 그 자리에서 대답한다 (앉은 채로)")]
        public bool partnerKeepsActivity;
        [Tooltip("자는 친구도 낀다 (잠꼬대로 대답)")]
        public bool allowSleeping;
        [Tooltip("저절로 시작할 확률: 같이 앉을 때(Approach는 상대가 앉을 때)마다 한 번 굴린다. 0이면 저절로 시작하지 않음")]
        [Range(0f, 1f)] public float autoChance;
        [Tooltip("주도 친구가 할 일을 고를 때 이 장면을 후보로 넣는 가중치 (BehaviorScheduler). 0이면 고르지 않음")]
        public float scheduleWeight;

        [Header("시작 조건")]
        [Tooltip("상대가 이 행동 중 하나를 하는 중이어야 (비우면 상관없음)")]
        public string[] partnerBehaviors = Array.Empty<string>();
        [Tooltip("상대 감정이 requiredEmotion이어야")]
        public bool requirePartnerEmotion;
        public Emotion requiredEmotion;
        [Tooltip("이 시간대에만 (비우면 언제나)")]
        public DayPhase[] phases = Array.Empty<DayPhase>();
        [Tooltip("이 친밀도 단계 이상에서만 (1~3)")]
        [Range(1, 3)] public int minStage = 1;
        [Tooltip("주도 친구의 이 욕구가 needBelow 아래일 때만 (needBelow 0이면 상관없음)")]
        public NeedType initiatorNeed = NeedType.Play;
        public float needBelow;

        [Header("모이기")]
        public InteractionGather gather = InteractionGather.ToPartner;
        [Tooltip("모인 뒤 걸어온 친구들이 장면 내내 취하는 포즈 (창밖 보기 뒷모습). 비우면 서기")]
        public string holdPose;
        public InteractionApproach approach = InteractionApproach.Beside;
        [Tooltip("상대와 떨어져 서는 거리 (월드)")]
        public float distance = 0.9f;

        [Header("대사")]
        [Tooltip("친밀도 단계별 묶음. 지금 단계 이하에서 가장 높은 묶음을 쓴다")]
        public InteractionVariant[] variants = Array.Empty<InteractionVariant>();

        [Header("거절")]
        [Tooltip("상대가 이 감정이면 거절한다")]
        public Emotion[] refuseEmotions = Array.Empty<Emotion>();
        [Tooltip("수락률 (친밀도 단계마다 +acceptPerStage, 1단계 기준)")]
        [Range(0f, 1f)] public float acceptChance = 0.7f;
        [Range(0f, 0.5f)] public float acceptPerStage = 0.1f;
        public InteractionBeat[] refuseBeats = Array.Empty<InteractionBeat>();

        [Header("결과")]
        public NeedType initiatorRestoreNeed = NeedType.Play;
        public float initiatorRestore;
        public NeedType partnerRestoreNeed = NeedType.Social;
        public float partnerRestore;
        [Tooltip("두 친구 모두 사교 욕구 회복")]
        public float socialRestore = 15f;
        public Emotion initiatorEmotion = Emotion.Calm;
        public Emotion partnerEmotion = Emotion.Calm;
        [Tooltip("붙는 감정 길이 (게임 분)")]
        public float emotionMinutes = 3f;
        [Tooltip("상대가 이 감정이었으면 풀어 준다 (달래기 장면)")]
        public bool clearsPartnerEmotion;
        public int bondGain = 3;
        [Tooltip("끝난 뒤 한동안 이 행동 종류를 더 잘 고른다 (잘 자 인사 → 휴식, 다 같이 청소 → 청소)")]
        public BehaviorCategory boostCategory = BehaviorCategory.Ambient;
        public float boostMultiplier = 1f;
        [Tooltip("게임 분")]
        public float boostMinutes;
        [Tooltip("같은 장면을 다시 하기까지 (게임 초)")]
        public float cooldownSeconds = 2400f;

        /// <summary>친밀도 단계에 맞는 대사 묶음 (없으면 null).</summary>
        public InteractionVariant VariantFor(int stage)
        {
            InteractionVariant best = null;
            foreach (var v in variants)
                if (v != null && v.minStage <= stage && (best == null || v.minStage > best.minStage)) best = v;
            return best;
        }

        public float AcceptChance(int stage) => Mathf.Clamp01(acceptChance + acceptPerStage * (stage - 1));
    }
}
