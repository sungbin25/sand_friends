using UnityEngine;

namespace SandFriends
{
    /// <summary>캐릭터가 걸을 수 있는 바닥 영역 (월드 좌표 사각형).</summary>
    public class RoomArea : MonoBehaviour
    {
        public static RoomArea I { get; private set; }

        public Rect walkable = new Rect(-3f, -4.4f, 6f, 4.6f);

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        public Vector2 Clamp(Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, walkable.xMin, walkable.xMax), Mathf.Clamp(p.y, walkable.yMin, walkable.yMax));

        public Vector2 RandomPoint() =>
            new Vector2(Random.Range(walkable.xMin, walkable.xMax), Random.Range(walkable.yMin, walkable.yMax));

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.6f);
            Gizmos.DrawWireCube(walkable.center, walkable.size);
        }
    }
}
