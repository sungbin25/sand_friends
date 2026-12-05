using UnityEngine;

namespace SandFriends
{
    /// <summary>방에 놓인 가구 인스턴스. 사용 지점마다 예약을 관리한다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class Furniture : MonoBehaviour
    {
        public FurnitureData data;
        [Tooltip("저장용 인스턴스 ID")]
        public string instanceId;

        CharacterController2D[] _slots;
        SpriteRenderer _renderer;

        public int SlotCount => data && data.usePoints != null ? data.usePoints.Length : 0;

        void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _slots = new CharacterController2D[Mathf.Max(1, SlotCount)];
            if (string.IsNullOrEmpty(instanceId)) instanceId = System.Guid.NewGuid().ToString("N");
        }

        void OnEnable()
        {
            if (FurnitureManager.I) FurnitureManager.I.Register(this);
        }

        void Start()
        {
            // FurnitureManager가 늦게 깨어난 경우 대비
            if (FurnitureManager.I) FurnitureManager.I.Register(this);
        }

        void OnDisable()
        {
            if (FurnitureManager.I) FurnitureManager.I.Unregister(this);
            ReleaseAll();
        }

        void LateUpdate()
        {
            _renderer.sortingOrder = SortOrder.FromY(transform.position.y);
        }

        public bool HasFreeSlot()
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] == null) return true;
            return false;
        }

        public bool IsUsedBy(CharacterController2D c)
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] == c) return true;
            return false;
        }

        /// <summary>가장 가까운 빈 자리를 예약. 실패하면 -1.</summary>
        public int Reserve(CharacterController2D c, Vector2 from)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != null) continue;
                float d = (GetUsePoint(i) - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0) _slots[best] = c;
            return best;
        }

        public void Release(CharacterController2D c)
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] == c) _slots[i] = null;
        }

        void ReleaseAll()
        {
            if (_slots == null) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                var c = _slots[i];
                _slots[i] = null;
                if (c) c.OnFurnitureLost(this);
            }
        }

        public Vector2 GetUsePoint(int slot) =>
            (Vector2)transform.position + data.usePoints[Mathf.Clamp(slot, 0, SlotCount - 1)];

        public int GetFacing(int slot) =>
            data.useFacing != null && slot < data.useFacing.Length ? data.useFacing[slot] : 0;

        void OnDrawGizmosSelected()
        {
            if (!data || data.usePoints == null) return;
            Gizmos.color = Color.cyan;
            foreach (var p in data.usePoints) Gizmos.DrawWireSphere((Vector2)transform.position + p, 0.12f);
        }
    }

    public static class SortOrder
    {
        /// <summary>Y 좌표 기반 앞뒤 정렬: 아래(앞)에 있을수록 큰 값.</summary>
        public static int FromY(float y) => Mathf.RoundToInt(-y * 100f);
    }
}
