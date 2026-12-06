using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 방 바닥 그리드 (0.5유닛 칸). 가구 배치 칸 점유, 배치 가능 판정, A* 경로 탐색을 맡는다.
    /// 가구 위치 = 점유 칸 묶음의 아래쪽 가운데 (가구 스프라이트 피벗과 같은 점).
    /// </summary>
    public class RoomGrid : MonoBehaviour
    {
        public static RoomGrid I { get; private set; }

        [Tooltip("그리드 왼쪽 아래 모서리 (월드)")]
        public Vector2 origin = new Vector2(-3.25f, -4.5f);
        public float cellSize = 0.5f;
        public int cols = 13;
        public int rows = 10;
        [Tooltip("벽 장식 기본 높이 (보관함에서 꺼낼 때): 바닥 그리드 윗변(벽과 바닥 경계)에서 위로")]
        public float wallHeight = 1.35f;
        [Tooltip("벽 장식을 걸 수 있는 구역: 아랫변은 경계에서 이만큼 위부터 (걸레받이 위)")]
        public float wallMinAbove = 0.3f;
        [Tooltip("벽 장식을 걸 수 있는 구역: 윗변은 경계에서 이만큼 위까지 (위쪽 화면 버튼에 가리지 않게)")]
        public float wallMaxAbove = 4.0f;

        /// <summary>가구 배치·이동·제거로 막힌 칸이 바뀌었다.</summary>
        public event Action Changed;

        Furniture[] _occ;

        public Rect WorldRect => new Rect(origin, new Vector2(cols * cellSize, rows * cellSize));

        /// <summary>벽 장식의 기본 피벗(아랫변) 높이.</summary>
        public float WallY => origin.y + rows * cellSize + wallHeight;
        /// <summary>벽 장식을 걸 수 있는 구역 (그림이 이 안에 들어가야 한다).</summary>
        public Rect WallArea
        {
            get
            {
                var room = WorldRect;
                return Rect.MinMaxRect(room.xMin, room.yMax + wallMinAbove, room.xMax, room.yMax + wallMaxAbove);
            }
        }

        void Awake()
        {
            I = this;
            _occ = new Furniture[cols * rows];
        }

        void OnDestroy() { if (I == this) I = null; }

        // ---------- 좌표 ----------

        public Vector2Int WorldToCell(Vector2 p) =>
            new Vector2Int(Mathf.FloorToInt((p.x - origin.x) / cellSize), Mathf.FloorToInt((p.y - origin.y) / cellSize));

        public Vector2 CellCenter(Vector2Int c) =>
            origin + new Vector2((c.x + 0.5f) * cellSize, (c.y + 0.5f) * cellSize);

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < cols && c.y < rows;

        public Furniture OccupantAt(Vector2Int c) => InBounds(c) ? _occ[c.y * cols + c.x] : null;

        public bool IsFree(Vector2Int c, Furniture passable = null)
        {
            if (!InBounds(c)) return false;
            var o = _occ[c.y * cols + c.x];
            return o == null || o == passable;
        }

        public bool IsFreeWorld(Vector2 p, Furniture passable = null) => IsFree(WorldToCell(p), passable);

        /// <summary>가구를 pos(아래 가운데)에 놓았을 때 차지하는 칸.</summary>
        public RectInt FootprintAt(FurnitureData d, Vector2 pos)
        {
            if (d.onWall) return new RectInt(WorldToCell(pos), Vector2Int.zero);   // 벽 장식은 바닥 칸이 없다
            var size = FootprintSize(d);
            var bl = WorldToCell(pos + new Vector2(-size.x * cellSize * 0.5f + cellSize * 0.5f, cellSize * 0.5f));
            return new RectInt(bl, size);
        }

        public static Vector2Int FootprintSize(FurnitureData d) =>
            new Vector2Int(Mathf.Max(1, d.footprint.x), Mathf.Max(1, d.footprint.y));

        /// <summary>원하는 위치에 가장 가까운, 칸에 맞춘 가구 위치.</summary>
        public Vector2 Snap(FurnitureData d, Vector2 desired)
        {
            if (d.onWall)   // 벽 어디에나: 칸 반쪽 단위로, 그림이 벽 구역 안에 들어가게
            {
                var area = WallArea; var rr = WallRect(d, Vector2.zero);   // 피벗 기준 그림 사각형
                float step = cellSize * 0.5f;
                float x = Mathf.Round(desired.x / step) * step, y = Mathf.Round(desired.y / step) * step;
                float l = area.xMin - rr.xMin, r = area.xMax - rr.xMax, b = area.yMin - rr.yMin, t = area.yMax - rr.yMax;
                return new Vector2(l <= r ? Mathf.Clamp(x, l, r) : area.center.x, b <= t ? Mathf.Clamp(y, b, t) : b);
            }
            var size = FootprintSize(d);
            int ox = Mathf.RoundToInt((desired.x - size.x * cellSize * 0.5f - origin.x) / cellSize);
            int oy = Mathf.RoundToInt((desired.y - origin.y) / cellSize);
            ox = Mathf.Clamp(ox, 0, cols - size.x);
            oy = Mathf.Clamp(oy, 0, rows - size.y);
            return origin + new Vector2(ox * cellSize + size.x * cellSize * 0.5f, oy * cellSize);
        }

        // ---------- 배치 ----------

        /// <summary>
        /// 배치 가능 판정: 칸이 그리드 안이고 비어 있어야 하며, 이 가구의 사용 지점이 다른 가구에 막히지 않고,
        /// 다른 가구의 사용 지점을 덮지 않아야 한다.
        /// </summary>
        public bool CanPlace(FurnitureData d, Vector2 pos, Furniture self, out string reason)
        {
            if (d.onWall) return CanPlaceWall(d, pos, self, out reason);
            var fp = FootprintAt(d, pos);
            for (int y = fp.yMin; y < fp.yMax; y++)
                for (int x = fp.xMin; x < fp.xMax; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!InBounds(c)) { reason = "방 밖이에요"; return false; }
                    if (!IsFree(c, self)) { reason = "다른 가구와 겹쳐요"; return false; }
                }

            if (d.usePoints != null)
                foreach (var raw in d.usePoints)
                {
                    var up = self && self.Flipped ? new Vector2(-raw.x, raw.y) : raw;   // 뒤집힌 가구는 사용 지점도 거울
                    var c = WorldToCell(pos + up);
                    if (fp.Contains(c)) continue; // 가구 위에 앉는 사용 지점 (쿠션)
                    if (!IsFree(c, self)) { reason = "앞을 다른 가구가 막아요"; return false; }
                }

            if (FurnitureManager.I)
                foreach (var other in FurnitureManager.I.Placed)
                {
                    if (!other || other == self || !other.IsPlacedOnGrid) continue;
                    for (int k = 0; k < other.SlotCount; k++)
                    {
                        var c = WorldToCell(other.GetUsePoint(k));
                        if (fp.Contains(c) && OccupantAt(c) != other) { reason = $"{other.data.displayName} 앞을 막아요"; return false; }
                    }
                }

            reason = null;
            return true;
        }

        static float WallHalfWidth(FurnitureData d) => d.sprite ? d.sprite.bounds.extents.x : 0.4f;

        /// <summary>벽 장식이 pos에 걸렸을 때 그림이 차지하는 사각형.</summary>
        public static Rect WallRect(FurnitureData d, Vector2 pos)
        {
            if (!d.sprite) return new Rect(pos.x - 0.4f, pos.y, 0.8f, 0.8f);
            var b = d.sprite.bounds;
            return new Rect(pos.x - b.extents.x, pos.y + b.min.y, b.size.x, b.size.y);
        }

        /// <summary>벽 장식: 방 폭 안, 창문과 다른 벽 장식에 겹치지 않게.</summary>
        public bool CanPlaceWall(FurnitureData d, Vector2 pos, Furniture self, out string reason)
        {
            var r = WallRect(d, pos);
            var area = WallArea;
            if (r.xMin < area.xMin - 0.01f || r.xMax > area.xMax + 0.01f || r.yMin < area.yMin - 0.01f || r.yMax > area.yMax + 0.01f) { reason = "벽 밖이에요"; return false; }
            var day = DayCycle.I;
            if (day && day.frameRenderer && day.frameRenderer.enabled)
            {
                var wb = day.frameRenderer.bounds;
                if (r.Overlaps(new Rect(wb.min.x - 0.02f, wb.min.y - 0.02f, wb.size.x + 0.04f, wb.size.y + 0.04f))) { reason = "창문과 겹쳐요"; return false; }
            }
            if (FurnitureManager.I)
                foreach (var other in FurnitureManager.I.Placed)
                {
                    if (!other || other == self || !other.data || !other.data.onWall || !other.gameObject.activeInHierarchy || !other.Interactable) continue;
                    if (r.Overlaps(WallRect(other.data, other.transform.position))) { reason = "다른 벽 장식과 겹쳐요"; return false; }
                }
            reason = null;
            return true;
        }

        public void Occupy(Furniture f)
        {
            if (f.data && f.data.onWall) return;   // 바닥 칸을 막지 않는다
            var fp = FootprintAt(f.data, f.transform.position);
            for (int y = fp.yMin; y < fp.yMax; y++)
                for (int x = fp.xMin; x < fp.xMax; x++)
                    if (InBounds(new Vector2Int(x, y))) _occ[y * cols + x] = f;
            Changed?.Invoke();
        }

        public void Vacate(Furniture f)
        {
            bool any = false;
            for (int i = 0; i < _occ.Length; i++)
                if (_occ[i] == f) { _occ[i] = null; any = true; }
            if (any) Changed?.Invoke();
        }

        /// <summary>빈 칸 중 하나 (가구·사용 지점 제외)를 무작위로.</summary>
        public Vector2 RandomFreePoint()
        {
            for (int i = 0; i < 40; i++)
            {
                var c = new Vector2Int(UnityEngine.Random.Range(0, cols), UnityEngine.Random.Range(0, rows));
                if (IsFree(c)) return CellCenter(c) + UnityEngine.Random.insideUnitCircle * cellSize * 0.3f;
            }
            return WorldRect.center;
        }

        public Vector2 NearestFreePoint(Vector2 p)
        {
            var start = WorldToCell(p);
            if (IsFree(start)) return p;
            for (int r = 1; r < Mathf.Max(cols, rows); r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        var c = start + new Vector2Int(dx, dy);
                        if (IsFree(c)) return CellCenter(c);
                    }
            return p;
        }

        // ---------- 경로 탐색 (A*, 8방향, 모서리 끼기 금지) ----------

        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        /// <summary>
        /// from → to 경로 (월드 좌표, to 포함, from 제외). 목표 가구(target)의 칸은 지나갈 수 있다(쿠션 위에 앉기).
        /// 시작 칸이 막혀 있어도 출발은 허용한다. 길이 없으면 null.
        /// </summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to, Furniture target)
        {
            var s = WorldToCell(from);
            var g = WorldToCell(to);
            if (!InBounds(g) || !IsFree(g, target)) return null;
            if (!InBounds(s)) s = WorldToCell(NearestFreePoint(ClampToGrid(from)));
            if (s == g) return new List<Vector2> { to };

            int n = cols * rows;
            var gScore = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { gScore[i] = float.MaxValue; came[i] = -1; }
            int si = s.y * cols + s.x, gi = g.y * cols + g.x;
            gScore[si] = 0f;
            var open = new List<int> { si };

            while (open.Count > 0)
            {
                int bestK = 0; float bestF = float.MaxValue;
                for (int k = 0; k < open.Count; k++)
                {
                    int idx = open[k];
                    float f = gScore[idx] + Heuristic(idx % cols, idx / cols, g);
                    if (f < bestF) { bestF = f; bestK = k; }
                }
                int cur = open[bestK];
                open.RemoveAt(bestK);
                if (cur == gi) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                var cc = new Vector2Int(cur % cols, cur / cols);

                foreach (var d in Dirs)
                {
                    var nc = cc + d;
                    if (!InBounds(nc)) continue;
                    int ni = nc.y * cols + nc.x;
                    if (closed[ni] || !IsFree(nc, target)) continue;
                    if (d.x != 0 && d.y != 0 &&
                        (!IsFree(new Vector2Int(cc.x + d.x, cc.y), target) || !IsFree(new Vector2Int(cc.x, cc.y + d.y), target)))
                        continue; // 가구 모서리를 대각선으로 뚫고 지나가지 않게
                    float step = (d.x != 0 && d.y != 0) ? 1.4142f : 1f;
                    float ng = gScore[cur] + step;
                    if (ng < gScore[ni])
                    {
                        gScore[ni] = ng;
                        came[ni] = cur;
                        open.Add(ni);
                    }
                }
            }
            if (came[gi] < 0) return null;

            var cells = new List<Vector2Int>();
            for (int c = gi; c != si && c >= 0; c = came[c]) cells.Add(new Vector2Int(c % cols, c / cols));
            cells.Reverse();

            // 직선으로 갈 수 있는 중간 칸은 건너뛴다 (지그재그 방지)
            var path = new List<Vector2>();
            Vector2 anchor = from;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector2 next = i == cells.Count - 1 ? to : CellCenter(cells[i + 1]);
                Vector2 here = i == cells.Count - 1 ? to : CellCenter(cells[i]);
                if (i == cells.Count - 1 || !LineClear(anchor, next, target))
                {
                    path.Add(here);
                    anchor = here;
                }
            }
            if (path.Count == 0 || path[path.Count - 1] != to) path.Add(to);
            return path;
        }

        float Heuristic(int x, int y, Vector2Int g)
        {
            int dx = Mathf.Abs(x - g.x), dy = Mathf.Abs(y - g.y);
            return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
        }

        /// <summary>두 점 사이를 캐릭터 폭만큼 지나갈 수 있는지 (가구 칸을 지나지 않는지).</summary>
        public bool LineClear(Vector2 a, Vector2 b, Furniture passable)
        {
            float len = Vector2.Distance(a, b);
            int steps = Mathf.CeilToInt(len / (cellSize * 0.25f));
            Vector2 side = len > 0.001f ? Vector2.Perpendicular((b - a) / len) * cellSize * 0.3f : Vector2.zero;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 1f : i / (float)steps);
                if (!IsFreeWorld(p, passable) || !IsFreeWorld(p + side, passable) || !IsFreeWorld(p - side, passable))
                {
                    // 출발점 칸이 막혀 있는 경우(가구 위에서 내려올 때)는 허용
                    if (WorldToCell(p) == WorldToCell(a)) continue;
                    return false;
                }
            }
            return true;
        }

        public Vector2 ClampToGrid(Vector2 p)
        {
            var r = WorldRect;
            return new Vector2(Mathf.Clamp(p.x, r.xMin + 0.01f, r.xMax - 0.01f), Mathf.Clamp(p.y, r.yMin + 0.01f, r.yMax - 0.01f));
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.35f);
            for (int x = 0; x <= cols; x++)
                Gizmos.DrawLine(origin + new Vector2(x * cellSize, 0), origin + new Vector2(x * cellSize, rows * cellSize));
            for (int y = 0; y <= rows; y++)
                Gizmos.DrawLine(origin + new Vector2(0, y * cellSize), origin + new Vector2(cols * cellSize, y * cellSize));
            if (_occ == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.35f);
            for (int i = 0; i < _occ.Length; i++)
                if (_occ[i]) Gizmos.DrawCube(CellCenter(new Vector2Int(i % cols, i / cols)), Vector3.one * cellSize * 0.9f);
        }
    }
}
