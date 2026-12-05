using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 가구 1종. advertisements에 이 가구로 할 수 있는 행동을 '광고'한다(심즈 방식).
    /// 가구를 추가하는 것만으로 캐릭터의 행동 후보가 늘어난다.
    /// </summary>
    [CreateAssetMenu(menuName = "Sand Friends/Furniture", fileName = "Furniture")]
    public class FurnitureData : ScriptableObject
    {
        public string id;
        public string displayName;
        public FurnitureTier tier;
        public int price;
        [Tooltip("0보다 크면 모래알 대신 별로 산다 (고급 가구)")]
        public int starPrice;
        public MoodTag mood;
        public Sprite sprite;
        [Tooltip("속한 가구 세트 (테마). 없으면 일반 가구")]
        public FurnitureSetData set;

        [Header("배치")]
        [Tooltip("차지하는 바닥 칸 수 (가로 × 세로, 칸 = 0.5유닛)")]
        public Vector2Int footprint = new Vector2Int(1, 1);

        [Header("사용")]
        [Tooltip("이 가구로 하는 행동 (캐릭터별)")]
        public BehaviorData[] advertisements;
        [Tooltip("사용 지점 (가구 피벗 기준 로컬 좌표). 개수 = 동시 사용 인원")]
        public Vector2[] usePoints = { new Vector2(0f, -0.3f) };
        [Tooltip("사용 중 캐릭터가 바라볼 방향 (-1 왼쪽, 0 그대로, 1 오른쪽)")]
        public int[] useFacing = { 0 };
        [Tooltip("캐릭터를 가구 앞(true) 또는 뒤(false)에 그림")]
        public bool userInFront = true;

        [Tooltip("바닥에 까는 가구(방석·러그): 항상 친구들보다 아래에 그린다")]
        public bool flatOnFloor;

        [Tooltip("앉거나 눕는 가구(의자·소파·침대): 친구가 앞에 있든 위에 앉았든 친구 아래에 그린다. 다른 가구와는 앞뒤를 맞춘다")]
        public bool belowCharacters;
    }
}
