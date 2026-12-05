using UnityEngine;

namespace SandFriends
{
    /// <summary>방에 놓인 가구 인스턴스. 그리드 칸을 점유하고, 사용 지점마다 예약을 관리한다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class Furniture : MonoBehaviour
    {
        public FurnitureData data;
        [Tooltip("저장용 인스턴스 ID")]
        public string instanceId;

        CharacterController2D[] _slots;
        SpriteRenderer _renderer;
        bool _onGrid;

        public int SlotCount => data && data.usePoints != null ? data.usePoints.Length : 0;
        /// <summary>꾸미기 모드에서 들고 있는 중이면 false. 행동 후보에서 빠진다.</summary>
        public bool Interactable { get; private set; } = true;
        public bool IsPlacedOnGrid => _onGrid;
        public SpriteRenderer Renderer => _renderer ? _renderer : _renderer = GetComponent<SpriteRenderer>();

        void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _slots = new CharacterController2D[Mathf.Max(1, SlotCount)];
            if (string.IsNullOrEmpty(instanceId)) instanceId = System.Guid.NewGuid().ToString("N");
        }

        void OnEnable()
        {
            if (FurnitureManager.I) FurnitureManager.I.Register(this);
            if (RoomGrid.I && !_onGrid && Interactable) { RoomGrid.I.Occupy(this); _onGrid = true; }
        }

        void Start()
        {
            // 매니저·그리드가 늦게 깨어난 경우 대비
            if (FurnitureManager.I) FurnitureManager.I.Register(this);
            if (RoomGrid.I && !_onGrid && Interactable) { RoomGrid.I.Occupy(this); _onGrid = true; }
        }

        void OnDisable()
        {
            if (FurnitureManager.I) FurnitureManager.I.Unregister(this);
            ReleaseAll();
            if (RoomGrid.I && _onGrid) { RoomGrid.I.Vacate(this); _onGrid = false; }
        }

        void LateUpdate()
        {
            _renderer.sortingOrder = SortOrder.ForFurniture(data, transform.position.y) + (Interactable ? 0 : 20000);   // 들고 있을 때는 맨 앞
        }

        // ---------- 꾸미기 모드 ----------

        /// <summary>들어 올린다: 쓰던 친구는 행동을 정상 종료하고, 칸을 비운다.</summary>
        public void PickUp()
        {
            if (!Interactable) return;
            Interactable = false;
            ReleaseAll();
            if (RoomGrid.I && _onGrid) { RoomGrid.I.Vacate(this); _onGrid = false; }
        }

        /// <summary>내려놓는다 (pos는 이미 그리드에 맞춘 위치).</summary>
        public void PutDown(Vector2 pos)
        {
            transform.position = pos;
            Interactable = true;
            Renderer.color = Color.white;
            if (RoomGrid.I && !_onGrid) { RoomGrid.I.Occupy(this); _onGrid = true; }
        }

        // ---------- 사용 예약 ----------

        public bool HasFreeSlot()
        {
            if (!Interactable) return false;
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
            if (!Interactable) return -1;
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

        public int ReservedCount()
        {
            int n = 0;
            if (_slots != null) foreach (var s in _slots) if (s) n++;
            return n;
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

        /// <summary>바닥에 까는 가구는 서 있는 것(친구·가구)보다 항상 아래. 배경(-10000)·격자(-9000)보다는 위.</summary>
        public const int FlatBase = -8000;

        public static int ForFurniture(FurnitureData d, float y) => d && d.flatOnFloor ? FlatBase + FromY(y) / 10 : FromY(y);
    }
}
