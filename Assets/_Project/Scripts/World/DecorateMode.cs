using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SandFriends
{
    /// <summary>
    /// 꾸미기 모드 (월드 쪽). 가구를 끌어 칸에 맞춰 놓고, 보관함에서 꺼내고, 보관한다.
    /// 완료하면 새로 놓은 가구에 '구매 직후 보장' 알림을 보내고, 취소하면 들어오기 전 상태로 되돌린다.
    /// UI는 HomeUIController가 맡고, 이 컴포넌트의 공개 메서드를 부른다.
    /// </summary>
    public class DecorateMode : MonoBehaviour
    {
        public static DecorateMode I { get; private set; }

        public GridOverlay overlay;
        public Transform furnitureRoot;
        [Tooltip("이 거리(화면 px) 이상 움직여야 끌기로 본다")]
        public float dragThresholdPx = 12f;

        public bool Active { get; private set; }
        public Furniture Selected { get; private set; }
        /// <summary>선택한 가구를 지금 위치에 둘 수 없는 이유 (가능하면 null).</summary>
        public string SelectedProblem { get; private set; }

        /// <summary>화면 좌표가 UI 위인지 (UI 쪽에서 채운다). 월드 터치와 겹치지 않게 한다.</summary>
        public Func<Vector2, bool> IsPointerOverUI;

        public event Action StateChanged;   // 들어감/나감/선택/배치 변화
        public event Action<string> Message; // 짧은 안내 ("놓을 자리가 없어요")

        struct Snap { public Furniture f; public Vector2 pos; public bool flipped; }
        Vector3Int _themeSnapshot;
        readonly List<Snap> _snapshot = new List<Snap>();
        List<Inventory.Entry> _inventorySnapshot;
        readonly HashSet<Furniture> _spawnedThisSession = new HashSet<Furniture>();
        readonly HashSet<Furniture> _storedThisSession = new HashSet<Furniture>();

        bool _pressing, _dragging;
        Vector2 _pressScreen, _grabOffset, _dragStartPos;
        Camera _cam;

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            _cam = Camera.main;
            if (overlay) overlay.Show(false);
        }

        public int PlacedCount
        {
            get
            {
                int n = 0;
                foreach (var f in FurnitureManager.I.Placed) if (f && f.gameObject.activeInHierarchy && !f.data.onWall) n++;
                return n;
            }
        }

        /// <summary>벽에 걸린 장식 수 (바닥 가구 수와 따로 센다).</summary>
        public int WallCount
        {
            get
            {
                int n = 0;
                foreach (var f in FurnitureManager.I.Placed) if (f && f.gameObject.activeInHierarchy && f.data.onWall) n++;
                return n;
            }
        }

        // ---------- 들어가기 / 완료 / 취소 ----------

        public void Enter()
        {
            if (Active) return;
            Active = true;
            _snapshot.Clear();
            foreach (var f in FurnitureManager.I.Placed) _snapshot.Add(new Snap { f = f, pos = f.transform.position, flipped = f.Flipped });
            if (RoomTheme.I) _themeSnapshot = RoomTheme.I.Snapshot();
            _inventorySnapshot = Inventory.I.Snapshot();
            _spawnedThisSession.Clear();
            _storedThisSession.Clear();
            if (overlay) overlay.Show(true);
            StateChanged?.Invoke();
        }

        public void Complete()
        {
            if (!Active) return;
            if (Selected && !Selected.Interactable) DropSelected(); // 들고 있던 것 정리
            Select(null);
            foreach (var f in _storedThisSession) if (f) Destroy(f.gameObject);
            var fresh = new List<Furniture>();
            foreach (var f in _spawnedThisSession) if (f && f.gameObject.activeInHierarchy) fresh.Add(f);
            Exit();
            foreach (var f in fresh) FurnitureManager.I.NotifyPlaced(f); // 새 가구는 친구가 30초 안에 써 본다
        }

        public void Cancel()
        {
            if (!Active) return;
            Select(null);
            foreach (var f in _spawnedThisSession) if (f) { f.gameObject.SetActive(false); Destroy(f.gameObject); }
            foreach (var s in _snapshot)
            {
                if (!s.f) continue;
                if (!s.f.Interactable) s.f.PutDown(s.pos);
                s.f.Renderer.color = Color.white;
                if (s.f.Flipped != s.flipped)
                {
                    bool on = s.f.gameObject.activeSelf && s.f.IsPlacedOnGrid;
                    if (on) s.f.PickUp();
                    s.f.SetFlipped(s.flipped);
                    if (on) s.f.PutDown(s.f.transform.position);
                }
                if (!s.f.gameObject.activeSelf) { s.f.transform.position = s.pos; s.f.gameObject.SetActive(true); }
                else if ((Vector2)s.f.transform.position != s.pos) { s.f.PickUp(); s.f.PutDown(s.pos); }
            }
            Inventory.I.Restore(_inventorySnapshot);
            if (RoomTheme.I) RoomTheme.I.Restore(_themeSnapshot);
            Exit();
        }

        void Exit()
        {
            Active = false;
            _pressing = _dragging = false;
            _spawnedThisSession.Clear();
            _storedThisSession.Clear();
            if (overlay) { overlay.ClearHighlight(); overlay.Show(false); }
            StateChanged?.Invoke();
        }

        // ---------- 보관함 ----------

        /// <summary>보관함에서 꺼내 방 가운데 근처 빈자리에 놓고 선택한다.</summary>
        public bool PlaceFromInventory(FurnitureData d)
        {
            if (!Active || Inventory.I.Count(d) <= 0) return false;
            if (d.onWall && WallCount >= FurnitureManager.I.maxWall)
            {
                Message?.Invoke($"벽 장식은 {FurnitureManager.I.maxWall}개까지 걸 수 있어요");
                return false;
            }
            if (!d.onWall && PlacedCount >= FurnitureManager.I.maxPlaced)
            {
                Message?.Invoke($"가구는 {FurnitureManager.I.maxPlaced}개까지 놓을 수 있어요");
                return false;
            }
            if (!FindFreeSpot(d, out var pos))
            {
                Message?.Invoke(d.onWall ? "벽에 걸 자리가 없어요" : "놓을 자리가 없어요");
                return false;
            }
            Inventory.I.Take(d);
            var f = FurnitureManager.I.Spawn(d, pos, furnitureRoot);
            _spawnedThisSession.Add(f);
            Select(f);
            return true;
        }

        /// <summary>선택한 가구를 보관함에 넣는다. 쓰던 친구는 행동을 정상 종료한다.</summary>
        public void StoreSelected()
        {
            var f = Selected;
            if (!f) return;
            Select(null);
            Inventory.I.Add(f.data);
            if (!f.Interactable) f.PutDown(f.transform.position); // 상태 정리 후 끔
            if (_spawnedThisSession.Remove(f)) Destroy(f.gameObject);
            else { f.gameObject.SetActive(false); _storedThisSession.Add(f); } // 취소하면 되살린다
            StateChanged?.Invoke();
        }

        /// <summary>고른 가구를 좌우로 뒤집는다. 뒤집으면 앞이 막히면 되돌리고 false.</summary>
        public bool FlipSelected()
        {
            var f = Selected;
            if (!Active || !f) return false;
            if (!f.Interactable) { f.SetFlipped(!f.Flipped); StateChanged?.Invoke(); return true; }   // 들고 있는 중
            Vector2 pos = f.transform.position;
            f.SetFlipped(!f.Flipped);
            if (!RoomGrid.I.CanPlace(f.data, pos, f, out var reason))
            {
                f.SetFlipped(!f.Flipped);
                Message?.Invoke("뒤집으면 " + reason);
                return false;
            }
            // 쓰던 친구는 자리에서 내려오고, 칸은 그대로
            f.PickUp();
            f.PutDown(pos);
            f.Renderer.color = new Color(1f, 1f, 0.85f);
            StateChanged?.Invoke();
            return true;
        }

        bool FindFreeSpot(FurnitureData d, out Vector2 pos)
        {
            var g = RoomGrid.I;
            Vector2 center = g.WorldRect.center;
            float best = float.MaxValue; pos = center; bool found = false;
            if (d.onWall)   // 벽 구역을 훑어 기본 높이 가운데에 가장 가까운 빈자리
            {
                var area = g.WallArea; var want = new Vector2(center.x, g.WallY);
                for (float y = area.yMin; y <= area.yMax; y += g.cellSize * 0.5f)
                    for (float x = area.xMin; x <= area.xMax; x += g.cellSize * 0.5f)
                    {
                        var p = g.Snap(d, new Vector2(x, y));
                        if (!g.CanPlace(d, p, null, out _)) continue;
                        float score = (p - want).sqrMagnitude + 2f * Mathf.Abs(p.y - want.y);   // 같은 거리면 기본 높이 쪽
                        if (score < best) { best = score; pos = p; found = true; }
                    }
                return found;
            }
            for (int y = 0; y < g.rows; y++)
                for (int x = 0; x < g.cols; x++)
                {
                    var p = g.Snap(d, g.CellCenter(new Vector2Int(x, y)) - new Vector2(0, g.cellSize * 0.5f));
                    if (!g.CanPlace(d, p, null, out _)) continue;
                    float score = (p - center).sqrMagnitude + 2f * CrowdedCells(g, g.FootprintAt(d, p));
                    if (score < best) { best = score; pos = p; found = true; }
                }
            return found;
        }

        /// <summary>
        /// 발자리 둘레의 다른 가구 칸 수. 가구 그림은 발자리보다 위로 높게 솟으므로 위쪽은 두 줄을 본다.
        /// 보관함에서 꺼낸 가구가 다른 가구에 딱 붙어 겹쳐 보이지 않게 여유 있는 자리를 고르는 데 쓴다.
        /// </summary>
        static int CrowdedCells(RoomGrid g, RectInt fp)
        {
            int n = 0;
            for (int y = fp.yMin - 1; y < fp.yMax + 2; y++)
                for (int x = fp.xMin - 1; x < fp.xMax + 1; x++)
                {
                    if (x >= fp.xMin && x < fp.xMax && y >= fp.yMin && y < fp.yMax) continue;
                    if (g.OccupantAt(new Vector2Int(x, y))) n++;
                }
            return n;
        }

        // ---------- 선택 / 끌기 ----------

        public void Select(Furniture f)
        {
            if (Selected == f) return;
            if (Selected) Selected.Renderer.color = Color.white;
            Selected = f;
            SelectedProblem = null;
            if (overlay) overlay.ClearHighlight();
            if (f)
            {
                f.Renderer.color = new Color(1f, 1f, 0.85f);
                if (overlay) overlay.SetHighlight(RoomGrid.I.FootprintAt(f.data, f.transform.position), true);
            }
            StateChanged?.Invoke();
        }

        void Update()
        {
            if (!Active) return;
            var pointer = Pointer.current;
            if (pointer == null) return;
            if (!_cam) _cam = Camera.main;
            Vector2 screen = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                if (IsPointerOverUI != null && IsPointerOverUI(screen)) return;
                var hit = HitTest(ScreenToWorld(screen));
                _pressing = true;
                _dragging = false;
                _pressScreen = screen;
                Select(hit);
                if (hit) { _grabOffset = (Vector2)hit.transform.position - ScreenToWorld(screen); _dragStartPos = hit.transform.position; }
            }

            if (_pressing && pointer.press.isPressed && Selected)
            {
                if (!_dragging && (screen - _pressScreen).magnitude > dragThresholdPx)
                {
                    _dragging = true;
                    Selected.PickUp(); // 쓰던 친구는 정상 종료, 칸 비움
                }
                if (_dragging) DragTo(ScreenToWorld(screen) + _grabOffset);
            }

            if (_pressing && pointer.press.wasReleasedThisFrame)
            {
                _pressing = false;
                if (_dragging) { _dragging = false; DropSelected(); }
            }
        }

        void DragTo(Vector2 desired)
        {
            var g = RoomGrid.I;
            var d = Selected.data;
            var snapped = g.Snap(d, desired);
            Selected.transform.position = snapped;
            bool ok = g.CanPlace(d, snapped, Selected, out var why);
            SelectedProblem = ok ? null : why;
            Selected.Renderer.color = ok ? new Color(0.85f, 1f, 0.85f) : new Color(1f, 0.7f, 0.7f);
            if (overlay) overlay.SetHighlight(g.FootprintAt(d, snapped), ok);
            StateChanged?.Invoke();
        }

        void DropSelected()
        {
            var f = Selected;
            if (!f) return;
            var g = RoomGrid.I;
            Vector2 pos = f.transform.position;
            if (!g.CanPlace(f.data, pos, f, out var why))
            {
                Message?.Invoke(why + " — 원래 자리로 돌려놓았어요");
                pos = _dragStartPos;
            }
            f.PutDown(pos);
            f.Renderer.color = new Color(1f, 1f, 0.85f);
            SelectedProblem = null;
            if (overlay) overlay.SetHighlight(g.FootprintAt(f.data, pos), true);
            StateChanged?.Invoke();
        }

        Furniture HitTest(Vector2 world)
        {
            Furniture best = null; int bestOrder = int.MinValue;
            foreach (var f in FurnitureManager.I.Placed)
            {
                if (!f || !f.gameObject.activeInHierarchy) continue;
                var b = f.Renderer.bounds;
                b.Expand(new Vector3(0.1f, 0.1f, 10f)); // 작은 가구(공)도 잡기 쉽게
                if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) continue;
                if (f.Renderer.sortingOrder > bestOrder) { bestOrder = f.Renderer.sortingOrder; best = f; }
            }
            return best;
        }

        Vector2 ScreenToWorld(Vector2 s) => _cam.ScreenToWorldPoint(new Vector3(s.x, s.y, -_cam.transform.position.z));
    }
}
