using UnityEngine;

namespace SandFriends
{
    /// <summary>보완서 v0.2 수치 모음. 코드 수정 없이 여기서 조정한다.</summary>
    [CreateAssetMenu(menuName = "Sand Friends/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        [Header("욕구 감소 (분당, 게임 시간)")]
        public float fullnessDecay = 0.8f;
        public float restDecay = 0.6f;
        public float playDecay = 0.7f;
        public float socialDecay = 0.5f;

        [Header("오프라인")]
        [Range(0f, 1f)] public float offlineDecayFactor = 0.5f;
        public float offlineNeedFloor = 30f;
        [Range(0f, 1f)] public float offlineProductionFactor = 0.5f;
        public float offlineCapHours = 8f;

        [Header("행동 선택 공식")]
        public Vector2 nextDecisionDelay = new Vector2(2f, 6f);
        public float repeatPenaltyLast = 0.4f;
        public float repeatPenaltyRecent = 0.7f;
        public float undiscoveredBonus = 0.8f;
        [Tooltip("상위 N개 후보 안에서만 가중 랜덤")]
        public int topCandidates = 3;
        public float walkScore = 0.6f;
        public float idleScore = 0.5f;
        [Tooltip("구매 직후 보장: 이 시간(초) 안에 가장 좋아하는 친구가 사용")]
        public float placementGuaranteeSeconds = 30f;
        [Tooltip("거리 가중: 가구 행동 점수 × 1 / (1 + 값 × 거리). 0이면 거리 무시 (제안값)")]
        public float distanceWeight = 0.1f;
        [Tooltip("길이 막힌 행동을 다시 고르지 않는 시간 (게임 초)")]
        public float unreachableRetrySeconds = 30f;

        [Header("선호 시간대 (제안)")]
        [Tooltip("캐릭터의 선호 시간대에 좋아하는 카테고리(가중치 1.5↑) 점수 배율")]
        public float preferredPeriodMultiplier = 1.2f;

        [Header("시간대 배율")]
        public float nightRestMultiplier = 1.5f;
        public float nightActiveMultiplier = 0.3f;
        [Tooltip("밤 산책 속도 배율")]
        public float nightWalkSpeed = 0.8f;

        [Header("감정")]
        public Vector2 emotionDurationMinutes = new Vector2(3f, 10f);
        public float angrySocialMultiplier = 0.5f;
        public float joyPlayMultiplier = 1.3f;

        [Header("행복도")]
        public float happinessNeedWeight = 0.7f;
        public float preferredCompletionBonus = 3f;
        public float preferredCompletionCap = 30f;
        public float preferredWeightThreshold = 1.5f;
        public int gloomyBelow = 30;
        public int excitedFrom = 70;

        [Header("개발 테스트 모드")]
        public bool testMode = false;
        public float testTimeScale = 10f;

        public float GetDecay(NeedType need) => need switch
        {
            NeedType.Fullness => fullnessDecay,
            NeedType.Rest => restDecay,
            NeedType.Play => playDecay,
            _ => socialDecay,
        };
    }
}
