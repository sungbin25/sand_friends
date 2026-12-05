using UnityEngine;

namespace SandFriends
{
    /// <summary>친구에게 주는 선물 (상점에서 모래알로 사서 선물 가방에 담아 둔다).</summary>
    [CreateAssetMenu(menuName = "SandFriends/Gift", fileName = "Gift")]
    public class GiftData : ScriptableObject
    {
        public string id;
        public string displayName;
        public int price;
        public Sprite icon;
        [TextArea] public string description;
    }

    /// <summary>선물을 받은 친구의 마음. 싫어하는 선물은 없다 (아늑한 게임).</summary>
    public enum GiftLevel { Normal = 0, Liked = 1, Loved = 2 }
}
