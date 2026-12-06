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
        /// <summary>좌우로 뒤집혀 있는지. 사용 지점과 바라보는 방향도 같이 뒤집힌다.</summary>
        public bool Flipped { get; private set; }

        public void SetFlipped(bool flipped)
        {
            Flipped = flipped;
            Renderer.flipX = flipped;
        }

        /// <summary>뒤집힘을 반영한 사용 지점 (가구 기준 오프셋).</summary>
        public Vector2 UseOffset(int slot)
        {
            var p = data.usePoints[Mathf.Clamp(slot, 0, SlotCount - 1)];
            return Flipped ? new Vector2(-p.x, p.y) : p;
        }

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

        public Vector2 GetUsePoint(int slot) => (Vector2)transform.position + UseOffset(slot);

        public int GetFacing(int slot)
        {
            int f = data.useFacing != null && slot < data.useFacing.Length ? data.useFacing[slot] : 0;
            return Flipped ? -f : f;
        }

        void OnDrawGizmosSelected()
        {
            if (!data || data.usePoints == null) return;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < SlotCount; i++) Gizmos.DrawWireSphere(GetUsePoint(i), 0.12f);
        }
    }

    public static class SortOrder
    {
        /// <summary>Y 좌표 기반 앞뒤 정렬: 아래(앞)에 있을수록 큰 값.</summary>
        public static int FromY(float y) => Mathf.RoundToInt(-y * 100f);

        /// <summary>바닥에 까는 가구는 서 있는 것(친구·가구)보다 항상 아래. 배경(-10000)·격자(-9000)보다는 위.</summary>
        public const int FlatBase = -8000;

        /// <summary>벽 장식: 창틀(-9001)·격자(-9000)보다 앞, 바닥에 깐 가구·서 있는 모든 것보다 뒤.</summary>
        public const int WallBase = -8600;

        /// <summary>
        /// 가구 정렬값. 바닥에 까는 가구는 FlatBase 대역, 나머지는 친구와 똑같이 바닥에 닿은 아랫변(피벗) 높이로:
        /// 화면 아래에 놓일수록 앞에 그린다. 의자 뒤에 선 친구는 의자에 가려지고, 앞에 선 친구는 의자를 가린다.
        /// 가구를 쓰는 중인 친구(앉은 친구)만 CharacterController2D가 그 가구 바로 앞(또는 뒤)으로 붙인다.
        /// </summary>
        public static int ForFurniture(FurnitureData d, float y)
        {
            if (!d) return FromY(y);
            if (d.flatOnFloor) return FlatBase + FromY(y) / 10;
            if (d.onWall) return WallBase + FromY(y) / 10;
            return FromY(y);
        }

        /// <summary>
        /// 가구를 쓰는 중인 친구의 정렬값: 앞에 그리는 가구(의자·소파)면 그 가구보다 한 칸 앞, 뒤에 그리는 가구(식탁 너머)면 한 칸 뒤.
        /// 자기 발 높이가 이미 그보다 앞(뒤)이면 그대로. 같은 가구에 앉은 둘은 자리 번호로 갈린다.
        /// </summary>
        public static int ForUser(int own, Furniture f, int slot)
        {
            if (!f || !f.data) return own;
            int fo = ForFurniture(f.data, f.transform.position.y);
            int s = Mathf.Clamp(slot, 0, 3);
            return f.data.userInFront ? Mathf.Max(own, fo + 1 + s) : Mathf.Min(own, fo - 1 - s);
        }
    }
}
