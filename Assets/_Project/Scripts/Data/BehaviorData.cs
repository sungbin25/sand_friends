using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 행동 1개 (기획서 부록의 행동 ID 단위, 예: U003 독서).
    /// 가구 행동은 FurnitureData.advertisements에, 가구 없는 행동은 CharacterConfig.freeBehaviors에 등록한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Sand Friends/Behavior", fileName = "Behavior")]
    public class BehaviorData : ScriptableObject
    {
        [Tooltip("기획서 행동 ID (U003, M004, D006 …)")]
        public string id;
        public string displayName;
        [Tooltip("이 행동을 하는 캐릭터의 CharacterConfig.id")]
        public string characterId;
        public BehaviorCategory category;

        [Header("욕구")]
        public NeedType need;
        [Tooltip("행동 완료 시 회복량")]
        public float needRestore = 30f;

        [Header("시간 (게임 초)")]
        public Vector2 durationRange = new Vector2(10f, 20f);
        public float cooldownSeconds = 180f;

        [Header("연출")]
        [Tooltip("CharacterConfig 포즈 키")]
        public string poseKey = "stand";
        public MotionType motion = MotionType.Breathe;
        [Tooltip("행동 완료 후 붙는 감정 (Calm이면 없음)")]
        public Emotion completeEmotion = Emotion.Calm;
        [Range(0f, 1f)] public float completeEmotionChance = 0.3f;
    }
}
