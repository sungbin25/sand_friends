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

        [Header("재화 (보완서 경제 밸런스)")]
        public int startingSand = 200;
        [Tooltip("분당 생산 = Σ 친구별 이 값 × 행복도 배율 (실제 분)")]
        public float sandPerCharacterPerMinute = 4f;
        [Tooltip("행복도 배율: 시무룩 / 보통 / 신남. 보통 1.1 = 세 친구 분당 약 13.2 (보완서). 시무룩·신남은 제안값")]
        public Vector3 productionMultiplier = new Vector3(1f, 1.1f, 1.25f);
        [Tooltip("행동 최초 발견 보상")]
        public int discoveryReward = 50;
        [Tooltip("행동을 마치지 않아도 이 시간(실제 초)마다 모인 모래알을 튀어나오게 한다")]
        public float idlePopSeconds = 40f;

        [Header("터치 (보완서 '터치와 관찰 상호작용')")]
        [Tooltip("탭 인사: 사교 욕구 +값")]
        public float tapSocial = 5f;
        [Tooltip("탭 인사 쿨다운 (친구별, 실제 초)")]
        public float tapCooldownSeconds = 30f;
        [Tooltip("쓰다듬기: 행복도 +값 (1시간 유지)")]
        public float petHappiness = 3f;
        [Tooltip("쓰다듬기 효과 하루 횟수 (친구별)")]
        public int petDailyLimit = 10;
        [Tooltip("이만큼(초) 누르고 있으면 쓰다듬기")]
        public float longPressSeconds = 0.45f;
        [Tooltip("연속 탭 판정 시간 (초)")]
        public float spamWindowSeconds = 10f;

        [Header("굴러다니는 먼지 (제안값)")]
        [Tooltip("방에 쌓일 수 있는 최대 먼지 수")]
        public int dustMax = 10;
        [Tooltip("게임 중: 이 시간(게임 분)마다 먼지 1개")]
        public float dustOnlineMinutes = 30f;
        [Tooltip("게임 중: 활동적인 행동(공놀이·식사 등)을 마칠 때 먼지가 생길 확률")]
        public float dustActiveChance = 0.1f;
        [Tooltip("꺼진 동안: 이 시간(시간)이 지난 뒤부터 쌓이기 시작")]
        public float dustOfflineStartHours = 1f;
        [Tooltip("꺼진 동안: 이만큼(시간)마다 먼지 1개")]
        public float dustOfflineHoursPerBunny = 1.5f;
        [Tooltip("먼지 1개당 청결도 -비율 (청결도는 방 점수에 곱해진다)")]
        public float cleanlinessPerDust = 0.06f;
        [Tooltip("먼지 단계 경계: 이 수 이상이면 2단계(솔솔), 3단계(뭉치)")]
        public int dustStage2From = 4;
        public int dustStage3From = 7;
        [Tooltip("먼지 하나를 치우면 받는 모래알")]
        public int dustClearReward = 5;
        [Tooltip("연속 치우기: 이 시간(실제 초) 안에 이어서 치우면 콤보")]
        public float dustComboSeconds = 2f;
        [Tooltip("콤보가 이 수부터 1개당 추가 모래알")]
        public int dustComboFrom = 3;
        public int dustComboBonus = 1;
        [Tooltip("이만큼 이상 쌓여 있던 먼지를 다 치우면 '반짝반짝' 버프")]
        public int sparkleMinDust = 4;
        [Tooltip("반짝반짝 버프: 지속(게임 분), 생산 +비율")]
        public float sparkleMinutes = 30f;
        public float sparkleProductionBonus = 0.1f;
        [Tooltip("먼지 대사: 친구마다 이 간격(게임 분)에 한 번까지")]
        public float dustRemarkMinutes = 10f;
        [Tooltip("청소로 먼지를 치우는 친구: 먼지가 이만큼 이상일 때 청소 행동을 우선하고, 하루 이 횟수까지 치운다")]
        public int cleanerDustFrom = 4;
        public int cleanerDailyClears = 2;
        public float cleanerScoreMultiplier = 3f;
        [Tooltip("3단계(뭉치)일 때 먼지 근처(칸) 가구는 행동 점수가 이 배수")]
        public int dustyFurnitureRadius = 1;
        public float dustyFurnitureMultiplier = 0.5f;

        [Header("방 점수 (가구 점수 → 생산 배율)")]
        [Tooltip("가구 기본 점수 = 가격 ÷ 이 값")]
        public float furnitureScorePriceDivisor = 20f;
        [Tooltip("프리미엄·특별 가구 점수 배수")]
        public float furnitureScoreTierMultiplier = 1.5f;
        [Tooltip("세트(테마) 가구 점수 배수. 세트 가구의 몫은 세트 보너스로 받는다")]
        public float themeFurnitureScoreMultiplier = 1f;
        [Tooltip("기본이 아닌 벽지·바닥 하나당 꾸밈 보너스")]
        public int themeScoreBonus = 5;
        [Tooltip("같은 분위기 가구 수 → 가구 점수 합 보너스 (예: 3개 이상 +10%, 5개 이상 +20%)")]
        public int[] moodSetCounts = { 3, 5 };
        public float[] moodSetBonus = { 0.1f, 0.2f };
        [Tooltip("가구 세트(테마): 같은 세트 가구를 놓은 수 → 방 점수 보너스 (예: 3개 +20점, 5개 다 +50점)")]
        public int[] furnitureSetCounts = { 3, 5 };
        public int[] furnitureSetBonus = { 20, 50 };
        [Tooltip("세트 가구가 3개 이상일 때 세트 벽지·바닥이면 하나당 더하는 점수")]
        public int furnitureSetMatchBonus = 15;
        // 기준 (가구 최대 8개): 처음 가구 5개 ≈ 60 → 2등급, 싼 가구로 가득 ≈ 100 → 3등급,
        // 비싼 일반 가구로 가득 ≈ 240 또는 세트 완성 + 벽지·바닥 ≈ 170~220 → 4등급,
        // 세트 완성 + 벽지·바닥 + 좋은 가구 3개 ≈ 260~300 → 5등급 (꿈의 방은 세트가 있어야 닿는다)
        [Tooltip("방 등급 기준 점수 (2등급부터)")]
        public int[] roomGradeThresholds = { 40, 100, 170, 260 };
        [Tooltip("방 등급별 생산 배율 (1등급부터)")]
        public float[] roomGradeMultipliers = { 1f, 1.15f, 1.3f, 1.5f, 1.7f };
        public string[] roomGradeNames = { "텅 빈 방", "아담한 방", "포근한 방", "멋진 방", "꿈의 방" };

        [Header("친구별 방 만족도 (행복도에 더함)")]
        public float satisfactionPerMood = 2f;
        public float satisfactionMoodMax = 10f;
        public float satisfactionPerFavorite = 4f;
        public float satisfactionFavoriteMax = 8f;
        [Tooltip("방 등급 1당 만족도 (1등급 = 0)")]
        public float satisfactionPerGrade = 2f;
        [Tooltip("먼지 1개당 만족도 -값 × 친구 민감도")]
        public float satisfactionPerDust = 2f;
        [Tooltip("좋아하는 가구로 하는 행동 점수 배수")]
        public float favoriteFurnitureScoreMultiplier = 1.3f;

        [Header("오프라인 보상")]
        [Tooltip("꺼진 동안 생산 = 기본 생산(행복도 보통) × 방 등급 배율 × 이 값 × 시간 효율")]
        public float offlineBaseFactor = 0.5f;
        [Tooltip("시간 효율 구간 끝(시간)과 효율. 마지막 구간 뒤는 0 (상한)")]
        public float[] offlineSegmentHours = { 2f, 6f, 12f, 24f };
        public float[] offlineSegmentEfficiency = { 1f, 0.6f, 0.3f, 0.1f };
        [Tooltip("이보다 짧게 비우면 오프라인 보상 화면을 띄우지 않는다 (분)")]
        public float offlineMinMinutes = 5f;

        [Header("호감도 (플레이어 ↔ 친구, 제안값)")]
        [Tooltip("단계별 누적 호감도 기준 (1단계부터). 호감도·단계는 떨어지지 않는다")]
        public int[] affectionThresholds = { 0, 30, 90, 180, 300 };
        public string[] affectionStageNames = { "낯가림", "아는 얼굴", "친한 사이", "단짝", "소중한 친구" };
        [Tooltip("탭 인사 (쿨다운이 지난 탭)")]
        public int tapAffection = 1;
        public int tapAffectionDailyCap = 10;
        [Tooltip("쓰다듬기 (하루 횟수 안)")]
        public int petAffection = 2;
        public int petAffectionDailyCap = 20;
        [Tooltip("좋아하는 가구(친구 설정의 좋아하는 가구 목록)를 처음 써 봄. 가구별 1회")]
        public int favoriteFurnitureAffection = 5;
        [Tooltip("새 행동을 처음 함. 행동별 1회")]
        public int discoverAffection = 3;

        [Header("선물 (제안값)")]
        [Tooltip("하루에 호감도가 오르는 선물 수 (친구별). 넘어도 줄 수는 있지만 고마워만 한다")]
        public int giftsPerDay = 1;
        [Tooltip("보통 / 좋아함 / 아주 좋아함 호감도")]
        public int[] giftAffection = { 2, 5, 8 };
        [Tooltip("보통 / 좋아함 / 아주 좋아함 사교 욕구 +값")]
        public float[] giftSocial = { 5f, 10f, 15f };
        [Tooltip("보통 / 좋아함 / 아주 좋아함 하트 수")]
        public int[] giftHearts = { 1, 3, 5 };
        [Tooltip("좋아함 이상이면 이 시간(분) 동안 기쁨 감정")]
        public float giftJoyMinutes = 5f;

        /// <summary>누적 호감도 → 단계 (1부터).</summary>
        public int AffectionStage(int points)
        {
            int stage = 1;
            for (int i = 1; i < affectionThresholds.Length; i++) if (points >= affectionThresholds[i]) stage = i + 1;
            return stage;
        }

        public int MaxAffectionStage => affectionThresholds.Length;

        public string AffectionStageName(int stage) =>
            stage >= 1 && stage <= affectionStageNames.Length ? affectionStageNames[stage - 1] : $"{stage}단계";

        public int DustStage(int count) => count <= 0 ? 0 : count >= dustStage3From ? 3 : count >= dustStage2From ? 2 : 1;

        /// <summary>꺼져 있던 동안 새로 쌓이는 먼지 수 (상한 전).</summary>
        public int OfflineDustFor(float awayHours) =>
            awayHours <= dustOfflineStartHours ? 0 : Mathf.FloorToInt((awayHours - dustOfflineStartHours) / dustOfflineHoursPerBunny);

        public float Cleanliness(int dust) => Mathf.Clamp01(1f - dust * cleanlinessPerDust);

        /// <summary>방 점수 → 등급 (1부터).</summary>
        public int RoomGrade(float score)
        {
            int g = 1;
            for (int i = 0; i < roomGradeThresholds.Length; i++) if (score >= roomGradeThresholds[i]) g = i + 2;
            return Mathf.Min(g, roomGradeMultipliers.Length);
        }

        public float RoomGradeMultiplier(int grade) => roomGradeMultipliers[Mathf.Clamp(grade - 1, 0, roomGradeMultipliers.Length - 1)];
        public string RoomGradeName(int grade) => roomGradeNames[Mathf.Clamp(grade - 1, 0, roomGradeNames.Length - 1)];

        /// <summary>비운 지 t시간째의 오프라인 효율.</summary>
        public float OfflineEfficiency(float hour)
        {
            for (int i = 0; i < offlineSegmentHours.Length; i++) if (hour < offlineSegmentHours[i]) return offlineSegmentEfficiency[i];
            return 0f;
        }

        public float OfflineCapHours => offlineSegmentHours.Length > 0 ? offlineSegmentHours[offlineSegmentHours.Length - 1] : 0f;

        public float ProductionMultiplier(HappinessBand band) => band switch
        {
            HappinessBand.Gloomy => productionMultiplier.x,
            HappinessBand.Excited => productionMultiplier.z,
            _ => productionMultiplier.y,
        };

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
