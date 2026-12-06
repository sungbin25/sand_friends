using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 벽지·바닥 바꾸기. 방 배경 그림(크림 벽 + 밝은 나무 바닥) 위에 벽과 바닥 구역을 타일로 덮는다.
    /// 0번 선택지는 배경 그림 그대로 (타일 없음). 걸레받이 띠는 배경 그림의 것을 그대로 보여 준다.
    /// 창문도 여기서 고른다 (그리기와 시간대별 바깥 풍경은 DayCycle).
    /// </summary>
    public class RoomTheme : MonoBehaviour
    {
        public static RoomTheme I { get; private set; }

        [Serializable]
        public class Option
        {
            public string id;
            public string displayName;
            [Tooltip("방에 깔 타일 (없으면 배경 그림 그대로)")]
            public Sprite tile;
            [Tooltip("선택 카드에 보일 그림")]
            public Sprite preview;
        }

        /// <summary>창문: tile = 창틀, glass = 시간대(DayPhase 순서)별 유리 너머 풍경.</summary>
        [Serializable]
        public class WindowOption : Option
        {
            [Tooltip("새벽·아침·한낮·저녁·밤 순서")]
            public Sprite[] glass;
        }

        public Option[] walls;
        public Option[] floors;
        public WindowOption[] windows;
        public SpriteRenderer wallRenderer;
        public SpriteRenderer floorRenderer;
        [Tooltip("벽 구역 (월드): 걸레받이 위부터 방 위끝까지")]
        public Rect wallRect = new Rect(-3.6f, 0.60f, 7.2f, 5.8f);
        [Tooltip("바닥 구역 (월드): 방 아래끝부터 걸레받이 아래까지")]
        public Rect floorRect = new Rect(-3.6f, -6.4f, 7.2f, 6.847f);

        [Tooltip("방 그림 밖(길쭉한·넓은 화면)까지 벽지·바닥으로 채울 카메라. 비우면 Camera.main")]
        public Camera fillCamera;
        /// <summary>기본 벽지·바닥(방 그림 그대로)일 때 그림 밖을 채우는 층: 방 그림(-10000)보다 뒤.</summary>
        public const int FillOrder = -10001;
        /// <summary>고른 벽지·바닥 층: 방 그림 위.</summary>
        public const int ThemeOrder = -9990;
        Rect _view;

        public int WallIndex { get; private set; }
        public int FloorIndex { get; private set; }
        public int WindowIndex { get; private set; }
        public WindowOption CurrentWindow => windows != null && WindowIndex >= 0 && WindowIndex < windows.Length ? windows[WindowIndex] : null;
        public event Action Changed;

        void Awake()
        {
            I = this;
            Apply();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        public void SetWall(int index)
        {
            if (walls == null || walls.Length == 0) return;
            WallIndex = Mathf.Clamp(index, 0, walls.Length - 1);
            Apply();
            Changed?.Invoke();
        }

        public void SetFloor(int index)
        {
            if (floors == null || floors.Length == 0) return;
            FloorIndex = Mathf.Clamp(index, 0, floors.Length - 1);
            Apply();
            Changed?.Invoke();
        }

        public void SetWindow(int index)
        {
            if (windows == null || windows.Length == 0) return;
            WindowIndex = Mathf.Clamp(index, 0, windows.Length - 1);
            Changed?.Invoke();
        }

        /// <summary>(벽지, 바닥, 창문).</summary>
        public Vector3Int Snapshot() => new Vector3Int(WallIndex, FloorIndex, WindowIndex);

        public void Restore(Vector3Int s)
        {
            if (s == Snapshot()) return;
            WallIndex = s.x; FloorIndex = s.y;
            WindowIndex = windows != null && windows.Length > 0 ? Mathf.Clamp(s.z, 0, windows.Length - 1) : 0;
            Apply();
            Changed?.Invoke();
        }

        void LateUpdate()
        {
            var v = ViewRect();
            if (Mathf.Abs(v.xMin - _view.xMin) > 0.01f || Mathf.Abs(v.xMax - _view.xMax) > 0.01f
                || Mathf.Abs(v.yMin - _view.yMin) > 0.01f || Mathf.Abs(v.yMax - _view.yMax) > 0.01f)
            {
                _view = v;
                Apply();
            }
        }

        /// <summary>카메라가 보는 구역 + 여유 1유닛 (카메라가 움직이는 한 프레임 동안 빈 곳이 보이지 않게).</summary>
        Rect ViewRect()
        {
            var cam = fillCamera ? fillCamera : Camera.main;
            if (!cam || !cam.orthographic) return default;
            float h = cam.orthographicSize, w = h * cam.aspect;
            var p = cam.transform.position;
            return Rect.MinMaxRect(p.x - w - 1f, p.y - h - 1f, p.x + w + 1f, p.y + h + 1f);
        }

        void Apply()
        {
            Rect wall = wallRect, floor = floorRect;
            bool baseFloor = floors == null || FloorIndex < 0 || FloorIndex >= floors.Length || !floors[FloorIndex].tile;
            if (_view.width > 0f)   // 길쭉한 화면은 위로 벽, 넓은 화면은 옆으로 벽·바닥이 이어진다
            {
                wall = Rect.MinMaxRect(Mathf.Min(wallRect.xMin, _view.xMin), wallRect.yMin, Mathf.Max(wallRect.xMax, _view.xMax), Mathf.Max(wallRect.yMax, _view.yMax));
                // 기본 바닥은 그림 뒤에 깔리므로 걸레받이 높이까지 채워 옆쪽 틈이 없게
                floor = Rect.MinMaxRect(Mathf.Min(floorRect.xMin, _view.xMin), Mathf.Min(floorRect.yMin, _view.yMin), Mathf.Max(floorRect.xMax, _view.xMax),
                    baseFloor ? wallRect.yMin : floorRect.yMax);
            }
            Lay(wallRenderer, walls, WallIndex, wall);
            Lay(floorRenderer, floors, FloorIndex, floor);
        }

        static void Lay(SpriteRenderer r, Option[] options, int index, Rect rect)
        {
            if (!r) return;
            var opt = options != null && index >= 0 && index < options.Length ? options[index] : null;
            var tile = opt?.tile;
            bool fill = !tile;   // 기본(방 그림 그대로): 미리보기 타일을 그림 뒤에 깔아 그림 밖만 채운다
            if (fill) tile = opt?.preview;
            r.enabled = tile;
            if (!tile) return;
            r.sortingOrder = fill ? FillOrder : ThemeOrder;
            r.sprite = tile;
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            r.size = rect.size;
            // 피벗이 어디든 구역을 정확히 덮도록 위치를 맞춘다
            Vector2 pivot = tile.pivot / tile.rect.size;
            r.transform.position = new Vector3(rect.xMin + pivot.x * rect.width, rect.yMin + pivot.y * rect.height, 0f);
        }
    }
}
