using UnityEngine;

namespace SandFriends
{
    /// <summary>꾸미기 모드의 바닥 칸 표시. 든 가구가 놓일 칸을 초록(가능)/빨강(불가)으로 칠한다.</summary>
    public class GridOverlay : MonoBehaviour
    {
        public Color freeColor = new Color(1f, 1f, 1f, 0.16f);
        public Color usedColor = new Color(0.45f, 0.3f, 0.2f, 0.12f);
        public Color validColor = new Color(0.35f, 0.85f, 0.45f, 0.55f);
        public Color invalidColor = new Color(0.95f, 0.35f, 0.35f, 0.55f);

        SpriteRenderer[] _cells;
        RoomGrid _grid;
        RectInt _highlight;
        bool _highlightValid;
        bool _hasHighlight;

        public void Show(bool on)
        {
            if (on && _cells == null) Build();
            gameObject.SetActive(on);
        }

        public void SetHighlight(RectInt footprint, bool valid)
        {
            _highlight = footprint; _highlightValid = valid; _hasHighlight = true;
        }

        public void ClearHighlight() => _hasHighlight = false;

        void Build()
        {
            _grid = RoomGrid.I;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px); tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

            _cells = new SpriteRenderer[_grid.cols * _grid.rows];
            for (int y = 0; y < _grid.rows; y++)
                for (int x = 0; x < _grid.cols; x++)
                {
                    var go = new GameObject($"cell_{x}_{y}");
                    go.transform.SetParent(transform, false);
                    go.transform.position = _grid.CellCenter(new Vector2Int(x, y));
                    go.transform.localScale = Vector3.one * _grid.cellSize * 0.9f;
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.sortingOrder = -9000; // 바닥 바로 위, 가구·친구 아래
                    _cells[y * _grid.cols + x] = sr;
                }
        }

        void LateUpdate()
        {
            if (_cells == null) return;
            for (int y = 0; y < _grid.rows; y++)
                for (int x = 0; x < _grid.cols; x++)
                {
                    var c = new Vector2Int(x, y);
                    Color col = _grid.OccupantAt(c) ? usedColor : freeColor;
                    if (_hasHighlight && _highlight.Contains(c)) col = _highlightValid ? validColor : invalidColor;
                    _cells[y * _grid.cols + x].color = col;
                }
        }
    }
}
