using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>추억 앨범 화면: 장별 폴라로이드 목록, 크게 보기(숨은 모래알 찾기), 찰칵 연출.</summary>
    public partial class HomeUIController
    {
        public bool AlbumOpen { get; private set; }
        public bool AlbumDetailOpen { get; private set; }
        public string AlbumDetailId { get; private set; }

        VisualElement _album, _albumSheet, _albumDetail, _albumDetailCard, _albumDetailPhoto, _albumGrainMark, _albumFlash, _albumFly, _albumFlyPhoto, _navAlbumNew;
        ScrollView _albumList;
        Label _albumCount, _albumDetailTitle, _albumDetailMeta, _albumDetailNote, _albumGrainHint;
        float _albumFlyT = -1f;
        Vector2 _albumFlyFrom, _albumFlyTo;

        void BindAlbum(VisualElement root)
        {
            _album = root.Q("album");
            _albumSheet = root.Q("album-sheet");
            _albumList = root.Q<ScrollView>("album-list");
            _albumCount = root.Q<Label>("album-count");
            _albumDetail = root.Q("album-detail");
            _albumDetailCard = root.Q("album-detail-card");
            _albumDetailPhoto = root.Q("album-detail-photo");
            _albumGrainMark = root.Q("album-detail-grain");
            _albumDetailTitle = root.Q<Label>("album-detail-title");
            _albumDetailMeta = root.Q<Label>("album-detail-meta");
            _albumDetailNote = root.Q<Label>("album-detail-note");
            _albumGrainHint = root.Q<Label>("album-detail-grain-hint");
            _albumFlash = root.Q("album-flash");
            _albumFly = root.Q("album-fly");
            _albumFlyPhoto = root.Q("album-fly-photo");
            _navAlbumNew = root.Q("nav-album-new");

            root.Q<Button>("nav-album").clicked += OpenAlbum;
            root.Q<Button>("album-close").clicked += CloseAlbum;
            root.Q<Button>("album-detail-close").clicked += CloseAlbumDetail;
            _album.RegisterCallback<PointerDownEvent>(e => { if (e.target == _album) CloseAlbum(); });
            _albumDetail.RegisterCallback<PointerDownEvent>(e => { if (e.target == _albumDetail) CloseAlbumDetail(); });
            _albumDetailPhoto.RegisterCallback<PointerDownEvent>(OnDetailPhotoDown);
            KeepSquare(_albumDetailPhoto);
            KeepSquare(_albumFlyPhoto);
            RefreshAlbumBadge();
            BindPrologue(root);
        }

        void HookAlbum(bool on)
        {
            AlbumSystem.Captured -= OnAlbumCaptured;
            AlbumSystem.GrainFound -= OnAlbumGrain;
            if (AlbumSystem.I) { AlbumSystem.I.Changed -= RefreshAlbumBadge; if (AlbumSystem.I.IsBusy == AlbumBusy) AlbumSystem.I.IsBusy = null; }
            if (!on) return;
            AlbumSystem.Captured += OnAlbumCaptured;
            AlbumSystem.GrainFound += OnAlbumGrain;
            if (AlbumSystem.I) { AlbumSystem.I.Changed += RefreshAlbumBadge; AlbumSystem.I.IsBusy = AlbumBusy; }
        }

        bool AlbumBusy() => OfflineOpen || AlbumDetailOpen || GiftPickerOpen || SettingsOpen || DailyOpen || ConfirmOpen || Root == null;

        /// <summary>너비가 정해지면 높이를 같게 (정사각형 사진).</summary>
        static void KeepSquare(VisualElement el)
        {
            if (el == null) return;
            el.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float w = e.newRect.width;
                if (w > 0f && Mathf.Abs(e.newRect.height - w) > 0.5f) el.style.height = w;
            });
        }

        void RefreshAlbumBadge()
        {
            if (_navAlbumNew == null) return;
            bool unseen = AlbumSystem.I && AlbumSystem.I.HasUnseen;
            _navAlbumNew.EnableInClassList("hidden", !unseen);
            if (AlbumOpen) RefreshAlbum();
        }

        // ---------- 목록 ----------

        public void OpenAlbum()
        {
            if (Root == null || _album == null) return;
            CloseSettings();
            CloseDaily();
            CloseFriends();
            CloseShop();
            CloseGiftPicker();
            UISound?.Invoke("open");
            AlbumOpen = true;
            RefreshAlbum();
            _album.RemoveFromClassList("hidden");
            _albumSheet.schedule.Execute(() => _albumSheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseAlbum()
        {
            if (Root == null || !AlbumOpen) return;
            CloseAlbumDetail();
            UISound?.Invoke("close");
            AlbumOpen = false;
            _albumSheet.AddToClassList("sheet--closed");
            _album.schedule.Execute(() => { if (!AlbumOpen) _album.AddToClassList("hidden"); }).StartingIn(220);
        }

        void RefreshAlbum()
        {
            var sys = AlbumSystem.I;
            if (_albumList == null || !sys || !sys.data) return;
            float scroll = _albumList.scrollOffset.y;
            _albumList.Clear();
            _albumCount.text = $"{sys.UnlockedCount}/{sys.TotalCount}";

            foreach (AlbumChapter ch in Enum.GetValues(typeof(AlbumChapter)))
            {
                if (sys.TotalIn(ch) == 0) continue;
                var head = new VisualElement();
                head.AddToClassList("album-chapter");
                var dot = new VisualElement();
                dot.AddToClassList("album-chapter-dot");
                dot.AddToClassList("album-chapter-dot--" + ch);
                head.Add(dot);
                head.Add(MakeLabel(AlbumData.ChapterName(ch), "album-chapter-name", true));
                head.Add(MakeLabel($"{sys.UnlockedIn(ch)}/{sys.TotalIn(ch)}", "album-chapter-count"));
                _albumList.Add(head);

                var grid = new VisualElement();
                grid.AddToClassList("album-grid");
                int i = 0;
                foreach (var e in sys.data.entries)
                    if (e != null && e.chapter == ch) grid.Add(MakeAlbumCard(e, i++));
                _albumList.Add(grid);
            }
            _albumList.schedule.Execute(() => _albumList.scrollOffset = new Vector2(0f, scroll));
        }

        VisualElement MakeAlbumCard(AlbumEntry e, int index)
        {
            var sys = AlbumSystem.I;
            var rec = sys.Get(e.id);
            bool open = rec != null;

            var card = new Button();
            card.name = "album-card-" + e.id;
            card.AddToClassList("album-card");
            card.AddToClassList(index % 2 == 0 ? "album-card--tilt-l" : "album-card--tilt-r");
            if (!open) card.AddToClassList("album-card--locked");

            var photo = new VisualElement { pickingMode = PickingMode.Ignore };
            photo.AddToClassList("album-photo");
            if (open && e.image) photo.style.backgroundImage = new StyleBackground(e.image);   // 잠긴 추억은 그림을 전혀 보이지 않는다
            KeepSquare(photo);
            if (!open)
            {
                var lk = new VisualElement { pickingMode = PickingMode.Ignore };
                lk.AddToClassList("album-lock");
                photo.Add(lk);
            }
            card.Add(photo);
            card.Add(MakeLabel(open ? $"{e.id} · {e.title}" : $"{e.id} · ???", "album-card-title", true));
            if (!open && !string.IsNullOrEmpty(e.hint)) card.Add(MakeLabel(e.hint, "album-card-hint"));
            if (open && !rec.seen)
            {
                var nw = MakeLabel("NEW", "album-card-new", true);
                card.Add(nw);
            }
            card.clicked += () =>
            {
                if (open) OpenAlbumDetail(e.id);
                else { UISound?.Invoke("error"); ShowToast(string.IsNullOrEmpty(e.hint) ? "아직 찍히지 않았어요" : $"아직이에요 · {e.hint}"); }
            };
            return card;
        }

        static Label MakeLabel(string text, string cls, bool bold = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            if (bold) l.AddToClassList("bold");
            return l;
        }

        // ---------- 크게 보기 ----------

        public void OpenAlbumDetail(string id)
        {
            var sys = AlbumSystem.I;
            var e = sys && sys.data ? sys.data.Find(id) : null;
            var rec = sys ? sys.Get(id) : null;
            if (e == null || rec == null || _albumDetail == null) return;
            UISound?.Invoke("open");
            AlbumDetailOpen = true;
            AlbumDetailId = id;
            _albumDetailPhoto.style.backgroundImage = e.image ? new StyleBackground(e.image) : StyleKeyword.None;
            _albumDetailTitle.text = e.title;
            var date = new DateTime(rec.utcTicks, DateTimeKind.Utc).ToLocalTime();
            _albumDetailMeta.text = $"{AlbumData.ChapterName(e.chapter)} · {AlbumData.GradeName(e.grade)} · {date.Month}월 {date.Day}일에 찍음";
            _albumDetailNote.text = e.note;
            RefreshGrain(e, rec);
            _albumDetail.RemoveFromClassList("hidden");
            _albumDetailCard.schedule.Execute(() => _albumDetailCard.AddToClassList("album-detail-card--on")).StartingIn(16);
            if (!rec.seen) sys.MarkSeen(id);
        }

        public void CloseAlbumDetail()
        {
            if (!AlbumDetailOpen || _albumDetail == null) return;
            UISound?.Invoke("close");
            AlbumDetailOpen = false;
            AlbumDetailId = null;
            _albumDetailCard.RemoveFromClassList("album-detail-card--on");
            _albumDetail.schedule.Execute(() => { if (!AlbumDetailOpen) _albumDetail.AddToClassList("hidden"); }).StartingIn(200);
        }

        void RefreshGrain(AlbumEntry e, AlbumSystem.Record rec)
        {
            bool found = rec.grainFound;
            _albumGrainMark.EnableInClassList("hidden", !found);
            _albumGrainMark.style.left = Length.Percent(e.grain.x * 100f);
            _albumGrainMark.style.top = Length.Percent(e.grain.y * 100f);
            int reward = AlbumSystem.I && AlbumSystem.I.data ? AlbumSystem.I.data.grainReward : 0;
            _albumGrainHint.text = found ? $"숨은 모래알을 찾았어요! +{reward}" : "그림 어딘가에 반짝이는 모래알 한 알이 숨어 있어요";
            _albumGrainHint.EnableInClassList("album-grain-hint--found", found);
        }

        /// <summary>크게 보기에서 그림의 uv(0..1, 왼쪽 위 원점)를 누름. 테스트도 이 경로를 쓴다.</summary>
        public bool TapAlbumPhoto(Vector2 uv)
        {
            if (!AlbumDetailOpen || !AlbumSystem.I) return false;
            return AlbumSystem.I.TryFindGrain(AlbumDetailId, uv);
        }

        void OnDetailPhotoDown(PointerDownEvent ev)
        {
            var r = _albumDetailPhoto.contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var local = (Vector2)ev.localPosition;
            TapAlbumPhoto(new Vector2(local.x / r.width, local.y / r.height));
        }

        void OnAlbumGrain(AlbumEntry e, int reward)
        {
            UISound?.Invoke("affection_up");
            var rec = AlbumSystem.I ? AlbumSystem.I.Get(e.id) : null;
            if (AlbumDetailOpen && AlbumDetailId == e.id && rec != null) RefreshGrain(e, rec);   // 사진을 가리지 않게 토스트 대신 아래 문구로
            else ShowToast($"숨은 모래알 발견! +{reward}");
        }

        // ---------- 찰칵 ----------

        void OnAlbumCaptured(AlbumEntry e)
        {
            if (Root == null) return;
            UISound?.Invoke("album_capture");
            GameSettings.Vibrate();
            int reward = AlbumSystem.I && AlbumSystem.I.data ? AlbumSystem.I.data.Reward(e.grade) : 0;
            ShowToast(reward > 0 ? $"찰칵! 추억이 찍혔어요 · 「{e.title}」 +{reward}" : $"찰칵! 추억이 찍혔어요 · 「{e.title}」", 3f);

            _albumFlash.AddToClassList("album-flash--on");
            _albumFlash.schedule.Execute(() => _albumFlash.RemoveFromClassList("album-flash--on")).StartingIn(90);

            // 화면 가운데에서 앨범 버튼으로 날아간다
            var nav = Root.Q("nav-album");
            if (e.image) _albumFlyPhoto.style.backgroundImage = new StyleBackground(e.image);
            var rootRect = Root.worldBound;
            _albumFlyFrom = new Vector2(rootRect.width * 0.5f, rootRect.height * 0.42f);
            var nb = nav != null ? nav.worldBound : new Rect(rootRect.width * 0.6f, rootRect.height - 150f, 1f, 1f);
            _albumFlyTo = nb.center - rootRect.position;
            _albumFlyT = 0f;
            _albumFly.RemoveFromClassList("hidden");
            PlaceAlbumFly(0f);
            RefreshAlbumBadge();
        }

        void PlaceAlbumFly(float t)
        {
            // 0~0.45: 가운데서 살짝 커지며 머묾, 0.45~1: 버튼으로 줄어들며 이동
            float hold = 0.45f;
            float u = t < hold ? 0f : Mathf.SmoothStep(0f, 1f, (t - hold) / (1f - hold));
            Vector2 p = Vector2.Lerp(_albumFlyFrom, _albumFlyTo, u);
            p.y -= Mathf.Sin(u * Mathf.PI) * 120f;   // 살짝 포물선
            float s = t < hold ? Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.18f)) : Mathf.Lerp(1f, 0.15f, u);
            _albumFly.style.left = p.x;
            _albumFly.style.top = p.y;
            _albumFly.style.scale = new Scale(new Vector3(s, s, 1f));
            _albumFly.style.rotate = new Rotate(Mathf.Lerp(-6f, 8f, t));
        }

        void UpdateAlbum()
        {
            if (_albumFlyT < 0f || _albumFly == null) return;
            _albumFlyT += Time.unscaledDeltaTime / 1.6f;
            if (_albumFlyT >= 1f)
            {
                _albumFlyT = -1f;
                _albumFly.AddToClassList("hidden");
                return;
            }
            PlaceAlbumFly(_albumFlyT);
        }

        // ---------- 첫날 프롤로그 ----------

        public bool PrologueMode { get; private set; }

        /// <summary>프롤로그 중: 상단 HUD와 하단 탐색을 숨기고 건너뛰기만 보인다.</summary>
        public void SetPrologueMode(bool on)
        {
            PrologueMode = on;
            if (Root == null) return;
            var home = Root.Q("home");
            home?.EnableInClassList("home--prologue", on);
            _nav?.SetEnabled(!on);
            _hudSettings?.SetEnabled(!on);
            _hudDaily?.SetEnabled(!on);
            Root.Q("prologue-skip")?.EnableInClassList("hidden", !on);
            if (on) { CloseConfirm(); CloseSettings(); CloseDaily(); CloseAlbum(); CloseFriends(); CloseShop(); CloseGiftPicker(); }
        }

        void BindPrologue(VisualElement root)
        {
            var skip = root.Q<Button>("prologue-skip");
            if (skip != null) skip.clicked += () => { UISound?.Invoke("click"); if (PrologueController.I) PrologueController.I.Skip(); };
            if (PrologueMode) SetPrologueMode(true);   // UI가 다시 불러와져도 상태 유지
        }

        /// <summary>테스트용: 날아가는 사진 연출이 진행 중인지.</summary>
        public bool AlbumFlyActive => _albumFlyT >= 0f;
    }
}
