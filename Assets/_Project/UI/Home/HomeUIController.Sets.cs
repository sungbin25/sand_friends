using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>
    /// 가구 세트 (테마): 상점 '세트' 탭, 꾸미기 상단의 세트 진행, 세트 완성 알림.
    /// 세트 가구는 '가구' 탭에 나오지 않고 '세트' 탭에서 세트별로 묶어 보여 준다.
    /// </summary>
    public partial class HomeUIController
    {
        static FurnitureSetData[] Sets => RoomScore.I ? RoomScore.I.sets : null;

        /// <summary>이 가구를 파는 상점 탭.</summary>
        public static ShopTab ShopTabFor(FurnitureData d) => d && d.set ? ShopTab.Set : ShopTab.Furniture;

        void HookSets(bool on)
        {
            RoomScore.SetCompleted -= OnSetCompleted;
            if (on) RoomScore.SetCompleted += OnSetCompleted;
        }

        void RefreshSetShop()
        {
            var sets = Sets;
            if (sets == null) return;
            foreach (var s in sets)
            {
                if (!s) continue;
                _shopList.Add(SetHeader(s));
                foreach (var d in s.pieces)
                    if (d) _shopList.Add(FurnitureCard(d));
            }
        }

        /// <summary>세트 머리말: 이름 · 설명 · 벽지와 바닥 미리보기 · 방에 놓은 수와 보너스.</summary>
        VisualElement SetHeader(FurnitureSetData s)
        {
            var rs = RoomScore.I;
            var p = rs ? rs.Progress(s) : new RoomScore.SetProgress { total = s.Count };
            var b = rs ? rs.balance : null;

            var head = new VisualElement { name = "set-head-" + s.id, pickingMode = PickingMode.Ignore };
            head.AddToClassList("set-head");
            head.EnableInClassList("set-head--active", p.Active);
            head.style.backgroundColor = s.color;

            var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
            swatch.AddToClassList("set-swatch");
            var wall = new VisualElement { pickingMode = PickingMode.Ignore };
            wall.AddToClassList("set-swatch-wall");
            var floor = new VisualElement { pickingMode = PickingMode.Ignore };
            floor.AddToClassList("set-swatch-floor");
            var theme = RoomTheme.I;
            var wo = FindOption(theme ? theme.walls : null, s.wallId);
            var fo = FindOption(theme ? theme.floors : null, s.floorId);
            if (wo != null && wo.preview) wall.style.backgroundImage = new StyleBackground(wo.preview);
            if (fo != null && fo.preview) floor.style.backgroundImage = new StyleBackground(fo.preview);
            swatch.Add(wall); swatch.Add(floor);
            head.Add(swatch);

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("set-body");
            var title = new Label(s.displayName) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("set-title"); title.AddToClassList("bold");
            body.Add(title);
            if (!string.IsNullOrEmpty(s.description))
            {
                var desc = new Label(s.description) { pickingMode = PickingMode.Ignore };
                desc.AddToClassList("set-desc");
                body.Add(desc);
            }
            string room = $"벽지 {(wo != null ? wo.displayName : "-")}{(p.wallMatch ? " ✓" : "")} · 바닥 {(fo != null ? fo.displayName : "-")}{(p.floorMatch ? " ✓" : "")}";
            var rl = new Label(room) { pickingMode = PickingMode.Ignore };
            rl.AddToClassList("set-room");
            body.Add(rl);
            var progress = new Label(SetProgressText(s, p, b)) { name = "set-progress-" + s.id, pickingMode = PickingMode.Ignore };
            progress.AddToClassList("set-progress"); progress.AddToClassList("bold");
            body.Add(progress);
            head.Add(body);
            return head;
        }

        /// <summary>"방에 3/5 · 보너스 +10점" 또는 "3개 놓으면 +10점, 5개 다 놓으면 +25점".</summary>
        static string SetProgressText(FurnitureSetData s, RoomScore.SetProgress p, GameBalance b)
        {
            string placed = $"방에 {p.placed}/{p.total}";
            if (p.Active) return $"{placed} · 세트 보너스 +{p.bonus:0}점";
            if (!b || b.furnitureSetCounts == null || b.furnitureSetCounts.Length == 0) return placed;
            int first = b.furnitureSetCounts[0];
            int last = Mathf.Min(b.furnitureSetCounts[b.furnitureSetCounts.Length - 1], p.total);
            return $"{placed} · {first}개 +{b.furnitureSetBonus[0]}점, {last}개 다 +{b.furnitureSetBonus[b.furnitureSetBonus.Length - 1]}점";
        }

        static RoomTheme.Option FindOption(RoomTheme.Option[] options, string id)
        {
            if (options == null) return null;
            foreach (var o in options) if (o != null && o.id == id) return o;
            return null;
        }

        /// <summary>꾸미기 상단에 붙일 세트 한 줄 (놓은 세트 가구가 없으면 null).</summary>
        string DecoSetLine()
        {
            var rs = RoomScore.I;
            if (!rs) return null;
            var (s, p) = rs.TopSet();
            if (!s) return null;
            return p.Active ? $"{s.displayName} {p.placed}/{p.total} +{p.bonus:0}" : $"{s.displayName} {p.placed}/{p.total}";
        }

        void OnSetCompleted(FurnitureSetData s)
        {
            if (Root == null || !s) return;
            var p = RoomScore.I ? RoomScore.I.Progress(s) : default;
            string room = p.wallMatch && p.floorMatch ? "" : " 벽지·바닥도 맞춰 보세요";
            ShowToast($"{s.displayName} 세트 완성! 방 점수 +{p.bonus:0}.{room}", 3f);
            GameSettings.Vibrate();
            UISound?.Invoke("affection_up");
        }
    }
}
