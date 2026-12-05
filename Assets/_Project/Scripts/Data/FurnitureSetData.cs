using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 가구 세트 (테마). 같은 세트 가구를 여러 개 놓으면 방 점수 보너스가 붙고,
    /// 세트에 맞는 벽지·바닥까지 고르면 보너스가 더 붙는다. 값은 GameBalance의 세트 항목.
    /// </summary>
    [CreateAssetMenu(menuName = "Sand Friends/Furniture Set", fileName = "FurnitureSet")]
    public class FurnitureSetData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public MoodTag mood;
        [Tooltip("세트에 속한 가구 (각 가구의 set 필드도 이 세트를 가리킨다)")]
        public FurnitureData[] pieces;
        [Tooltip("세트에 맞는 벽지 (RoomTheme.walls의 id)")]
        public string wallId;
        [Tooltip("세트에 맞는 바닥 (RoomTheme.floors의 id)")]
        public string floorId;
        [Tooltip("상점 머리말 색")]
        public Color color = new Color(1f, 0.95f, 0.85f);

        public int Count => pieces != null ? pieces.Length : 0;
    }
}
