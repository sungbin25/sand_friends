using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>
    /// Home 화면 UI (UI Toolkit): 하단 탐색, 꾸미기 모드, 친구 화면, 안내 토스트.
    /// 상태마다 공개 메서드를 두어 테스트·다른 스크립트가 직접 부를 수 있게 한다.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public class HomeUIController : MonoBehaviour
    {
        [Tooltip("친구 화면의 '선호 가구' 계산에 쓰는 전체 가구 목록")]
        public FurnitureData[] catalog;

        [Header("탐색 아이콘")]
        public Sprite shopIcon;
        public Sprite decorateIcon;
        public Sprite albumIcon;
        public Sprite friendsIcon;

        /// <summary>효과음 연결 지점: "click", "open", "close", "place", "store", "error".</summary>
        public event Action<string> UISound;

        public VisualElement Root { get; private set; }
        public bool FriendsOpen { get; private set; }

        PanelRenderer _renderer;
        int _version = -1;

        VisualElement _nav, _decorate, _decoTop, _decoBottom, _selection, _friends, _friendsSheet;
        Rect _appliedSafeArea;
        Vector2 _appliedScreen;
        Label _decoCount, _selName, _selHint, _invEmpty, _toast;
        ScrollView _invScroll, _friendList;
        float _toastUntil, _friendsRefresh;

        static readonly string[] PeriodNames = { "아침", "낮", "저녁", "밤" };

        void Awake() => _renderer = GetComponent<PanelRenderer>();

        void OnEnable()
        {
            _renderer.RegisterUIReloadCallback(OnUIReload);
        }

        void OnDisable()
        {
            _renderer.UnregisterUIReloadCallback(OnUIReload);
            Unhook();
        }

        void Start() => Hook();

        void Hook()
        {
            if (DecorateMode.I)
            {
                DecorateMode.I.StateChanged -= RefreshDecorate;
                DecorateMode.I.StateChanged += RefreshDecorate;
                DecorateMode.I.Message -= OnDecorateMessage;
                DecorateMode.I.Message += OnDecorateMessage;
                DecorateMode.I.IsPointerOverUI = IsPointerOverUI;
            }
            if (Inventory.I)
            {
                Inventory.I.Changed -= RefreshDecorate;
                Inventory.I.Changed += RefreshDecorate;
            }
        }

        void Unhook()
        {
            if (DecorateMode.I) { DecorateMode.I.StateChanged -= RefreshDecorate; DecorateMode.I.Message -= OnDecorateMessage; }
            if (Inventory.I) Inventory.I.Changed -= RefreshDecorate;
        }

        void OnUIReload(PanelRenderer r, VisualElement root, int version)
        {
            if (version == _version) return;
            _version = version;
            Root = root;

            _nav = root.Q("nav");
            _decorate = root.Q("decorate");
            _decoTop = root.Q("deco-top");
            _decoBottom = root.Q("deco-bottom");
            _selection = root.Q("deco-selection");
            _friends = root.Q("friends");
            _friendsSheet = root.Q("friends-sheet");
            _decoCount = root.Q<Label>("deco-count");
            _selName = root.Q<Label>("sel-name");
            _selHint = root.Q<Label>("sel-hint");
            _invEmpty = root.Q<Label>("inv-empty");
            _toast = root.Q<Label>("toast");
            _invScroll = root.Q<ScrollView>("inv-scroll");
            _friendList = root.Q<ScrollView>("friend-list");

            SetIcon("nav-shop-icon", shopIcon);
            SetIcon("nav-decorate-icon", decorateIcon);
            SetIcon("nav-album-icon", albumIcon);
            SetIcon("nav-friends-icon", friendsIcon);

            root.Q<Button>("nav-decorate").clicked += OpenDecorate;
            root.Q<Button>("nav-friends").clicked += OpenFriends;
            root.Q<Button>("deco-done").clicked += CompleteDecorate;
            root.Q<Button>("deco-cancel").clicked += CancelDecorate;
            root.Q<Button>("sel-store").clicked += StoreSelected;
            root.Q<Button>("friends-close").clicked += CloseFriends;
            // 시트 바깥(어두운 곳)을 누르면 닫기
            _friends.RegisterCallback<PointerDownEvent>(e => { if (e.target == _friends) CloseFriends(); });

            _appliedScreen = Vector2.zero;   // 다음 Update에서 안전 영역 다시 적용
            var rig = Camera.main ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig) rig.bottomCover = DecorateSheetFraction;

            RefreshDecorate();

            // 진입 페이드: 첫 레이아웃 뒤에 투명으로 전환
            var fade = root.Q("scene-fade");
            if (fade != null && Application.isPlaying)
                fade.schedule.Execute(() => fade.AddToClassList("scene-fade--out")).StartingIn(60);
            else fade?.AddToClassList("scene-fade--out");
        }

        /// <summary>꾸미기 하단 시트가 화면 아래에서 가리는 비율 (0..1). 카메라가 바닥을 시트 위로 올릴 때 쓴다.</summary>
        public float DecorateSheetFraction()
        {
            if (_decoBottom == null || Root == null || Root.layout.height <= 0f) return 0f;
            float h = _decoBottom.layout.height;
            return float.IsNaN(h) ? 0f : h / Root.layout.height;
        }

        // 노치·홈 인디케이터를 피하도록 화면 가장자리 UI를 안전 영역만큼 띄운다 (값은 Home.uss의 기본 여백과 맞춤)
        void ApplySafeArea()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (Root == null || Root.layout.height <= 0f || float.IsNaN(Root.layout.height)) return;
            if (screen == _appliedScreen && safe == _appliedSafeArea) return;
            _appliedScreen = screen; _appliedSafeArea = safe;

            float k = Root.layout.height / Mathf.Max(1f, screen.y);   // 화면 px → 패널 단위
            float top = (screen.y - safe.yMax) * k;
            float bottom = safe.yMin * k;
            const float sp4 = 32f, sp5 = 48f;
            _nav.style.bottom = sp4 + bottom;
            _decoTop.style.top = sp5 + top;
            _decoBottom.style.paddingBottom = sp4 + bottom;
            _friendsSheet.style.paddingBottom = sp4 + bottom;
            _friends.style.paddingTop = top;
            _toast.style.top = 260f + top;
        }

        void SetIcon(string name, Sprite s)
        {
            var el = Root.Q(name);
            if (el != null && s) el.style.backgroundImage = new StyleBackground(s);
        }

        void Update()
        {
            ApplySafeArea();
            if (_toast != null && _toastUntil > 0f && Time.unscaledTime > _toastUntil)
            {
                _toastUntil = 0f;
                _toast.RemoveFromClassList("toast--on");
            }
            if (FriendsOpen && Time.unscaledTime > _friendsRefresh)
            {
                _friendsRefresh = Time.unscaledTime + 0.5f;
                RefreshFriends();
            }
        }

        // ---------- 꾸미기 ----------

        public void OpenDecorate()
        {
            if (DecorateMode.I == null) return;
            CloseFriends();
            UISound?.Invoke("open");
            DecorateMode.I.Enter();
        }

        public void CompleteDecorate()
        {
            UISound?.Invoke("place");
            DecorateMode.I.Complete();
        }

        public void CancelDecorate()
        {
            UISound?.Invoke("close");
            DecorateMode.I.Cancel();
        }

        public void StoreSelected()
        {
            UISound?.Invoke("store");
            DecorateMode.I.StoreSelected();
        }

        public void PlaceFromInventory(FurnitureData d)
        {
            if (DecorateMode.I.PlaceFromInventory(d)) UISound?.Invoke("place");
        }

        void RefreshDecorate()
        {
            if (Root == null || DecorateMode.I == null) return;
            var dm = DecorateMode.I;
            bool on = dm.Active;
            _decorate.EnableInClassList("hidden", !on);
            _nav.EnableInClassList("hidden", on);
            if (!on) return;

            int placed = dm.PlacedCount, max = FurnitureManager.I.maxPlaced;
            _decoCount.text = $"가구 {placed}/{max}";
            _decoCount.EnableInClassList("deco-count--full", placed >= max);

            var sel = dm.Selected;
            _selection.EnableInClassList("invisible", sel == null);   // 자리는 남겨 시트 높이가 변하지 않게 (끄는 중 카메라가 움직이지 않도록)
            if (sel)
            {
                _selName.text = sel.data.displayName;
                bool bad = dm.SelectedProblem != null;
                _selHint.text = bad ? dm.SelectedProblem : "끌어서 옮기거나, 보관할 수 있어요";
                _selHint.EnableInClassList("sel-hint--bad", bad);
            }

            _invScroll.Clear();
            var items = Inventory.I.Items;
            _invEmpty.EnableInClassList("hidden", items.Count > 0);
            _invScroll.EnableInClassList("hidden", items.Count == 0);
            foreach (var e in items)
            {
                var data = e.data;
                var card = new Button(() => PlaceFromInventory(data));
                card.AddToClassList("inv-item");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("inv-icon");
                if (data.sprite) icon.style.backgroundImage = new StyleBackground(data.sprite);
                var name = new Label(data.displayName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("inv-name");
                var count = new Label($"×{e.count}") { pickingMode = PickingMode.Ignore };
                count.AddToClassList("inv-count");
                card.Add(icon); card.Add(name); card.Add(count);
                card.SetEnabled(placed < max);
                _invScroll.Add(card);
            }
        }

        void OnDecorateMessage(string msg)
        {
            UISound?.Invoke("error");
            ShowToast(msg);
        }

        // ---------- 친구 화면 ----------

        public void OpenFriends()
        {
            if (Root == null) return;
            UISound?.Invoke("open");
            FriendsOpen = true;
            RefreshFriends();
            _friends.RemoveFromClassList("hidden");
            // 다음 프레임에 시트를 올려 전환 애니메이션이 보이게
            _friendsSheet.schedule.Execute(() => _friendsSheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseFriends()
        {
            if (Root == null || !FriendsOpen) return;
            UISound?.Invoke("close");
            FriendsOpen = false;
            _friendsSheet.AddToClassList("sheet--closed");
            _friends.schedule.Execute(() => { if (!FriendsOpen) _friends.AddToClassList("hidden"); }).StartingIn(220);
        }

        void RefreshFriends()
        {
            _friendList.Clear();
            foreach (var c in CharacterController2D.All) _friendList.Add(BuildFriendCard(c));
        }

        VisualElement BuildFriendCard(CharacterController2D c)
        {
            var cfg = c.config;
            string key = cfg.id.ToLowerInvariant();
            var card = new VisualElement();
            card.AddToClassList("friend-card");
            card.AddToClassList($"friend-card--{key}");

            var portrait = new VisualElement();   // 원형 초상화는 USS의 friend-card--{id}에서 지정
            portrait.AddToClassList("friend-portrait");
            card.Add(portrait);

            var body = new VisualElement();
            body.AddToClassList("friend-body");
            card.Add(body);

            var nameRow = new VisualElement();
            nameRow.AddToClassList("friend-name-row");
            var name = new Label(cfg.displayName);
            name.AddToClassList("friend-name"); name.AddToClassList($"friend-name--{key}"); name.AddToClassList("bold");
            var now = new Label(NowText(c));
            now.AddToClassList("friend-now");
            nameRow.Add(name); nameRow.Add(now);
            body.Add(nameRow);

            if (!string.IsNullOrEmpty(cfg.personality))
            {
                var p = new Label(cfg.personality);
                p.AddToClassList("friend-personality");
                body.Add(p);
            }

            body.Add(HeartsRow("행복도", c.Happiness / 100f));

            var fav = FavoriteFurniture(cfg);
            bool favKnown = fav && c.State.HasUsed(fav.id);
            body.Add(Row("좋아하는 가구", favKnown ? fav.displayName : "???", !favKnown));
            body.Add(Row("좋아하는 때", c.State.preferredPeriodRevealed ? PeriodNames[(int)cfg.preferredPeriod] : "???", !c.State.preferredPeriodRevealed));
            body.Add(Row("발견한 행동", $"{c.State.discovered.Count} / {TotalBehaviors(cfg)}", false));
            return card;
        }

        static string NowText(CharacterController2D c) => c.CurrentPlan.kind switch
        {
            PlanKind.Behavior when c.CurrentPlan.behavior => c.CurrentPlan.behavior.displayName + (c.CurrentPhase == CharacterController2D.Phase.Moving ? " 하러 가는 중" : " 중"),
            PlanKind.Walk => "산책 중",
            _ => "쉬는 중",
        };

        VisualElement Row(string k, string v, bool hidden)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-row");
            var kl = new Label(k); kl.AddToClassList("friend-key");
            var vl = new Label(v); vl.AddToClassList("friend-val");
            if (hidden) vl.AddToClassList("friend-val--hidden");
            row.Add(kl); row.Add(vl);
            return row;
        }

        /// <summary>0..1 값을 하트 5개(반 칸 단위)로 표시.</summary>
        VisualElement HeartsRow(string k, float t)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-row");
            var kl = new Label(k); kl.AddToClassList("friend-key");
            var hearts = new VisualElement(); hearts.AddToClassList("hearts");
            int halves = Mathf.RoundToInt(Mathf.Clamp01(t) * 10f);
            for (int i = 0; i < 5; i++)
            {
                var h = new VisualElement(); h.AddToClassList("heart");
                int left = halves - i * 2;
                h.AddToClassList(left >= 2 ? "heart--full" : left == 1 ? "heart--half" : "heart--empty");
                hearts.Add(h);
            }
            row.Add(kl); row.Add(hearts);
            return row;
        }

        /// <summary>이 친구가 가장 좋아하는 가구: 광고하는 행동의 성격 가중치가 가장 높은 가구.</summary>
        public FurnitureData FavoriteFurniture(CharacterConfig cfg)
        {
            FurnitureData best = null; float bestW = float.MinValue;
            if (catalog == null) return null;
            foreach (var f in catalog)
            {
                if (!f || f.advertisements == null) continue;
                foreach (var b in f.advertisements)
                {
                    if (!b || b.characterId != cfg.id) continue;
                    float w = cfg.GetWeight(b.category);
                    if (w > bestW) { bestW = w; best = f; }
                }
            }
            return best;
        }

        int TotalBehaviors(CharacterConfig cfg)
        {
            var ids = new HashSet<string>();
            if (cfg.freeBehaviors != null) foreach (var b in cfg.freeBehaviors) if (b) ids.Add(b.id);
            if (catalog != null)
                foreach (var f in catalog)
                    if (f && f.advertisements != null)
                        foreach (var b in f.advertisements) if (b && b.characterId == cfg.id) ids.Add(b.id);
            return ids.Count;
        }

        // ---------- 공통 ----------

        public void ShowToast(string msg, float seconds = 2.2f)
        {
            if (_toast == null) return;
            _toast.text = msg;
            _toast.AddToClassList("toast--on");
            _toastUntil = Time.unscaledTime + seconds;
        }

        /// <summary>화면 좌표(Input System, 왼쪽 아래 원점)가 UI 패널 위인지.</summary>
        public bool IsPointerOverUI(Vector2 screen)
        {
            var panel = Root?.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            for (var e = panel.Pick(p); e != null; e = e.parent)
                if (e.ClassListContains("ui-blocker") && e.resolvedStyle.display != DisplayStyle.None) return true;
            return false;
        }
    }
}
