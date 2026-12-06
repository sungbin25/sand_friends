using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>
    /// '오늘' 화면: 출석 도장 7칸과 오늘의 부탁 3개, 별 보너스.
    /// 오른쪽 위 달력 버튼(받을 것이 있으면 빨간 점), 둘째 날부터는 하루 한 번 저절로 열린다.
    /// 첫 구매·첫 꾸미기 안내 말풍선도 여기서 다룬다.
    /// </summary>
    public partial class HomeUIController
    {
        public bool DailyOpen { get; private set; }

        VisualElement _daily, _dailySheet, _stampGrid, _requestList, _hudDaily, _hudDailyDot, _dailyBonus;
        Label _hudStar, _guideTip;
        float _homeStartedAt, _guideFlip;
        string _guideTarget;

        void BindDaily(VisualElement root)
        {
            _daily = root.Q("daily");
            _dailySheet = root.Q("daily-sheet");
            _stampGrid = root.Q("stamp-grid");
            _requestList = root.Q("request-list");
            _hudDaily = root.Q("hud-daily");
            _hudDailyDot = root.Q("hud-daily-dot");
            _dailyBonus = root.Q("daily-bonus");
            _hudStar = root.Q<Label>("hud-star-value");
            _guideTip = root.Q<Label>("guide-tip");
            root.Q<Button>("hud-daily").clicked += OpenDaily;
            root.Q<Button>("daily-close").clicked += CloseDaily;
            root.Q<Button>("stamp-btn").clicked += () => StampToday();
            root.Q<Button>("daily-bonus-btn").clicked += () => ClaimDailyBonus();
            _daily.RegisterCallback<PointerDownEvent>(e => { if (e.target == _daily) CloseDaily(); });
            _homeStartedAt = Time.unscaledTime;
            RefreshDailyBadge();
        }

        void HookDaily(bool on)
        {
            if (DailySystem.I) DailySystem.I.Changed -= OnDailyChanged;
            DailySystem.RequestDone -= OnRequestDone;
            if (!on) return;
            if (DailySystem.I) DailySystem.I.Changed += OnDailyChanged;
            DailySystem.RequestDone += OnRequestDone;
        }

        void OnDailyChanged()
        {
            RefreshDailyBadge();
            if (DailyOpen) RefreshDaily();
        }

        void OnRequestDone(DailySystem.Request r)
        {
            if (!DailySystem.I) return;
            ShowToast($"{DailySystem.I.NameOf(r)}의 부탁을 들어줬어요! 달력에서 보상을 받아요", 3f);
            UISound?.Invoke("affection_up");
        }

        void RefreshDailyBadge()
        {
            if (_hudDailyDot == null) return;
            _hudDailyDot.EnableInClassList("hidden", !(DailySystem.I && DailySystem.I.HasClaimable));
        }

        // ---------- 열고 닫기 ----------

        public void OpenDaily()
        {
            if (_daily == null || !DailySystem.I || PrologueMode) return;
            CloseSettings(); CloseAlbum(); CloseFriends(); CloseShop(); CloseGiftPicker();
            DailyOpen = true;
            RefreshDaily();
            UISound?.Invoke("open");
            _daily.RemoveFromClassList("hidden");
            _dailySheet.schedule.Execute(() => _dailySheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseDaily()
        {
            if (!DailyOpen) return;
            DailyOpen = false;
            UISound?.Invoke("close");
            _dailySheet.AddToClassList("sheet--closed");
            _daily.schedule.Execute(() => { if (!DailyOpen) _daily.AddToClassList("hidden"); }).StartingIn(220);
        }

        // ---------- 그리기 ----------

        public void RefreshDaily()
        {
            var ds = DailySystem.I;
            if (_stampGrid == null || !ds) return;
            var d = ds.TodayDate;
            string[] week = { "일", "월", "화", "수", "목", "금", "토" };
            Root.Q<Label>("daily-date").text = $"{d.Month}월 {d.Day}일 {week[(int)d.DayOfWeek]}요일";

            // 출석 도장
            int shown = ds.StampsShown;
            bool can = ds.CanStamp;
            Root.Q<Label>("stamp-card-no").text = $"{ds.Cards + 1}번째 도장판 · 빠진 날이 있어도 괜찮아요";
            _stampGrid.Clear();
            for (int i = 0; i < 7; i++)
            {
                var rw = ds.RewardAt(i);
                var cell = new VisualElement { name = "stamp-" + i };
                cell.AddToClassList("stamp-cell");
                if (i == 6) cell.AddToClassList("stamp-cell--chest");
                bool done = i < shown;
                cell.EnableInClassList("stamp-cell--done", done);
                cell.EnableInClassList("stamp-cell--today", can && i == shown);
                var day = new Label(i == 6 ? "7일째 보물상자" : $"{i + 1}일째");
                day.AddToClassList("stamp-day");
                var ic = new VisualElement();
                ic.AddToClassList("stamp-icon");
                ic.AddToClassList(i == 6 ? "stamp-icon--chest" : rw.gift ? "stamp-icon--gift" : rw.stars > 0 ? "stamp-icon--star" : "stamp-icon--sand");
                var amt = new Label(RewardText(rw));
                amt.AddToClassList("stamp-amount");
                cell.Add(day); cell.Add(ic); cell.Add(amt);
                if (done)
                {
                    var mark = new VisualElement { name = "stamp-mark-" + i, pickingMode = PickingMode.Ignore };
                    mark.AddToClassList("stamp-mark");
                    cell.Add(mark);
                }
                _stampGrid.Add(cell);
            }
            var btn = Root.Q<Button>("stamp-btn");
            btn.SetEnabled(can);
            Root.Q<Label>("stamp-btn-label").text = can ? "오늘 도장 찍기" : "내일 또 만나요";

            // 오늘의 부탁
            _requestList.Clear();
            var list = ds.Requests;
            for (int i = 0; i < list.Count; i++) _requestList.Add(RequestCard(ds, list[i], i));
            if (list.Count == 0)
            {
                var none = new Label("친구들이 부탁을 생각하는 중이에요");
                none.AddToClassList("request-hint");
                _requestList.Add(none);
            }

            // 보너스
            int doneCount = 0;
            foreach (var r in list) if (r.claimed) doneCount++;
            Root.Q<Label>("daily-bonus-text").text = ds.BonusClaimed
                ? $"오늘 보너스를 받았어요 ★{ds.bonusStars}"
                : $"세 부탁을 모두 들어주면 별 {ds.bonusStars}개 ({doneCount}/{list.Count})";
            var bb = Root.Q<Button>("daily-bonus-btn");
            bb.SetEnabled(ds.CanClaimBonus);
            bb.EnableInClassList("hidden", ds.BonusClaimed);
        }

        static string RewardText(DailySystem.StampReward r)
        {
            var sb = new StringBuilder();
            if (r.sand > 0) sb.Append(r.sand.ToString("N0"));
            if (r.stars > 0) { if (sb.Length > 0) sb.Append(" + "); sb.Append("★").Append(r.stars); }
            if (r.gift) { if (sb.Length > 0) sb.Append(" + "); sb.Append("선물"); }
            return sb.ToString();
        }

        VisualElement RequestCard(DailySystem ds, DailySystem.Request r, int index)
        {
            string key = r.characterId.ToLowerInvariant();
            var card = new VisualElement { name = "request-" + index };
            card.AddToClassList("request-card");
            card.AddToClassList("request-card--" + key);
            card.EnableInClassList("request-card--claimed", r.claimed);

            var portrait = new VisualElement();
            portrait.AddToClassList("request-portrait");
            portrait.AddToClassList("request-portrait--" + key);
            card.Add(portrait);

            var body = new VisualElement();
            body.AddToClassList("request-body");
            var name = new Label($"{ds.NameOf(r)}의 부탁");
            name.AddToClassList("request-name"); name.AddToClassList("bold");
            var text = new Label(ds.Describe(r));
            text.AddToClassList("request-text"); text.AddToClassList("bold");
            var hint = new Label(ds.Hint(r)) { name = "request-hint-" + index };
            hint.AddToClassList("request-hint");
            var bar = new VisualElement();
            bar.AddToClassList("request-bar");
            var fill = new VisualElement();
            fill.AddToClassList("request-fill");
            fill.style.width = Length.Percent(100f * Mathf.Clamp01(r.progress / (float)r.need));
            bar.Add(fill);
            body.Add(name); body.Add(text); body.Add(hint); body.Add(bar);
            card.Add(body);

            var side = new VisualElement();
            side.AddToClassList("request-side");
            var reward = new VisualElement();
            reward.AddToClassList("request-reward");
            var si = new VisualElement(); si.AddToClassList("request-reward-icon"); si.AddToClassList("request-reward-icon--sand");
            var sl = new Label($"{ds.RewardSand(r)}"); sl.AddToClassList("request-reward-text");
            var hi = new VisualElement(); hi.AddToClassList("request-reward-icon"); hi.AddToClassList("request-reward-icon--heart");
            var hl = new Label($"{ds.RewardAffection(r)}"); hl.AddToClassList("request-reward-text");
            reward.Add(si); reward.Add(sl); reward.Add(hi); reward.Add(hl);
            side.Add(reward);

            if (r.claimed)
            {
                var st = new Label("받았어요"); st.AddToClassList("request-state"); st.AddToClassList("bold");
                side.Add(st);
            }
            else if (r.Done)
            {
                var b = new Button(() => ClaimRequest(index)) { name = "request-claim-" + index };
                b.AddToClassList("pill"); b.AddToClassList("pill--mint"); b.AddToClassList("request-btn");
                var bl = new Label("받기"); bl.AddToClassList("btn-label");
                b.Add(bl);
                side.Add(b);
            }
            else if (NeedsShop(r))
            {
                bool gift = r.kind == DailySystem.Kind.Gift;
                var b = new Button(() => { CloseDaily(); OpenShop(gift ? ShopTab.Gift : ShopTabFor(DailySystem.FurnitureFor(DailySystem.FindBehavior(r.param)))); }) { name = "request-go-" + index };
                b.AddToClassList("request-go");
                var bl = new Label("상점 가기"); bl.AddToClassList("btn-label"); bl.AddToClassList("bold");
                b.Add(bl);
                side.Add(b);
            }
            else if (r.kind == DailySystem.Kind.Gift)
            {
                var c = DailySystem.FindCharacter(r.characterId);
                var b = new Button(() => { CloseDaily(); if (c) OpenGiftPicker(c); }) { name = "request-gift-" + index };
                b.AddToClassList("request-go");
                var bl = new Label("선물하기"); bl.AddToClassList("btn-label"); bl.AddToClassList("bold");
                b.Add(bl);
                side.Add(b);
            }
            else
            {
                var st = new Label(r.kind == DailySystem.Kind.Touch ? "톡톡 눌러요" : "지켜보는 중"); st.AddToClassList("request-state");
                side.Add(st);
            }
            card.Add(side);
            return card;
        }

        static bool NeedsShop(DailySystem.Request r)
        {
            if (r.kind == DailySystem.Kind.Gift) return !GiftBag.I || GiftBag.I.Items.Count == 0;
            if (r.kind != DailySystem.Kind.Behavior) return false;
            var b = DailySystem.FindBehavior(r.param);
            var f = DailySystem.FurnitureFor(b);
            return f && !DailySystem.PlacedFurnitureFor(b) && (!Inventory.I || Inventory.I.Count(f) == 0);
        }

        // ---------- 받기 ----------

        public bool StampToday()
        {
            var ds = DailySystem.I;
            if (!ds || !ds.CanStamp) return false;
            int index = ds.StampsShown;
            var rw = ds.RewardAt(index);
            if (!ds.Stamp()) return false;
            UISound?.Invoke(index == 6 ? "chest_open" : "stamp");
            GameSettings.Vibrate();
            RefreshDaily();
            var mark = Root.Q("stamp-mark-" + index);
            if (mark != null)
            {
                mark.AddToClassList("stamp-mark--pop");
                mark.schedule.Execute(() => mark.RemoveFromClassList("stamp-mark--pop")).StartingIn(30);
            }
            string gift = rw.gift && ds.StampGift() ? $" {ds.StampGift().displayName}" : "";
            ShowToast(index == 6 ? $"보물상자를 열었어요! +{RewardText(rw)}" : $"도장 꾹! +{RewardText(rw)}{gift}", 2.6f);
            return true;
        }

        public bool ClaimRequest(int index)
        {
            var ds = DailySystem.I;
            if (!ds) return false;
            var list = ds.Requests;
            if (index < 0 || index >= list.Count) return false;
            var r = list[index];
            if (!ds.Claim(index)) return false;
            UISound?.Invoke("affection_up");
            ShowToast($"{ds.NameOf(r)}{DailySystem.Josa(ds.NameOf(r), "이", "가")} 고마워해요! +{ds.RewardSand(r)} 모래알 ♥+{ds.RewardAffection(r)}", 2.6f);
            RefreshDaily();
            return true;
        }

        public bool ClaimDailyBonus()
        {
            var ds = DailySystem.I;
            if (!ds || !ds.ClaimBonus()) return false;
            UISound?.Invoke("album_capture");
            GameSettings.Vibrate();
            ShowToast($"오늘 부탁을 모두 들어줬어요! 별 +{ds.bonusStars}", 2.6f);
            RefreshDaily();
            return true;
        }

        // ---------- 매 프레임 ----------

        void UpdateDaily()
        {
            if (Root == null) return;
            if (_hudStar != null && Wallet.I)
            {
                string s = Wallet.I.Stars.ToString("N0");
                if (_hudStar.text != s) _hudStar.text = s;
            }
            var ds = DailySystem.I;
            if (ds && ds.ShouldAutoOpen && Time.unscaledTime - _homeStartedAt > 3.5f && IsHomeIdle())
            {
                ds.MarkAutoOpened();
                OpenDaily();
            }
            UpdateGuide();
        }

        /// <summary>아무 창도 열려 있지 않은 홈 화면.</summary>
        public bool IsHomeIdle() =>
            !PrologueMode && !PrologueController.Active && !OfflineOpen && !AlbumOpen && !AlbumDetailOpen && _albumFlyT < 0f
            && !ShopOpen && !FriendsOpen && !GiftPickerOpen && !SettingsOpen && !DailyOpen && !ConfirmOpen
            && !(DecorateMode.I && DecorateMode.I.Active);

        // ---------- 첫 구매·첫 꾸미기 안내 ----------

        /// <summary>지금 보여 줄 안내: "shop"(첫 가구 사기), "decorate"(산 가구 놓기), 없으면 null.</summary>
        public string GuideStep
        {
            get
            {
                if (!FurnitureManager.I || !Inventory.I || !Wallet.I) return null;
                if (FurnitureManager.I.Placed.Count > 0) return null;   // 한 번이라도 놓았으면 끝
                int owned = 0;
                foreach (var e in Inventory.I.Items) owned += e.count;
                if (owned > 0) return "decorate";
                int cheapest = int.MaxValue;
                foreach (var f in catalog) if (f && f.starPrice <= 0) cheapest = Mathf.Min(cheapest, f.price);
                return Wallet.I.Sand >= cheapest ? "shop" : null;
            }
        }

        void UpdateGuide()
        {
            if (_guideTip == null) return;
            string step = Time.unscaledTime - _homeStartedAt > 4f && IsHomeIdle() && _toastUntil <= 0f ? GuideStep : null;
            if (step != _guideTarget)
            {
                Root.Q("nav-shop")?.RemoveFromClassList("nav-btn--guide");
                Root.Q("nav-decorate")?.RemoveFromClassList("nav-btn--guide");
                _guideTarget = step;
                _guideTip.EnableInClassList("hidden", step == null);
                if (step != null)
                {
                    _guideTip.text = step == "shop" ? "상점에서 첫 가구를 사 보세요!" : "산 가구를 방에 놓아 보세요!";
                    Root.Q(step == "shop" ? "nav-shop" : "nav-decorate")?.AddToClassList("nav-btn--guide");
                }
            }
            if (step == null) return;
            var target = Root.Q(step == "shop" ? "nav-shop" : "nav-decorate");
            if (target == null) return;
            var tb = target.worldBound; var rb = Root.worldBound;
            float w = _guideTip.resolvedStyle.width, h = _guideTip.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0f) return;
            _guideTip.style.left = Mathf.Clamp(tb.center.x - w * 0.5f - rb.x, 16f, rb.width - w - 16f);
            _guideTip.style.top = tb.yMin - rb.y - h - 18f;
            if (Time.unscaledTime > _guideFlip)
            {
                _guideFlip = Time.unscaledTime + 0.5f;
                _guideTip.ToggleInClassList("guide-tip--up");
            }
        }
    }
}
