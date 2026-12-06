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
    public partial class HomeUIController : MonoBehaviour
    {
        [Tooltip("친구 화면의 '선호 가구' 계산에 쓰는 전체 가구 목록")]
        public FurnitureData[] catalog;

        [Header("탐색 아이콘")]
        public Sprite shopIcon;
        public Sprite decorateIcon;
        public Sprite albumIcon;
        public Sprite friendsIcon;
        [Tooltip("상점 가격·지갑 표시 아이콘")]
        public Sprite sandIcon;
        [Tooltip("상점 '선물' 탭 목록")]
        public GiftData[] gifts;
        public Sprite giftIcon;

        /// <summary>효과음 연결 지점: "click", "open", "close", "place", "store", "error", "affection_up".</summary>
        public event Action<string> UISound;

        public VisualElement Root { get; private set; }
        public bool FriendsOpen { get; private set; }
        public bool ShopOpen { get; private set; }
        public bool GiftPickerOpen { get; private set; }
        public enum ShopTab { Furniture, Set, Gift }
        public ShopTab CurrentShopTab { get; private set; }
        CharacterController2D _giftTarget;
        VisualElement _giftPicker, _giftSheet, _giftEmpty;
        ScrollView _giftList;

        PanelRenderer _renderer;
        int _version = -1;

        VisualElement _nav, _decorate, _decoTop, _decoBottom, _selection, _friends, _friendsSheet, _shop, _shopSheet;
        ScrollView _shopList;
        Label _shopWallet;
        Rect _appliedSafeArea;
        Vector2 _appliedScreen;
        Label _decoCount, _selName, _selHint, _invEmpty, _toast;
        ScrollView _invScroll, _friendList;
        float _toastUntil, _friendsRefresh, _lastPointerActivity = -1f;
        ScrollView _themeScroll;
        VisualElement _offline, _offlineCard, _offlineRows, _decoRoomFill;
        Label _offlineAway, _offlineAmount, _offlineTip, _decoRoom, _decoRoomNext;
        public bool OfflineOpen { get; private set; }
        float _roomRefresh;
        (int added, float away)? _deferredDustToast;

        public enum DecoTab { Furniture, Wall, Floor, Window }
        public DecoTab CurrentDecoTab { get; private set; }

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
            if (CharacterTouch.I) CharacterTouch.I.IsPointerOverUI = IsPointerOverUI;
            AffectionSystem.StageUp -= OnAffectionStageUp;
            AffectionSystem.StageUp += OnAffectionStageUp;
            FriendBonds.StageUp -= OnBondStageUp;
            FriendBonds.StageUp += OnBondStageUp;
            DustManager.Accumulated -= OnDustAccumulated;
            DustManager.Accumulated += OnDustAccumulated;
            DustManager.AllCleared -= OnDustAllClearedToast;
            DustManager.AllCleared += OnDustAllClearedToast;
            RoomScore.GradeChanged -= OnRoomGradeChanged;
            RoomScore.GradeChanged += OnRoomGradeChanged;
            OfflineReward.Ready -= OnOfflineReady;
            OfflineReward.Ready += OnOfflineReady;
            HookAlbum(true);
            HookDaily(true);
            HookSets(true);
            if (Inventory.I)
            {
                Inventory.I.Changed -= RefreshDecorate;
                Inventory.I.Changed += RefreshDecorate;
            }
        }

        void Unhook()
        {
            AffectionSystem.StageUp -= OnAffectionStageUp;
            FriendBonds.StageUp -= OnBondStageUp;
            DustManager.Accumulated -= OnDustAccumulated;
            DustManager.AllCleared -= OnDustAllClearedToast;
            RoomScore.GradeChanged -= OnRoomGradeChanged;
            OfflineReward.Ready -= OnOfflineReady;
            HookAlbum(false);
            HookDaily(false);
            HookSets(false);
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
            _themeScroll = root.Q<ScrollView>("theme-scroll");
            _offline = root.Q("offline");
            _offlineCard = root.Q("offline-card");
            _offlineRows = root.Q("offline-rows");
            _offlineAway = root.Q<Label>("offline-away");
            _offlineAmount = root.Q<Label>("offline-amount");
            _offlineTip = root.Q<Label>("offline-tip");
            root.Q<Button>("offline-claim").clicked += ClaimOffline;
            var offIc = root.Q("offline-icon");
            if (offIc != null && sandIcon) offIc.style.backgroundImage = new StyleBackground(sandIcon);
            _decoRoom = root.Q<Label>("deco-room");
            _decoRoomNext = root.Q<Label>("deco-room-next");
            _decoRoomFill = root.Q("deco-room-fill");
            root.Q<Button>("tab-furniture").clicked += () => SetDecoTab(DecoTab.Furniture);
            root.Q<Button>("tab-wall").clicked += () => SetDecoTab(DecoTab.Wall);
            root.Q<Button>("tab-floor").clicked += () => SetDecoTab(DecoTab.Floor);
            root.Q<Button>("tab-window").clicked += () => SetDecoTab(DecoTab.Window);
            BindTime(root);
            root.Q<Button>("sel-flip").clicked += FlipSelected;
            _shop = root.Q("shop");
            _shopSheet = root.Q("shop-sheet");
            _shopList = root.Q<ScrollView>("shop-list");
            _shopWallet = root.Q<Label>("shop-wallet-value");
            SetIcon("shop-wallet-icon", sandIcon);
            _giftPicker = root.Q("gift-picker");
            _giftSheet = root.Q("gift-sheet");
            _giftList = root.Q<ScrollView>("gift-list");
            _giftEmpty = root.Q("gift-empty");
            root.Q<Button>("gift-close").clicked += CloseGiftPicker;
            root.Q<Button>("gift-go-shop").clicked += () => { CloseGiftPicker(); OpenShop(ShopTab.Gift); };
            _giftPicker.RegisterCallback<PointerDownEvent>(e => { if (e.target == _giftPicker) CloseGiftPicker(); });
            root.Q<Button>("tab-shop-furniture").clicked += () => SetShopTab(ShopTab.Furniture);
            root.Q<Button>("tab-shop-gift").clicked += () => SetShopTab(ShopTab.Gift);
            root.Q<Button>("tab-shop-set").clicked += () => SetShopTab(ShopTab.Set);

            SetIcon("nav-shop-icon", shopIcon);
            SetIcon("nav-decorate-icon", decorateIcon);
            SetIcon("nav-album-icon", albumIcon);
            SetIcon("nav-friends-icon", friendsIcon);

            root.Q<Button>("nav-decorate").clicked += OpenDecorate;
            root.Q<Button>("nav-friends").clicked += OpenFriends;
            root.Q<Button>("nav-shop").clicked += () => OpenShop();
            root.Q<Button>("shop-close").clicked += CloseShop;
            _shop.RegisterCallback<PointerDownEvent>(e => { if (e.target == _shop) CloseShop(); });
            root.Q<Button>("deco-done").clicked += CompleteDecorate;
            root.Q<Button>("deco-cancel").clicked += CancelDecorate;
            root.Q<Button>("sel-store").clicked += StoreSelected;
            root.Q<Button>("friends-close").clicked += CloseFriends;
            BindAlbum(root);
            BindSettings(root);
            BindDaily(root);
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
            _toast.style.top = 500f + top;
            if (_albumSheet != null) { _albumSheet.style.paddingBottom = sp4 + bottom; _album.style.paddingTop = top; }
            if (_settingsSheet != null) { _settingsSheet.style.paddingBottom = sp4 + bottom; _settings.style.paddingTop = top; }
            if (_hudSettings != null) { _hudSettings.style.top = sp5 + top; _hudSettings.style.right = sp4 + (screen.x - safe.xMax) * k; }
            if (_hudDaily != null) { _hudDaily.style.top = sp5 + 116f + top; _hudDaily.style.right = sp4 + (screen.x - safe.xMax) * k; }
            if (_dailySheet != null) { _dailySheet.style.paddingBottom = sp4 + bottom; _daily.style.paddingTop = top; }   // 상단 HUD(모래알·먼지·방 등급·버프) 아래
        }

        void SetIcon(string name, Sprite s)
        {
            var el = Root.Q(name);
            if (el != null && s) el.style.backgroundImage = new StyleBackground(s);
        }

        void Update()
        {
            ApplySafeArea();
            UpdateAlbum();
            UpdateDaily();
            UpdateBack();
            UpdateTime();
            if (_toast != null && _toastUntil > 0f && Time.unscaledTime > _toastUntil)
            {
                _toastUntil = 0f;
                _toast.RemoveFromClassList("toast--on");
            }
            if (ShopOpen && _shopWallet != null)
            {
                int sand = Wallet.I ? Wallet.I.Sand : 0;
                string s = sand.ToString("N0");
                if (_shopWallet.text != s) RefreshShop();   // 쌓이는 동안 살 수 있는 가구가 바뀐다
            }
            // 누르고 있는 동안은 다시 그리지 않는다 (카드 버튼 클릭이 끊기지 않게)
            // 떼는 이벤트는 이 Update 뒤에 UI로 전달되므로, 누름·뗌 직후 잠깐도 기다린다
            var ptr = UnityEngine.InputSystem.Pointer.current;
            if (ptr != null && (ptr.press.isPressed || ptr.press.wasReleasedThisFrame)) _lastPointerActivity = Time.unscaledTime;
            bool pressing = Time.unscaledTime - _lastPointerActivity < 0.35f;
            if (DecorateMode.I && DecorateMode.I.Active && Time.unscaledTime > _roomRefresh)
            {
                _roomRefresh = Time.unscaledTime + 0.25f;
                RefreshRoomScore();
            }
            if (FriendsOpen && !pressing && Time.unscaledTime > _friendsRefresh)
            {
                _friendsRefresh = Time.unscaledTime + 0.5f;
                RefreshFriends();
            }
        }

        // ---------- 꾸미기 ----------

        public void OpenDecorate()
        {
            if (DecorateMode.I == null) return;
            CloseSettings();
            CloseDaily();
            CloseAlbum();
            CloseFriends();
            CloseShop();
            CurrentDecoTab = DecoTab.Furniture;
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

        public void FlipSelected()
        {
            if (DecorateMode.I && DecorateMode.I.FlipSelected()) UISound?.Invoke("place");
        }

        public void SetDecoTab(DecoTab tab)
        {
            if (CurrentDecoTab != tab) UISound?.Invoke("click");
            CurrentDecoTab = tab;
            RefreshDecorate();
        }

        public void ChooseTheme(DecoTab tab, int index)
        {
            if (!RoomTheme.I) return;
            if (tab == DecoTab.Wall) RoomTheme.I.SetWall(index);
            else if (tab == DecoTab.Window) RoomTheme.I.SetWindow(index);
            else RoomTheme.I.SetFloor(index);
            UISound?.Invoke("place");
            RefreshDecorate();
        }

        void RefreshThemes()
        {
            float x = _themeScroll.scrollOffset.x;
            _themeScroll.Clear();
            var theme = RoomTheme.I;
            if (!theme) return;
            bool wall = CurrentDecoTab == DecoTab.Wall, window = CurrentDecoTab == DecoTab.Window;
            RoomTheme.Option[] options = window ? theme.windows : wall ? theme.walls : theme.floors;
            int current = window ? theme.WindowIndex : wall ? theme.WallIndex : theme.FloorIndex;
            string kind = window ? "window" : wall ? "wall" : "floor";
            if (options == null) return;
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var o = options[i];
                var tab = CurrentDecoTab;
                var card = new Button(() => ChooseTheme(tab, index)) { name = $"theme-{kind}-{i}" };
                card.AddToClassList("inv-item");
                card.AddToClassList("theme-item");
                card.EnableInClassList("theme-item--on", i == current);
                var sw = new VisualElement { pickingMode = PickingMode.Ignore };
                sw.AddToClassList("theme-swatch");
                if (o is RoomTheme.WindowOption wo)
                {
                    // 창문: 지금 시간대의 바깥 풍경 위에 창틀
                    sw.AddToClassList("theme-swatch--window");
                    var glass = DayCycle.GlassFor(wo, DayCycle.I ? DayCycle.I.Phase : DayPhase.Midday);
                    if (glass) sw.style.backgroundImage = new StyleBackground(glass);
                    var fr = new VisualElement { pickingMode = PickingMode.Ignore };
                    fr.AddToClassList("theme-window-frame");
                    if (wo.tile) fr.style.backgroundImage = new StyleBackground(wo.tile);
                    sw.Add(fr);
                }
                else
                {
                    var pic = o.preview ? o.preview : o.tile;
                    if (pic) sw.style.backgroundImage = new StyleBackground(pic);
                }
                var name = new Label(TwoLines(o.displayName)) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("inv-name");
                card.Add(sw); card.Add(name);
                _themeScroll.Add(card);
            }
            _themeScroll.schedule.Execute(() => _themeScroll.scrollOffset = new Vector2(x, 0f));
        }

        /// <summary>긴 이름은 가운데에 가까운 띄어쓰기에서 두 줄로 (한글은 글자 단위로 끊기므로 직접 나눈다).</summary>
        static string TwoLines(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= 7) return text;
            int mid = text.Length / 2, best = -1;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) <= Mathf.Abs(best - mid))) best = i;
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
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
            _hudSettings?.EnableInClassList("hidden", on);
            _hudDaily?.EnableInClassList("hidden", on);
            if (!on) return;

            int placed = dm.PlacedCount, max = FurnitureManager.I.maxPlaced, wall = dm.WallCount;
            _decoCount.text = wall > 0 ? $"가구 {placed}/{max} · 벽 {wall}/{FurnitureManager.I.maxWall}" : $"가구 {placed}/{max}";
            _decoCount.EnableInClassList("deco-count--full", placed >= max);
            RefreshRoomScore();

            var sel = dm.Selected;
            _selection.EnableInClassList("invisible", sel == null);   // 자리는 남겨 시트 높이가 변하지 않게 (끄는 중 카메라가 움직이지 않도록)
            if (sel)
            {
                _selName.text = sel.data.displayName;
                bool bad = dm.SelectedProblem != null;
                _selHint.text = bad ? dm.SelectedProblem : FurnitureInfo(sel.data, true);
                _selHint.EnableInClassList("sel-hint--bad", bad);
            }

            Root.Q("tab-furniture").EnableInClassList("deco-tab--on", CurrentDecoTab == DecoTab.Furniture);
            Root.Q("tab-wall").EnableInClassList("deco-tab--on", CurrentDecoTab == DecoTab.Wall);
            Root.Q("tab-floor").EnableInClassList("deco-tab--on", CurrentDecoTab == DecoTab.Floor);
            Root.Q("tab-window").EnableInClassList("deco-tab--on", CurrentDecoTab == DecoTab.Window);
            bool furnitureTab = CurrentDecoTab == DecoTab.Furniture;
            _themeScroll.EnableInClassList("hidden", furnitureTab);
            if (!furnitureTab)
            {
                _invScroll.AddToClassList("hidden");
                _invEmpty.AddToClassList("hidden");
                RefreshThemes();
                return;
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
            CloseSettings();
            CloseDaily();
            CloseAlbum();
            CloseShop();
            CloseGiftPicker();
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

        // ---------- 상점 ----------

        public void OpenShop() => OpenShop(ShopTab.Furniture);

        public void OpenShop(ShopTab tab)
        {
            if (Root == null) return;
            CloseSettings();
            CloseDaily();
            CloseAlbum();
            CloseFriends();
            CloseGiftPicker();
            CurrentShopTab = tab;
            UISound?.Invoke("open");
            ShopOpen = true;
            RefreshShop();
            _shop.RemoveFromClassList("hidden");
            _shopSheet.schedule.Execute(() => _shopSheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseShop()
        {
            if (Root == null || !ShopOpen) return;
            UISound?.Invoke("close");
            ShopOpen = false;
            _shopSheet.AddToClassList("sheet--closed");
            _shop.schedule.Execute(() => { if (!ShopOpen) _shop.AddToClassList("hidden"); }).StartingIn(220);
        }

        /// <summary>가지고 있는 수 = 보관함 + 방에 놓인 것.</summary>
        public static int OwnedCount(FurnitureData d)
        {
            int n = Inventory.I ? Inventory.I.Count(d) : 0;
            if (FurnitureManager.I)
                foreach (var f in FurnitureManager.I.Placed) if (f && f.data == d) n++;
            return n;
        }

        /// <summary>가구를 산다: 모래알을 쓰고 보관함에 넣는다. 모자라면 false.</summary>
        public bool Buy(FurnitureData d)
        {
            if (!d || !Wallet.I || !Inventory.I) return false;
            if (!Wallet.I.TryBuy(d))
            {
                UISound?.Invoke("error");
                ShowToast(d.starPrice > 0
                    ? $"별이 {d.starPrice - Wallet.I.Stars:N0}개 모자라요. 출석 도장과 오늘의 부탁으로 모아요"
                    : $"모래알이 {d.price - Wallet.I.Sand:N0}개 모자라요");
                return false;
            }
            Inventory.I.Add(d);
            UISound?.Invoke("buy");
            ShowToast($"{d.displayName}{EulReul(d.displayName)} 샀어요! 꾸미기에서 놓아 보세요");
            RefreshShop();
            return true;
        }

        public void SetShopTab(ShopTab tab)
        {
            if (CurrentShopTab != tab) UISound?.Invoke("click");
            CurrentShopTab = tab;
            _shopList.scrollOffset = Vector2.zero;
            RefreshShop();
        }

        /// <summary>선물을 산다: 모래알을 쓰고 선물 가방에 넣는다.</summary>
        public bool BuyGift(GiftData g)
        {
            if (!g || !Wallet.I || !GiftBag.I) return false;
            if (!Wallet.I.TrySpend(g.price, "gift:" + g.id))
            {
                UISound?.Invoke("error");
                ShowToast($"모래알이 {g.price - Wallet.I.Sand:N0}개 모자라요");
                return false;
            }
            GiftBag.I.Add(g);
            UISound?.Invoke("buy");
            ShowToast($"{g.displayName}{EulReul(g.displayName)} 샀어요! 친구 화면에서 선물해 보세요");
            RefreshShop();
            return true;
        }

        /// <summary>반응을 보고 알게 된, 이 선물을 좋아하는 친구들 이름.</summary>
        static string KnownLikers(GiftData g)
        {
            var names = new List<string>();
            foreach (var c in CharacterController2D.All)
                if (c.State.knownGiftTastes.Contains(g.id)) names.Add(c.config.displayName);
            return names.Count > 0 ? "♥ " + string.Join(", ", names) : null;
        }

        void RefreshGiftShop(int sand)
        {
            if (gifts == null) return;
            var items = new List<GiftData>(gifts);
            items.RemoveAll(g => !g);
            items.Sort((a, b) => a.price.CompareTo(b.price));
            foreach (var g in items)
            {
                var data = g;
                var card = new VisualElement();
                card.AddToClassList("shop-item");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("gift-icon");
                if (g.icon) icon.style.backgroundImage = new StyleBackground(g.icon);
                var name = new Label(g.displayName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("shop-name"); name.AddToClassList("bold");
                card.Add(icon); card.Add(name);
                if (!string.IsNullOrEmpty(g.description))
                {
                    var d = new Label(g.description) { pickingMode = PickingMode.Ignore };
                    d.AddToClassList("shop-desc");
                    card.Add(d);
                }
                string likers = KnownLikers(g);
                if (likers != null)
                {
                    var lk = new Label(likers) { pickingMode = PickingMode.Ignore };
                    lk.AddToClassList("shop-likes");
                    card.Add(lk);
                }
                int owned = GiftBag.I ? GiftBag.I.Count(g) : 0;
                if (owned > 0)
                {
                    var o = new Label($"가방 {owned}") { pickingMode = PickingMode.Ignore };
                    o.AddToClassList("shop-owned");
                    card.Add(o);
                }
                var buy = new Button(() => BuyGift(data)) { name = "buy-gift-" + g.id };
                buy.AddToClassList("shop-buy");
                buy.EnableInClassList("shop-buy--poor", sand < g.price);
                var bi = new VisualElement { pickingMode = PickingMode.Ignore };
                bi.AddToClassList("shop-buy-icon");
                if (sandIcon) bi.style.backgroundImage = new StyleBackground(sandIcon);
                var price = new Label(g.price.ToString("N0")) { pickingMode = PickingMode.Ignore };
                price.AddToClassList("shop-buy-price"); price.AddToClassList("bold");
                buy.Add(bi); buy.Add(price);
                card.Add(buy);
                _shopList.Add(card);
            }
        }

        void RefreshShop()
        {
            if (_shopList == null) return;
            _shopWallet.text = (Wallet.I ? Wallet.I.Sand : 0).ToString("N0");
            float y = _shopList.scrollOffset.y;
            _shopList.Clear();
            Root.Q("tab-shop-furniture").EnableInClassList("deco-tab--on", CurrentShopTab == ShopTab.Furniture);
            Root.Q("tab-shop-gift").EnableInClassList("deco-tab--on", CurrentShopTab == ShopTab.Gift);
            Root.Q("tab-shop-set").EnableInClassList("deco-tab--on", CurrentShopTab == ShopTab.Set);
            Root.Q<Label>("shop-hint").text = CurrentShopTab switch
            {
                ShopTab.Gift => "산 선물은 가방에 담겨요. 친구 화면에서 건네 보세요.",
                ShopTab.Set => "같은 세트 가구를 3개 이상 놓으면 방 점수가 더 올라요. 어울리는 벽지·바닥은 꾸미기에서 골라요.",
                _ => "산 가구는 보관함으로 가요. 꾸미기에서 방에 놓아 보세요.",
            };
            if (CurrentShopTab == ShopTab.Gift)
            {
                RefreshGiftShop(Wallet.I ? Wallet.I.Sand : 0);
                _shopList.schedule.Execute(() => _shopList.scrollOffset = new Vector2(0f, y));
                return;
            }
            if (CurrentShopTab == ShopTab.Set)
            {
                RefreshSetShop();
                _shopList.schedule.Execute(() => _shopList.scrollOffset = new Vector2(0f, y));
                return;
            }
            if (catalog == null) return;
            var items = new List<FurnitureData>(catalog);
            items.RemoveAll(f => !f || f.set);   // 세트 가구는 '세트' 탭에서
            items.Sort((a, b) => a.price != b.price ? a.price.CompareTo(b.price) : string.CompareOrdinal(a.id, b.id));
            foreach (var d in items) _shopList.Add(FurnitureCard(d));
            _shopList.schedule.Execute(() => _shopList.scrollOffset = new Vector2(0f, y));
        }

        /// <summary>상점 가구 카드 하나 (그림 · 이름 · 점수 · 좋아하는 친구 · 보유 · 사기 버튼).</summary>
        VisualElement FurnitureCard(FurnitureData d)
        {
            {
                var data = d;
                var card = new VisualElement();
                card.AddToClassList("shop-item");
                card.EnableInClassList("shop-item--premium", d.tier == FurnitureTier.Premium);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("shop-icon");
                if (d.sprite) icon.style.backgroundImage = new StyleBackground(d.sprite);
                var name = new Label(d.displayName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("shop-name");
                name.AddToClassList("bold");
                card.Add(icon); card.Add(name);
                var meta = new Label(FurnitureInfo(d, false)) { pickingMode = PickingMode.Ignore };
                meta.AddToClassList("shop-meta");
                card.Add(meta);
                string fans = FansText(d);
                if (fans != null)
                {
                    var fl = new Label("♥ " + fans) { pickingMode = PickingMode.Ignore };
                    fl.AddToClassList("shop-fans");
                    card.Add(fl);
                }

                int owned = OwnedCount(d);
                if (owned > 0)
                {
                    var o = new Label($"보유 {owned}") { pickingMode = PickingMode.Ignore };
                    o.AddToClassList("shop-owned");
                    card.Add(o);
                }
                if (d.tier == FurnitureTier.Premium)
                {
                    var t = new Label("고급") { pickingMode = PickingMode.Ignore };
                    t.AddToClassList("shop-tag");
                    card.Add(t);
                }

                var buy = new Button(() => Buy(data)) { name = "buy-" + d.id };
                buy.AddToClassList("shop-buy");
                bool star = d.starPrice > 0;
                buy.EnableInClassList("shop-buy--star", star);
                buy.EnableInClassList("shop-buy--poor", !Wallet.I || !Wallet.I.CanAfford(d));
                var bi = new VisualElement { pickingMode = PickingMode.Ignore };
                bi.AddToClassList("shop-buy-icon");
                if (star) bi.AddToClassList("shop-buy-icon--star");
                else if (sandIcon) bi.style.backgroundImage = new StyleBackground(sandIcon);
                var price = new Label((star ? d.starPrice : d.price).ToString("N0")) { pickingMode = PickingMode.Ignore };
                price.AddToClassList("shop-buy-price");
                price.AddToClassList("bold");
                buy.Add(bi); buy.Add(price);
                card.Add(buy);
                return card;
            }
        }

        /// <summary>받침 있는 말 뒤에는 '을', 없으면 '를'.</summary>
        static string EulReul(string word)
        {
            if (string.IsNullOrEmpty(word)) return "를";
            char last = word[word.Length - 1];
            if (last < 0xAC00 || last > 0xD7A3) return "를";
            return (last - 0xAC00) % 28 != 0 ? "을" : "를";
        }

        // ---------- 선물하기 ----------

        public void OpenGiftPicker(CharacterController2D c)
        {
            if (Root == null || !c) return;
            UISound?.Invoke("open");
            _giftTarget = c;
            GiftPickerOpen = true;
            Root.Q<Label>("gift-title").text = $"{c.config.displayName}에게 선물";
            RefreshGiftPicker();
            _giftPicker.RemoveFromClassList("hidden");
            _giftSheet.schedule.Execute(() => _giftSheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseGiftPicker()
        {
            if (Root == null || !GiftPickerOpen) return;
            GiftPickerOpen = false;
            _giftSheet.AddToClassList("sheet--closed");
            _giftPicker.schedule.Execute(() => { if (!GiftPickerOpen) _giftPicker.AddToClassList("hidden"); }).StartingIn(220);
        }

        void RefreshGiftPicker()
        {
            _giftList.Clear();
            var bag = GiftBag.I;
            bool empty = !bag || bag.Total == 0;
            _giftEmpty.EnableInClassList("hidden", !empty);
            _giftList.EnableInClassList("hidden", empty);
            if (empty || !_giftTarget) return;
            foreach (var e in bag.Items)
            {
                var g = e.gift;
                var card = new Button(() => GiveGift(_giftTarget, g)) { name = "give-" + g.id };
                card.AddToClassList("shop-item");
                card.AddToClassList("gift-item");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("gift-icon");
                if (g.icon) icon.style.backgroundImage = new StyleBackground(g.icon);
                var name = new Label(g.displayName) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("shop-name"); name.AddToClassList("bold");
                var cnt = new Label($"×{e.count}") { pickingMode = PickingMode.Ignore };
                cnt.AddToClassList("shop-owned");
                card.Add(icon); card.Add(name); card.Add(cnt);
                // 반응을 본 적이 있으면 취향을 알려 준다
                if (_giftTarget.State.knownGiftTastes.Contains(g.id))
                {
                    var lv = _giftTarget.config.GetGiftLevel(g);
                    var t = new Label(lv == GiftLevel.Loved ? "아주 좋아해요" : "좋아해요") { pickingMode = PickingMode.Ignore };
                    t.AddToClassList("gift-taste");
                    t.EnableInClassList("gift-taste--loved", lv == GiftLevel.Loved);
                    card.Add(t);
                }
                _giftList.Add(card);
            }
        }

        /// <summary>선물을 건넨다. 화면을 닫고 방에서 반응을 보여 준다.</summary>
        public bool GiveGift(CharacterController2D c, GiftData g)
        {
            if (!GiftSystem.I) return false;
            var r = GiftSystem.I.Give(c, g);
            if (!r.ok)
            {
                UISound?.Invoke("error");
                ShowToast(r.reason);
                return false;
            }
            UISound?.Invoke("gift");
            CloseGiftPicker();
            CloseFriends();
            CloseShop();
            return true;
        }

        string KnownGiftNames(CharacterController2D c)
        {
            if (gifts == null) return null;
            var names = new List<string>();
            foreach (var g in gifts)
                if (g && c.State.knownGiftTastes.Contains(g.id)) names.Add(g.displayName);
            return names.Count > 0 ? string.Join(", ", names) : null;
        }

        void RefreshFriends()
        {
            _friendList.Clear();
            var map = BuildBondMap();
            if (map != null) _friendList.Add(map);
            foreach (var c in CharacterController2D.All) _friendList.Add(BuildFriendCard(c));
        }

        // ---------- 친구 사이 (친구끼리 친밀도) ----------

        static bool HasBatchim(string w)
        {
            if (string.IsNullOrEmpty(w)) return false;
            char ch = w[w.Length - 1];
            return ch >= 0xAC00 && ch <= 0xD7A3 && (ch - 0xAC00) % 28 != 0;
        }

        /// <summary>받침에 맞는 조사: Josa("우몽", "과", "와") → "우몽과".</summary>
        public static string Josa(string w, string withBatchim, string without) => w + (HasBatchim(w) ? withBatchim : without);

        // 관계도 꼭짓점 (지도 크기 대비): 위 왼쪽, 위 오른쪽, 아래 가운데
        static readonly Vector2[] MapSpots = { new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.2f), new Vector2(0.5f, 0.78f) };
        static readonly Color[] BondLine = { new Color(0.72f, 0.66f, 0.58f), new Color(0.89f, 0.54f, 0.65f), new Color(0.85f, 0.35f, 0.48f) };
        static readonly float[] BondWidth = { 7f, 10f, 16f };

        /// <summary>
        /// 우리 사이 카드: 세 친구 초상화를 삼각형으로 놓고, 쌍마다 선(단계에 따라 점선·실선·굵은 선)과
        /// 가운데 칩(하트 5개 = 친밀도, 단계 이름)을 그린다.
        /// </summary>
        VisualElement BuildBondMap()
        {
            var bonds = FriendBonds.I;
            var all = CharacterController2D.All;
            if (!bonds || all.Count < 2) return null;
            int n = Mathf.Min(all.Count, MapSpots.Length);

            var card = new VisualElement { name = "bond-map" };
            card.AddToClassList("bond-map-card");
            var head = new VisualElement(); head.AddToClassList("bond-map-head");
            var title = new Label("우리 사이"); title.AddToClassList("bond-map-title"); title.AddToClassList("bold");
            var hint = new Label("같이 놀면 하트가 차올라요"); hint.AddToClassList("bond-map-hint");
            head.Add(title); head.Add(hint);
            card.Add(head);

            var map = new VisualElement(); map.AddToClassList("bond-map");
            card.Add(map);

            var pairs = new List<(int i, int j, int stage)>();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    pairs.Add((i, j, bonds.Stage(all[i].config.id, all[j].config.id)));

            map.generateVisualContent += ctx =>
            {
                var r = map.contentRect;
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                foreach (var (i, j, stage) in pairs)
                {
                    Vector2 a = Vector2.Scale(MapSpots[i], r.size), b = Vector2.Scale(MapSpots[j], r.size);
                    int s = Mathf.Clamp(stage - 1, 0, 2);
                    p.strokeColor = BondLine[s];
                    p.lineWidth = BondWidth[s];
                    if (s == 0)   // 어색한 사이: 점선
                    {
                        float len = Vector2.Distance(a, b), dash = 18f, gap = 18f;
                        Vector2 dir = (b - a) / Mathf.Max(1f, len);
                        for (float t = 0f; t < len; t += dash + gap)
                        {
                            p.BeginPath(); p.MoveTo(a + dir * t); p.LineTo(a + dir * Mathf.Min(len, t + dash)); p.Stroke();
                        }
                    }
                    else { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
                }
            };

            foreach (var (i, j, stage) in pairs)
            {
                string a = all[i].config.id, b = all[j].config.id;
                var chip = new VisualElement { name = $"bond-{a}-{b}".ToLowerInvariant() };
                chip.AddToClassList("bond-chip");
                chip.AddToClassList("bond-chip--s" + stage);
                var mid = (MapSpots[i] + MapSpots[j]) * 0.5f;
                chip.style.left = Length.Percent(mid.x * 100f);
                chip.style.top = Length.Percent(mid.y * 100f);
                chip.Add(Hearts(bonds.Get(a, b) / (float)FriendBonds.Max, "bond-hearts"));
                var sn = new Label(bonds.StageName(stage)); sn.AddToClassList("bond-chip-name"); sn.AddToClassList("bold");
                chip.Add(sn);
                map.Add(chip);
            }

            for (int i = 0; i < n; i++)
            {
                var cfg = all[i].config;
                string key = cfg.id.ToLowerInvariant();
                var node = new VisualElement { pickingMode = PickingMode.Ignore };
                node.AddToClassList("bond-node");
                node.style.left = Length.Percent(MapSpots[i].x * 100f);
                node.style.top = Length.Percent(MapSpots[i].y * 100f);
                var portrait = new VisualElement(); portrait.AddToClassList("bond-portrait"); portrait.AddToClassList("bond-portrait--" + key);
                var nm = new Label(cfg.displayName); nm.AddToClassList("bond-node-name"); nm.AddToClassList("bold"); nm.AddToClassList($"friend-name--{key}");
                node.Add(portrait); node.Add(nm);
                map.Add(node);
            }
            return card;
        }

        /// <summary>친구 카드 안: 다른 친구마다 "○○와  ♥♥♥♡♡  친한 사이".</summary>
        void AddBondRows(VisualElement body, CharacterController2D c)
        {
            var bonds = FriendBonds.I;
            if (!bonds) return;
            foreach (var o in CharacterController2D.All)
            {
                if (!o || o == c) continue;
                int v = bonds.Get(c.config.id, o.config.id);
                int stage = bonds.StageOf(v);
                var row = new VisualElement(); row.AddToClassList("friend-row"); row.AddToClassList("bond-row");
                var kl = new Label(Josa(o.config.displayName, "과", "와")); kl.AddToClassList("friend-key");
                var st = new Label(bonds.StageName(stage)); st.AddToClassList("bond-stage"); st.AddToClassList("bond-stage--" + stage);
                row.Add(kl); row.Add(Hearts(v / (float)FriendBonds.Max, "bond-hearts")); row.Add(st);
                body.Add(row);
            }
        }

        void OnBondStageUp(string a, string b, int stage)
        {
            string na = NameOf(a), nb = NameOf(b), sn = FriendBonds.I ? FriendBonds.I.StageName(stage) : "";
            ShowToast($"{Josa(na, "과", "와")} {Josa(nb, "이", "가")} {Josa(sn, "이", "가")} 되었어요!", 3f);
        }

        static string NameOf(string id)
        {
            foreach (var c in CharacterController2D.All) if (c && c.config.id == id) return c.config.displayName;
            return id;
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

            var giftBtn = new Button(() => OpenGiftPicker(c)) { name = "gift-" + key };
            giftBtn.AddToClassList("friend-gift-btn");
            var gi = new VisualElement { pickingMode = PickingMode.Ignore };
            gi.AddToClassList("friend-gift-icon");
            if (giftIcon) gi.style.backgroundImage = new StyleBackground(giftIcon);
            var gl = new Label("선물") { pickingMode = PickingMode.Ignore };
            gl.AddToClassList("friend-gift-label"); gl.AddToClassList("bold");
            giftBtn.Add(gi); giftBtn.Add(gl);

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

            var aff = AffectionRow(c);
            if (aff != null) body.Add(aff);
            body.Add(HeartsRow("행복도", c.Happiness / 100f));
            AddBondRows(body, c);
            body.Add(Row("방 만족도", SatisfactionText(c), false));

            var fav = FavoriteFurniture(cfg);
            bool favKnown = fav && c.State.HasUsed(fav.id);
            body.Add(Row("좋아하는 가구", favKnown ? fav.displayName : "???", !favKnown));
            body.Add(Row("좋아하는 때", c.State.preferredPeriodRevealed ? PeriodNames[(int)cfg.preferredPeriod] : "???", !c.State.preferredPeriodRevealed));
            string likes = KnownGiftNames(c);
            body.Add(Row("좋아하는 선물", likes ?? "???", likes == null));
            body.Add(Row("발견한 행동", $"{c.State.discovered.Count} / {TotalBehaviors(cfg)}", false));
            card.Add(giftBtn);   // 맨 위에 그려지도록 마지막에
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

        /// <summary>호감도: 레벨 배지(단계 숫자) + 단계 이름 + 다음 단계까지 남은 양 + 게이지.</summary>
        VisualElement AffectionRow(CharacterController2D c)
        {
            var aff = AffectionSystem.I;
            if (!aff || !aff.balance) return null;
            int stage = aff.Stage(c);
            int toNext = aff.ToNextStage(c);
            float t = aff.StageProgress(c);

            var row = new VisualElement(); row.AddToClassList("aff-row");
            var badge = new VisualElement(); badge.AddToClassList("aff-badge");
            var num = new Label(stage.ToString()); num.AddToClassList("aff-badge-num"); num.AddToClassList("bold");
            badge.Add(num);
            row.Add(badge);

            var body = new VisualElement(); body.AddToClassList("aff-body");
            var top = new VisualElement(); top.AddToClassList("aff-top");
            var name = new Label(aff.balance.AffectionStageName(stage));
            name.AddToClassList("aff-name"); name.AddToClassList("bold"); name.AddToClassList($"friend-name--{c.config.id.ToLowerInvariant()}");
            var next = new Label(toNext > 0 ? $"다음 단계까지 {toNext}" : "최고 단계");
            next.AddToClassList("aff-next");
            top.Add(name); top.Add(next);
            body.Add(top);

            var gauge = new VisualElement(); gauge.AddToClassList("aff-gauge");
            var fill = new VisualElement(); fill.AddToClassList("aff-fill");
            fill.style.width = Length.Percent(t * 100f);
            fill.EnableInClassList("aff-fill--empty", t <= 0f);
            gauge.Add(fill);
            body.Add(gauge);
            row.Add(body);
            return row;
        }

        /// <summary>0..1 값을 하트 5개(반 칸 단위)로 표시.</summary>
        VisualElement HeartsRow(string k, float t)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-row");
            var kl = new Label(k); kl.AddToClassList("friend-key");
            row.Add(kl); row.Add(Hearts(t, null));
            return row;
        }

        /// <summary>하트 5개 (반 칸 단위). extraClass로 크기를 바꾼다.</summary>
        static VisualElement Hearts(float t, string extraClass)
        {
            var hearts = new VisualElement(); hearts.AddToClassList("hearts");
            if (!string.IsNullOrEmpty(extraClass)) hearts.AddToClassList(extraClass);
            int halves = Mathf.RoundToInt(Mathf.Clamp01(t) * 10f);
            for (int i = 0; i < 5; i++)
            {
                var h = new VisualElement(); h.AddToClassList("heart");
                int left = halves - i * 2;
                h.AddToClassList(left >= 2 ? "heart--full" : left == 1 ? "heart--half" : "heart--empty");
                hearts.Add(h);
            }
            return hearts;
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

        // 단계 상승 알림 (본격 연출은 다음 단계에서)
        void OnAffectionStageUp(CharacterController2D c, int from, int to)
        {
            var b = AffectionSystem.I ? AffectionSystem.I.balance : null;
            string stageName = b ? b.AffectionStageName(to) : $"{to}단계";
            ShowToast($"{c.config.displayName}{WaGwa(c.config.displayName)} 더 가까워졌어요! ♥ {stageName}", 3f);
            GameSettings.Vibrate();
            UISound?.Invoke("affection_up");
        }

        /// <summary>받침이 있으면 "과", 없으면 "와".</summary>
        static string WaGwa(string word)
        {
            if (string.IsNullOrEmpty(word)) return "와";
            char last = word[word.Length - 1];
            if (last < 0xAC00 || last > 0xD7A3) return "와";
            return (last - 0xAC00) % 28 != 0 ? "과" : "와";
        }

        // ---------- 공통 ----------

        // ---------- 방 점수 ----------

        /// <summary>꾸미기 상단: 방 점수 · 등급 · 다음 등급까지 (가구를 옮기는 대로 바로 바뀐다).</summary>
        void RefreshRoomScore()
        {
            var rs = RoomScore.I;
            if (_decoRoom == null || !rs || !rs.balance) return;
            var b = rs.Current;
            _decoRoom.text = $"방 점수 {b.score:0} · ★{b.grade} {rs.balance.RoomGradeName(b.grade)} (생산 ×{b.multiplier:0.##})";
            var th = rs.balance.roomGradeThresholds;
            float lo = b.grade >= 2 ? th[b.grade - 2] : 0f;
            bool top = b.grade - 1 >= th.Length;
            float hi = top ? lo : th[b.grade - 1];
            float t = top ? 1f : Mathf.Clamp01((b.score - lo) / Mathf.Max(1f, hi - lo));
            _decoRoomFill.style.width = Length.Percent(t * 100f);
            string clean = b.cleanliness < 0.999f ? $" · 먼지로 청결 {b.cleanliness * 100f:0}%" : "";
            string set = DecoSetLine();
            _decoRoomNext.text = (top ? $"최고 등급이에요!{clean}" : $"다음 등급까지 {rs.ToNextGrade:0}점{clean}")
                + (set != null ? $"\n세트 {set}" : "");
        }

        /// <summary>가구 점수 · 분위기 (꾸미기 선택 줄은 좋아하는 친구까지).</summary>
        string FurnitureInfo(FurnitureData d, bool withFans)
        {
            var rs = RoomScore.I;
            float score = rs ? rs.FurnitureScore(d) : 0f;
            string mood = RoomScore.MoodName(d.mood);
            string s = $"+{score:0}점" + (mood.Length > 0 ? $" · {mood}" : "");
            if (withFans)
            {
                string fans = FansText(d);
                if (fans != null) s += $" · {fans}{(EndsWithBatchim(fans) ? "이" : "가")} 좋아해요";
            }
            return s;
        }

        static string FansText(FurnitureData d)
        {
            var fans = RoomScore.FansOf(d);
            if (fans.Count == 0) return null;
            var names = new List<string>();
            foreach (var c in fans) names.Add(c.config.displayName);
            return string.Join("·", names);
        }

        static bool EndsWithBatchim(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char last = word[word.Length - 1];
            return last >= 0xAC00 && last <= 0xD7A3 && (last - 0xAC00) % 28 != 0;
        }

        static string SatisfactionText(CharacterController2D c)
        {
            var rs = RoomScore.I;
            if (!rs) return "-";
            var s = rs.SatisfactionOf(c.config);
            var parts = new List<string>();
            if (s.favorite > 0f) parts.Add($"좋아하는 가구 +{s.favorite:0}");
            if (s.mood > 0f) parts.Add($"분위기 +{s.mood:0}");
            if (s.grade > 0f) parts.Add($"방 +{s.grade:0}");
            if (s.dust < 0f) parts.Add($"먼지 {s.dust:0}");
            string total = s.Total >= 0f ? $"+{s.Total:0}" : $"{s.Total:0}";
            return parts.Count > 0 ? $"{total} ({string.Join(", ", parts)})" : total;
        }

        void OnRoomGradeChanged(int from, int to)
        {
            if (Root == null || !RoomScore.I || DecorateMode.I && DecorateMode.I.Active) return;   // 꾸미는 중엔 상단 막대로 보인다
            string name = RoomScore.I.balance.RoomGradeName(to);
            string msg = to > from ? $"방 등급이 올랐어요! ★{to} {name}" : $"먼지 때문에 방 등급이 내려갔어요 (★{to} {name})";
            // 다른 안내(먼지 알림 등)가 떠 있으면 그 뒤에
            float wait = _toastUntil - Time.unscaledTime;
            if (wait > 0f) Root.schedule.Execute(() => ShowToast(msg, 2.6f)).StartingIn((long)(wait * 1000f) + 250);
            else ShowToast(msg, 2.6f);
        }

        void OnDustAllClearedToast(int peak)
        {
            var b = DustManager.I ? DustManager.I.balance : null;
            if (b) ShowToast($"반짝반짝! {b.sparkleMinutes:0}분 동안 모래알 생산 +{b.sparkleProductionBonus * 100f:0}%", 3f);
        }

        // ---------- 오프라인 보상 ----------

        void OnOfflineReady(OfflineReward.Result r) => OpenOffline(r);

        public void OpenOffline(OfflineReward.Result r)
        {
            if (_offline == null) return;
            OfflineOpen = true;
            _offlineAway.text = r.awayHours > 0f ? $"{AwayText(r.awayHours)} 동안 친구들이 모래알을 모았어요" : "지난번에 받지 못한 모래알이에요";
            _offlineAmount.text = r.Claimable.ToString("N0");
            _offlineRows.Clear();
            if (r.awayHours > 0f)
            {
                _offlineRows.Add(OfflineRow("기본 생산", $"+{r.baseAmount:N0}", false));
                if (r.timeLoss > 0) _offlineRows.Add(OfflineRow("오래 비워서", $"-{r.timeLoss:N0}", true));
                if (r.dustLoss > 0) _offlineRows.Add(OfflineRow("먼지 때문에", $"-{r.dustLoss:N0}", true));
            }
            if (r.carried > 0) _offlineRows.Add(OfflineRow("지난번 못 받은 것", $"+{r.carried:N0}", false));
            var b = OfflineReward.I ? OfflineReward.I.balance : null;
            string tip = "";
            if (b && r.awayHours > b.OfflineCapHours) tip = $"최대 {b.OfflineCapHours:0}시간까지만 모아요. ";
            if (r.timeLoss > 0 || r.dustLoss > 0) tip += "자주 들르고 먼지를 치워 두면 더 많이 모여요!";
            _offlineTip.text = tip;
            _offlineTip.EnableInClassList("hidden", tip.Length == 0);
            _offline.RemoveFromClassList("hidden");
            _offlineCard.schedule.Execute(() => _offlineCard.AddToClassList("offline-card--on"));
            UISound?.Invoke("open");
        }

        VisualElement OfflineRow(string k, string v, bool bad)
        {
            var row = new VisualElement(); row.AddToClassList("offline-row");
            var kl = new Label(k); kl.AddToClassList("offline-row-key");
            var vl = new Label(v); vl.AddToClassList("offline-row-val");
            if (bad) vl.AddToClassList("offline-row-val--bad");
            row.Add(kl); row.Add(vl);
            return row;
        }

        static string AwayText(float hours)
        {
            if (hours >= 24f) return $"{Mathf.FloorToInt(hours / 24f)}일 {Mathf.FloorToInt(hours % 24f)}시간";
            if (hours >= 1f) return $"{Mathf.FloorToInt(hours)}시간 {Mathf.FloorToInt(hours * 60f % 60f)}분";
            return $"{Mathf.Max(1, Mathf.FloorToInt(hours * 60f))}분";
        }

        public void ClaimOffline()
        {
            if (!OfflineOpen) return;
            OfflineOpen = false;
            if (OfflineReward.I) OfflineReward.I.Claim();
            _offlineCard.RemoveFromClassList("offline-card--on");
            _offline.AddToClassList("hidden");
            UISound?.Invoke("offline_reward");
            if (_deferredDustToast.HasValue)
            {
                var d = _deferredDustToast.Value;
                _deferredDustToast = null;
                Root.schedule.Execute(() => OnDustAccumulated(d.added, d.away)).StartingIn(900);   // 모래알이 날아간 뒤
            }
        }

        void OnDustAccumulated(int added, float awayHours)
        {
            if (OfflineOpen) { _deferredDustToast = (added, awayHours); return; }   // 받기 화면 뒤에
            string away = awayHours >= 24f ? $"{Mathf.FloorToInt(awayHours / 24f)}일" : $"{Mathf.FloorToInt(awayHours)}시간";
            ShowToast($"{away} 만이에요! 먼지가 {added}개 굴러다녀요. 눌러서 치워 주세요", 3.5f);
        }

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
