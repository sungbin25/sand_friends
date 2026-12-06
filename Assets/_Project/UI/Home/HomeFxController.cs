using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>
    /// Home 화면의 재화 표시와 친구 머리 위 연출 (UI Toolkit):
    /// 상단 모래알 표시, 행동을 마칠 때 튀어나와 표시줄로 날아가는 모래알, 터치 반응 말풍선·하트.
    /// 지갑 값은 즉시 바뀌고, 표시 숫자는 날아간 모래알이 도착할 때 올라간다.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public class HomeFxController : MonoBehaviour
    {
        public Sprite sandIcon;
        public Sprite heartIcon;

        [Header("머리 위 상태")]
        public Sprite emoHappy;
        public Sprite emoAngry;
        public Sprite emoSad;
        public Sprite thoughtBubble;
        public Sprite actSleep, actTea, actRead, actMusic, actWalk;
        [Tooltip("같은 친구의 생각 풍선 사이 최소 간격 (초)")]
        public float thoughtCooldown = 14f;
        [Tooltip("욕구가 이보다 낮으면 가끔 생각 풍선으로 알린다")]
        public float lowNeedThreshold = 25f;

        [Header("호감도 단계 상승")]
        public Sprite sparkleIcon;
        public Sprite heartUpIcon;

        [Header("선물")]
        public Sprite giftBoxIcon;

        [Header("먼지")]
        public Sprite dustIcon;

        [Header("연출 시간 (초)")]
        public float bubbleSeconds = 1.8f;
        public float flyPopSeconds = 0.45f;
        public float flyHoldSeconds = 0.25f;
        public float flyTravelSeconds = 0.6f;

        /// <summary>효과음 연결 지점: "sand_pop", "sand_arrive", "greet", "pet", "spam", "sleep".</summary>
        public event System.Action<string> FxSound;
        /// <summary>친구 머리 위에 말풍선이 떴다 (친구 옹알이 소리).</summary>
        public event System.Action<CharacterController2D> Spoke;

        public VisualElement Root { get; private set; }
        /// <summary>표시 중인 모래알 수 (날아오는 중인 양은 아직 빠져 있다).</summary>
        public int ShownSand => Mathf.RoundToInt(_shown);
        public int ActiveFlies => _flies.Count;

        PanelRenderer _renderer;
        int _version = -1;
        VisualElement _fx, _hud, _hudPill, _hudIcon, _hudDust, _hudRoom, _hudSparkle;
        Label _hudValue, _hudDustValue, _hudRoomGrade, _hudRoomValue, _hudSparkleValue;
        float _roomBumpUntil;
        Rect _appliedSafe;
        Vector2 _appliedScreen;

        float _shown = -1f;
        int _inFlight;
        float _bumpUntil;

        class Fly { public VisualElement el; public CharacterController2D c; public Vector2 start; public float t; public int amount; public float delay; public bool hasWorld; public Vector3 world; public bool hasPanel; public Vector2 panel; }
        class Bubble { public VisualElement el, tail; public Label text; public CharacterController2D c; public float until; }
        class Heart { public VisualElement el; public CharacterController2D c; public float t, dur; public Vector2 drift; }
        class Status { public VisualElement el, icon; public CharacterController2D c; public float until; public bool thought; }
        class Floater { public VisualElement el; public CharacterController2D c; public Vector2 offset, drift; public float t, dur, spin; public float startScale = 1f, endScale = 1f; }
        class StageUpFx { public CharacterController2D c; public int stage; public float waited; }

        readonly List<Fly> _flies = new List<Fly>();
        readonly Dictionary<CharacterController2D, Bubble> _bubbles = new Dictionary<CharacterController2D, Bubble>();
        readonly List<Heart> _hearts = new List<Heart>();
        readonly Dictionary<CharacterController2D, float> _nextFlyDelay = new Dictionary<CharacterController2D, float>();
        readonly Dictionary<CharacterController2D, Status> _status = new Dictionary<CharacterController2D, Status>();
        readonly Dictionary<CharacterController2D, float> _nextThought = new Dictionary<CharacterController2D, float>();
        readonly Dictionary<CharacterController2D, float> _nextZ = new Dictionary<CharacterController2D, float>();
        readonly List<Floater> _floaters = new List<Floater>();
        readonly List<StageUpFx> _stageUps = new List<StageUpFx>();
        float _nextNeedCheck;

        /// <summary>머리 위 상태 아이콘이 떠 있는지 (테스트용): "emo", "thought" 또는 null.</summary>
        public string StatusOf(CharacterController2D c) =>
            _status.TryGetValue(c, out var s) && s.until > Time.unscaledTime ? (s.thought ? "thought" : "emo") : null;
        public int ActiveFloaters => _floaters.Count;
        public int PendingStageUps => _stageUps.Count;

        void Awake() => _renderer = GetComponent<PanelRenderer>();

        void OnEnable()
        {
            _renderer.RegisterUIReloadCallback(OnUIReload);
            SandProducer.Popped += OnPopped;
            CharacterTouch.Reacted += OnReacted;
            CharacterController2D.EmotionChanged += OnEmotionChanged;
            CharacterController2D.BehaviorHeadingTo += OnHeadingTo;
            AffectionSystem.StageUp += OnStageUp;
            DustManager.Cleared += OnDustCleared;
            DustManager.Remark += OnDustRemark;
            FriendInteractions.Said += OnSceneLine;
            DustManager.AllCleared += OnDustAllCleared;
            RoomScore.GradeChanged += OnGradeChanged;
            OfflineReward.Claimed += OnOfflineClaimed;
            GiftSystem.Sent += OnGiftSent;
            GiftSystem.Received += OnGiftReceived;
            FriendBonds.Gained += OnBondGained;
        }

        void OnDisable()
        {
            _renderer.UnregisterUIReloadCallback(OnUIReload);
            SandProducer.Popped -= OnPopped;
            CharacterTouch.Reacted -= OnReacted;
            CharacterController2D.EmotionChanged -= OnEmotionChanged;
            CharacterController2D.BehaviorHeadingTo -= OnHeadingTo;
            AffectionSystem.StageUp -= OnStageUp;
            DustManager.Cleared -= OnDustCleared;
            DustManager.Remark -= OnDustRemark;
            FriendInteractions.Said -= OnSceneLine;
            DustManager.AllCleared -= OnDustAllCleared;
            RoomScore.GradeChanged -= OnGradeChanged;
            OfflineReward.Claimed -= OnOfflineClaimed;
            GiftSystem.Sent -= OnGiftSent;
            GiftSystem.Received -= OnGiftReceived;
            FriendBonds.Gained -= OnBondGained;
        }

        void OnUIReload(PanelRenderer r, VisualElement root, int version)
        {
            if (version == _version) return;
            _version = version;
            Root = root;
            _fx = root.Q("fx-layer");
            _hud = root.Q("hud");
            _hudPill = root.Q("hud-sand");
            _hudIcon = root.Q("hud-sand-icon");
            _hudValue = root.Q<Label>("hud-sand-value");
            _hudDust = root.Q("hud-dust");
            _hudDustValue = root.Q<Label>("hud-dust-value");
            _hudRoom = root.Q("hud-room");
            _hudRoomGrade = root.Q<Label>("hud-room-grade");
            _hudRoomValue = root.Q<Label>("hud-room-value");
            _hudSparkle = root.Q("hud-sparkle");
            _hudSparkleValue = root.Q<Label>("hud-sparkle-value");
            var spIc = root.Q("hud-sparkle-icon");
            if (spIc != null && sparkleIcon) spIc.style.backgroundImage = new StyleBackground(sparkleIcon);
            var dustIc = root.Q("hud-dust-icon");
            if (dustIc != null && dustIcon) dustIc.style.backgroundImage = new StyleBackground(dustIcon);
            if (_hudIcon != null && sandIcon) _hudIcon.style.backgroundImage = new StyleBackground(sandIcon);
            if (_fx == null || _hud == null) Debug.LogError("[HomeFx] Home.uxml에 fx-layer / hud 요소가 없습니다.");

            // 다시 불러오면 진행 중이던 연출 요소는 사라졌으므로 비운다 (지갑 값은 그대로)
            _flies.Clear(); _hearts.Clear(); _bubbles.Clear(); _status.Clear(); _floaters.Clear(); _giftFlies.Clear(); _inFlight = 0;
            _appliedScreen = Vector2.zero;
        }

        void Update()
        {
            if (Root == null || _fx == null) return;
            ApplySafeArea();
            UpdateHud();
            UpdateFlies();
            UpdateBubbles();
            UpdateHearts();
            UpdateStatus();
            UpdateFloaters();
            UpdateStageUps();
            UpdateGiftFlies();
        }

        // ---------- 상단 재화 ----------

        void ApplySafeArea()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (Root.layout.height <= 0f || float.IsNaN(Root.layout.height)) return;
            if (screen == _appliedScreen && safe == _appliedSafe) return;
            _appliedScreen = screen; _appliedSafe = safe;
            float k = Root.layout.height / Mathf.Max(1f, screen.y);
            _hud.style.top = 48f + (screen.y - safe.yMax) * k;
            _hud.style.left = 32f + safe.xMin * k;
        }

        void UpdateHud()
        {
            bool hide = DecorateMode.I && DecorateMode.I.Active;   // 꾸미기 상단 줄과 겹치지 않게
            _hud.EnableInClassList("hud--hidden", hide);

            int target = (Wallet.I ? Wallet.I.Sand : 0) - _inFlight;
            if (_shown < 0f) _shown = target;
            if (target < _shown) _shown = target;                 // 쓸 때는 바로 줄인다
            else _shown = Mathf.MoveTowards(_shown, target, Mathf.Max(30f, (target - _shown) * 10f) * Time.unscaledDeltaTime);
            _hudValue.text = Mathf.RoundToInt(_shown).ToString("N0");

            _hudPill.EnableInClassList("hud-pill--bump", Time.unscaledTime < _bumpUntil);

            // 먼지: 있을 때만 '먼지 n · 청결 m%'. 단계에 따라 색이 바뀌고, 뭉치면 흔들린다
            if (_hudDust != null)
            {
                var dm = DustManager.I;
                int dust = dm ? dm.Count : 0;
                int stage = dm ? dm.Stage : 0;
                _hudDust.EnableInClassList("hidden", dust == 0);
                _hudDust.EnableInClassList("hud-dust--s2", stage == 2);
                _hudDust.EnableInClassList("hud-dust--s3", stage >= 3);
                _hudDust.EnableInClassList("hud-dust--shake", stage >= 3 && Mathf.Repeat(Time.unscaledTime, 2.4f) < 0.5f && Mathf.Repeat(Time.unscaledTime * 8f, 2f) < 1f);
                if (dust > 0 && dm.balance) _hudDustValue.text = $"먼지 {dust} · 청결 {dm.balance.Cleanliness(dust) * 100f:0}%";
            }
            // 방 등급
            if (_hudRoom != null && RoomScore.I && RoomScore.I.balance)
            {
                var rs = RoomScore.I;
                int g = rs.Grade;
                _hudRoomGrade.text = $"★{g}";
                _hudRoomValue.text = rs.balance.RoomGradeName(g);
                _hudRoom.EnableInClassList("hud-room--up", Time.unscaledTime < _roomBumpUntil);
            }
            // 반짝반짝 버프
            if (_hudSparkle != null)
            {
                var dm = DustManager.I;
                bool on = dm && dm.SparkleActive;
                _hudSparkle.EnableInClassList("hidden", !on);
                if (on) _hudSparkleValue.text = $"반짝반짝 생산 +{dm.balance.sparkleProductionBonus * 100f:0}% · {Mathf.CeilToInt(dm.SparkleMinutesLeft)}분";
            }
        }

        // ---------- 모래알 톡 → 표시줄로 ----------

        void OnPopped(CharacterController2D c, int amount, bool bonus)
        {
            if (_fx == null) return;
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("fly");
            if (bonus) el.AddToClassList("fly--bonus");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fly-icon");
            if (sandIcon) icon.style.backgroundImage = new StyleBackground(sandIcon);
            var label = new Label(bonus ? $"+{amount} 발견!" : $"+{amount}") { pickingMode = PickingMode.Ignore };
            label.AddToClassList("fly-label");
            label.AddToClassList("bold");
            el.Add(icon); el.Add(label);
            el.style.opacity = 0f;
            _fx.Add(el);

            // 같은 친구에게서 동시에 둘이 나오면 (발견 보상 + 생산) 조금 늦게
            float delay = 0f;
            if (_nextFlyDelay.TryGetValue(c, out var until) && until > Time.unscaledTime) delay = until - Time.unscaledTime;
            _nextFlyDelay[c] = Time.unscaledTime + delay + 0.35f;

            _flies.Add(new Fly { el = el, c = c, amount = amount, delay = delay });
            _inFlight += amount;
        }

        void UpdateFlies()
        {
            float dt = Time.unscaledDeltaTime;
            Vector2 hudTarget = HudIconCenter();
            for (int i = _flies.Count - 1; i >= 0; i--)
            {
                var f = _flies[i];
                if (f.delay > 0f) { f.delay -= dt; continue; }
                if (f.t == 0f)
                {
                    f.start = f.hasPanel ? f.panel : f.hasWorld ? WorldToPanel(f.world) : f.c ? WorldToPanel(f.c.HeadWorld) : hudTarget;
                    // 말풍선이 떠 있으면 그 위에서 나온다 (겹치지 않게)
                    if (f.c && _bubbles.TryGetValue(f.c, out var bb) && bb.until > Time.unscaledTime)
                        f.start.y -= Mathf.Max(80f, bb.el.resolvedStyle.height) + 30f;
                    FxSound?.Invoke("sand_pop");
                }
                f.t += dt;
                float popEnd = flyPopSeconds, holdEnd = popEnd + flyHoldSeconds, end = holdEnd + flyTravelSeconds;
                Vector2 pos; float scale, alpha = 1f;
                if (f.t < popEnd)
                {
                    float k = f.t / popEnd;
                    pos = f.start + new Vector2(0f, -90f * EaseOutBack(k));
                    scale = Mathf.Lerp(0.3f, 1f, EaseOutBack(k));
                    alpha = Mathf.Clamp01(k * 3f);
                }
                else if (f.t < holdEnd)
                {
                    pos = f.start + new Vector2(0f, -90f);
                    scale = 1f;
                }
                else
                {
                    float k = Mathf.Clamp01((f.t - holdEnd) / flyTravelSeconds);
                    float e = k * k * (3f - 2f * k);
                    Vector2 a = f.start + new Vector2(0f, -90f);
                    // 위로 살짝 휘는 곡선
                    Vector2 mid = Vector2.Lerp(a, hudTarget, 0.5f) + new Vector2(0f, -120f);
                    pos = Vector2.Lerp(Vector2.Lerp(a, mid, e), Vector2.Lerp(mid, hudTarget, e), e);
                    scale = Mathf.Lerp(1f, 0.55f, e);
                }
                pos.x = ClampX(pos.x, f.el.resolvedStyle.width * scale);
                f.el.style.left = pos.x; f.el.style.top = pos.y;
                f.el.style.scale = new Scale(new Vector3(scale, scale, 1f));
                f.el.style.opacity = alpha;

                if (f.t >= end)
                {
                    f.el.RemoveFromHierarchy();
                    _inFlight -= f.amount;
                    _flies.RemoveAt(i);
                    _bumpUntil = Time.unscaledTime + 0.14f;
                    FxSound?.Invoke("sand_arrive");
                }
            }
        }

        Vector2 HudIconCenter()
        {
            if (_hudIcon == null || float.IsNaN(_hudIcon.worldBound.width)) return new Vector2(80f, 100f);
            var wb = _hudIcon.worldBound;
            return _fx.WorldToLocal(wb.center);
        }

        // ---------- 터치 반응 ----------

        void OnReacted(CharacterController2D c, TouchReaction r)
        {
            if (_fx == null) return;
            if (!string.IsNullOrEmpty(r.line)) ShowBubble(c, r.line);
            for (int i = 0; i < r.hearts; i++) SpawnHeart(c, i * 0.18f);
            FxSound?.Invoke(r.kind switch
            {
                TouchReactionKind.Pet => "pet",
                TouchReactionKind.Spam => "spam",
                TouchReactionKind.Sleep => "sleep",
                TouchReactionKind.Grab => "grab",
                TouchReactionKind.Dangle => "dangle",
                TouchReactionKind.Drop => "drop",
                _ => "greet",
            });
        }

        /// <summary>친구 머리 위 말풍선 (같은 친구는 하나만, 새 말로 바꾼다).</summary>
        public void ShowBubble(CharacterController2D c, string line) => ShowBubble(c, line, bubbleSeconds);

        public void ShowBubble(CharacterController2D c, string line, float seconds)
        {
            if (!_bubbles.TryGetValue(c, out var b))
            {
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("bubble");
                if (c.config) el.AddToClassList("bubble--" + c.config.id.ToLowerInvariant());
                var text = new Label { pickingMode = PickingMode.Ignore };
                text.AddToClassList("bubble-text");
                var tail = new VisualElement { pickingMode = PickingMode.Ignore };
                tail.AddToClassList("bubble-tail");
                el.Add(text); el.Add(tail);
                _fx.Add(el);
                _bubbles[c] = b = new Bubble { el = el, text = text, tail = tail, c = c };
            }
            b.text.text = line;
            b.until = Time.unscaledTime + seconds;
            b.el.BringToFront();   // 하트·반짝이보다 위에 (글씨가 가려지지 않게)
            b.el.RemoveFromClassList("bubble--on");
            PlaceBubble(b);
            b.el.schedule.Execute(() => b.el.AddToClassList("bubble--on")).StartingIn(16);
            if (!string.IsNullOrEmpty(line)) Spoke?.Invoke(c);
        }

        void UpdateBubbles()
        {
            foreach (var b in _bubbles.Values)
            {
                if (!b.c) { b.el.RemoveFromClassList("bubble--on"); continue; }
                PlaceBubble(b);
                if (b.until > 0f && Time.unscaledTime > b.until)
                {
                    b.until = 0f;
                    b.el.RemoveFromClassList("bubble--on");
                }
            }
        }

        /// <summary>친구 사이 친밀도가 올랐다: 두 친구 머리 사이에서 하트가 떠오른다.</summary>
        void OnBondGained(string a, string b, int gain)
        {
            if (_fx == null || gain <= 0) return;
            CharacterController2D ca = null, cb = null;
            foreach (var c in CharacterController2D.All) { if (c.config.id == a) ca = c; else if (c.config.id == b) cb = c; }
            if (!ca || !cb) return;
            Vector2 mid = (WorldToPanel(ca.HeadWorld) + WorldToPanel(cb.HeadWorld)) * 0.5f;
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("heart-fx"); el.AddToClassList("heart-fx--bond");
            if (heartIcon) el.style.backgroundImage = new StyleBackground(heartIcon);
            el.style.opacity = 0f;
            _fx.Add(el);
            _floaters.Add(new Floater { el = el, c = null, offset = mid + new Vector2(0f, -30f), drift = new Vector2(0f, -150f), t = -0.2f, dur = 1.6f, startScale = 0.4f, endScale = 1.15f });
        }

        void SpawnHeart(CharacterController2D c, float delay)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("heart-fx");
            if (heartIcon) el.style.backgroundImage = new StyleBackground(heartIcon);
            el.style.opacity = 0f;
            _fx.Add(el);
            _hearts.Add(new Heart { el = el, c = c, t = -delay, dur = 1.1f, drift = new Vector2(Random.Range(-70f, 70f), -Random.Range(150f, 210f)) });
        }

        void UpdateHearts()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _hearts.Count - 1; i >= 0; i--)
            {
                var h = _hearts[i];
                h.t += dt;
                if (h.t < 0f) continue;
                float k = Mathf.Clamp01(h.t / h.dur);
                Vector2 head = h.c ? WorldToPanel(h.c.HeadWorld) : Vector2.zero;
                Vector2 pos = head + new Vector2(h.drift.x * k + Mathf.Sin(k * Mathf.PI * 3f) * 14f, 10f + h.drift.y * (1f - (1f - k) * (1f - k)));
                float s = k < 0.2f ? EaseOutBack(k / 0.2f) : 1f;
                h.el.style.left = pos.x; h.el.style.top = pos.y;
                h.el.style.scale = new Scale(new Vector3(s, s, 1f));
                h.el.style.opacity = k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f;
                if (k >= 1f) { h.el.RemoveFromHierarchy(); _hearts.RemoveAt(i); }
            }
        }

        // ---------- 머리 위 상태: 감정 · 생각 풍선 · 잠 ----------

        Sprite EmotionIcon(Emotion e) => e switch
        {
            Emotion.Joy or Emotion.Expect => emoHappy,
            Emotion.Angry or Emotion.Sulky => emoAngry,
            Emotion.Worry or Emotion.Embarrassed => emoSad,
            _ => null,
        };

        Sprite CategoryIcon(BehaviorCategory cat) => cat switch
        {
            BehaviorCategory.Rest => actSleep,
            BehaviorCategory.Eat => actTea,
            BehaviorCategory.HobbyQuiet => actRead,
            BehaviorCategory.HobbyActive or BehaviorCategory.Music => actMusic,
            _ => actWalk,
        };

        Sprite NeedIcon(NeedType n) => n switch
        {
            NeedType.Fullness => actTea,
            NeedType.Rest => actSleep,
            NeedType.Play => actMusic,
            _ => actWalk,
        };

        void OnEmotionChanged(CharacterController2D c, Emotion e)
        {
            var icon = EmotionIcon(e);
            if (icon) ShowStatus(c, icon, false, 2.6f);
        }

        void OnHeadingTo(CharacterController2D c, BehaviorData b)
        {
            if (!b || Time.unscaledTime < _nextThought.GetValueOrDefault(c)) return;
            if (StatusOf(c) == "emo") return;   // 감정이 먼저
            var icon = CategoryIcon(b.category);
            if (!icon) return;
            _nextThought[c] = Time.unscaledTime + thoughtCooldown;
            ShowStatus(c, icon, true, 2.4f);
        }

        /// <summary>머리 옆 상태 아이콘. 생각 풍선이면 풍선 안에 행동 아이콘을 담는다.</summary>
        public void ShowStatus(CharacterController2D c, Sprite icon, bool thought, float seconds)
        {
            if (_fx == null || !c) return;
            if (!_status.TryGetValue(c, out var st))
            {
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("status");
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("status-icon");
                el.Add(ic);
                _fx.Add(el);
                _status[c] = st = new Status { el = el, icon = ic, c = c };
            }
            st.thought = thought;
            st.el.EnableInClassList("status--thought", thought);
            st.el.style.backgroundImage = thought && thoughtBubble ? new StyleBackground(thoughtBubble) : new StyleBackground(StyleKeyword.None);
            st.icon.style.backgroundImage = new StyleBackground(icon);
            st.until = Time.unscaledTime + seconds;
            st.el.RemoveFromClassList("status--on");
            PlaceStatus(st);
        }

        void UpdateStatus()
        {
            float now = Time.unscaledTime;
            bool deco = DecorateMode.I && DecorateMode.I.Active;
            foreach (var st in _status.Values)
            {
                if (!st.c) { st.el.RemoveFromClassList("status--on"); continue; }
                PlaceStatus(st);
                // 말풍선이 떠 있거나 꾸미기 중이면 잠깐 숨긴다
                bool talking = _bubbles.TryGetValue(st.c, out var b) && b.until > now;
                bool on = st.until > now && !talking && !deco;
                st.el.EnableInClassList("status--on", on);
            }

            if (deco) return;
            foreach (var c in CharacterController2D.All)
            {
                // 잠: Z가 하나씩 떠오른다
                if (c.IsSleeping && now >= _nextZ.GetValueOrDefault(c))
                {
                    _nextZ[c] = now + 1.1f;
                    SpawnZ(c);
                }
            }

            // 욕구가 낮은 친구는 가끔 생각 풍선으로 알린다
            if (now < _nextNeedCheck) return;
            _nextNeedCheck = now + 3f;
            foreach (var c in CharacterController2D.All)
            {
                if (c.IsSleeping || c.CurrentPhase == CharacterController2D.Phase.Interacting || StatusOf(c) != null) continue;
                if (now < _nextThought.GetValueOrDefault(c)) continue;
                NeedType low = NeedType.Fullness; float lowV = float.MaxValue;
                foreach (NeedType n in System.Enum.GetValues(typeof(NeedType)))
                {
                    float v = c.State.GetNeed(n);
                    if (v < lowV) { lowV = v; low = n; }
                }
                if (lowV >= lowNeedThreshold) continue;
                var icon = NeedIcon(low);
                if (!icon) continue;
                _nextThought[c] = now + thoughtCooldown * 2f;
                ShowStatus(c, icon, true, 2.8f);
            }
        }

        void PlaceStatus(Status st)
        {
            var p = WorldToPanel(st.c.HeadWorld);
            float w = st.el.resolvedStyle.width;
            st.el.style.left = ClampX(p.x + 78f, w);   // 머리 오른쪽 위 (말풍선 자리를 비켜 준다)
            st.el.style.top = p.y + 10f;
        }

        void SpawnZ(CharacterController2D c)
        {
            var el = new Label("Z") { pickingMode = PickingMode.Ignore };
            el.AddToClassList("zzz");
            el.AddToClassList("bold");
            el.style.opacity = 0f;
            _fx.Add(el);
            _floaters.Add(new Floater { el = el, c = c, offset = new Vector2(46f, 30f), drift = new Vector2(Random.Range(40f, 70f), -130f), dur = 2.0f, startScale = 0.5f, endScale = 1.15f });
        }

        void UpdateFloaters()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.t += dt;
                if (f.t < 0f) continue;
                float k = Mathf.Clamp01(f.t / f.dur);
                Vector2 head = f.c ? WorldToPanel(f.c.HeadWorld) : Vector2.zero;
                float e = 1f - (1f - k) * (1f - k);
                Vector2 pos = head + f.offset + new Vector2(f.drift.x * e + Mathf.Sin(k * Mathf.PI * 2f) * 10f, f.drift.y * e);
                float s = Mathf.Lerp(f.startScale, f.endScale, e);
                if (f.el is Label) pos.x = ClampX(pos.x, f.el.resolvedStyle.width);   // 글씨는 화면 안에
                f.el.style.left = pos.x; f.el.style.top = pos.y;
                f.el.style.scale = new Scale(new Vector3(s, s, 1f));
                if (f.spin != 0f) f.el.style.rotate = new Rotate(f.spin * k);
                f.el.style.opacity = k < 0.15f ? k / 0.15f : k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f;
                if (k >= 1f) { f.el.RemoveFromHierarchy(); _floaters.RemoveAt(i); }
            }
        }

        // ---------- 선물 ----------

        class GiftFly { public VisualElement el; public CharacterController2D c; public Vector2 from; public float t, dur; }
        readonly List<GiftFly> _giftFlies = new List<GiftFly>();
        public int ActiveGiftFlies => _giftFlies.Count;

        void OnGiftSent(CharacterController2D c, GiftData g)
        {
            if (_fx == null) return;
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("gift-fly");
            if (giftBoxIcon) el.style.backgroundImage = new StyleBackground(giftBoxIcon);
            _fx.Add(el);
            // 화면 아래(플레이어 손)에서 친구 머리로
            Vector2 from = new Vector2(_fx.layout.width * 0.5f, _fx.layout.height - 260f);
            float dur = GiftSystem.I ? GiftSystem.I.travelSeconds : 0.6f;
            _giftFlies.Add(new GiftFly { el = el, c = c, from = from, dur = dur });
            FxSound?.Invoke("gift_send");
        }

        void UpdateGiftFlies()
        {
            for (int i = _giftFlies.Count - 1; i >= 0; i--)
            {
                var f = _giftFlies[i];
                f.t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(f.t / f.dur);
                Vector2 to = f.c ? WorldToPanel(f.c.HeadWorld) + new Vector2(0f, 40f) : f.from;
                float e = k * k * (3f - 2f * k);
                Vector2 pos = Vector2.Lerp(f.from, to, e) + new Vector2(0f, -Mathf.Sin(k * Mathf.PI) * 220f);   // 포물선
                float s = Mathf.Lerp(1.1f, 0.7f, e);
                f.el.style.left = pos.x; f.el.style.top = pos.y;
                f.el.style.scale = new Scale(new Vector3(s, s, 1f));
                f.el.style.rotate = new Rotate(Mathf.Sin(k * Mathf.PI * 2f) * 18f);
                if (k >= 1f) { f.el.RemoveFromHierarchy(); _giftFlies.RemoveAt(i); }
            }
        }

        void OnGiftReceived(CharacterController2D c, GiftData g, GiftResult r)
        {
            if (_fx == null || !c) return;
            if (!string.IsNullOrEmpty(r.line)) ShowBubble(c, r.line, 3f);   // 받는 포즈 → 반응 포즈 동안 계속
            for (int i = 0; i < r.hearts; i++) SpawnHeart(c, 0.25f + i * 0.15f);
            // 상자가 열리듯 반짝 (아주 좋아하면 크게)
            int n = r.counted && r.level == GiftLevel.Loved ? 8 : 4;
            Vector2 head = WorldToPanel(c.HeadWorld);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("sparkle-fx");
                if (n < 8) el.AddToClassList("sparkle-fx--small");
                if (sparkleIcon) el.style.backgroundImage = new StyleBackground(sparkleIcon);
                el.style.opacity = 0f;
                _fx.Add(el);
                float rr = n == 8 ? Random.Range(150f, 200f) : Random.Range(80f, 120f);
                _floaters.Add(new Floater { el = el, c = c, offset = new Vector2(0f, 40f), drift = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f) * rr, dur = 0.9f, startScale = 0.3f, endScale = 1f, spin = Random.Range(-180f, 180f) });
            }
            if (r.affection > 0)
            {
                var lbl = new Label($"호감도 +{r.affection}") { pickingMode = PickingMode.Ignore };
                lbl.AddToClassList("aff-pop"); lbl.AddToClassList("bold");
                lbl.style.opacity = 0f;
                _fx.Add(lbl);
                // 말풍선·하트와 겹치지 않게 몸 옆에서 조금만 떠오른다
                _floaters.Add(new Floater { el = lbl, c = c, offset = new Vector2(-170f, 130f), drift = new Vector2(0f, -50f), t = -0.3f, dur = 1.8f });
            }
            if (_bubbles.TryGetValue(c, out var bb)) bb.el.BringToFront();   // 대사가 맨 위
            FxSound?.Invoke(r.level == GiftLevel.Loved && r.counted ? "gift_loved" : "gift_received");
        }

        // ---------- 먼지 치우기 ----------

        void OnDustCleared(Vector3 world, int reward, int combo)
        {
            if (_fx == null) return;
            // 퐁: 작은 반짝이가 흩어진다
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("sparkle-fx");
                el.AddToClassList("sparkle-fx--small");
                if (sparkleIcon) el.style.backgroundImage = new StyleBackground(sparkleIcon);
                el.style.opacity = 0f;
                _fx.Add(el);
                _floaters.Add(new Floater { el = el, c = null, offset = WorldToPanel(world), drift = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(70f, 110f), dur = 0.6f, startScale = 0.4f, endScale = 0.9f, spin = Random.Range(-200f, 200f) });
            }
            FxSound?.Invoke("dust_clear");
            if (reward <= 0) return;
            var fly = new VisualElement { pickingMode = PickingMode.Ignore };
            fly.AddToClassList("fly");
            fly.AddToClassList("fly--small");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("fly-icon");
            if (sandIcon) icon.style.backgroundImage = new StyleBackground(sandIcon);
            bool comboOn = DustManager.I && DustManager.I.balance && combo >= DustManager.I.balance.dustComboFrom;
            var label = new Label(comboOn ? $"+{reward} 콤보 {combo}!" : $"+{reward}") { pickingMode = PickingMode.Ignore };
            label.AddToClassList("fly-label");
            label.AddToClassList("bold");
            fly.Add(icon); fly.Add(label);
            if (comboOn) fly.AddToClassList("fly--bonus");
            fly.style.opacity = 0f;
            _fx.Add(fly);
            _flies.Add(new Fly { el = fly, amount = reward, hasWorld = true, world = world + new Vector3(0f, 0.2f, 0f) });
            _inFlight += reward;
            if (combo >= 2) FxSound?.Invoke("dust_combo_" + Mathf.Min(combo, 8));   // 한 음씩 올라간다
        }

        void OnDustRemark(CharacterController2D c, string line) => ShowBubble(c, line, 3f);
        void OnSceneLine(CharacterController2D c, string line, float seconds) => ShowBubble(c, line, seconds);   // 친구끼리 장면

        /// <summary>다 치웠다: 방 가운데에서 반짝이가 크게 흩어진다.</summary>
        void OnDustAllCleared(int peak)
        {
            if (_fx == null) return;
            Vector2 center = WorldToPanel(new Vector3(0f, -1.5f, 0f));
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("sparkle-fx");
                if (sparkleIcon) el.style.backgroundImage = new StyleBackground(sparkleIcon);
                el.style.opacity = 0f;
                _fx.Add(el);
                _floaters.Add(new Floater { el = el, c = null, offset = center, drift = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(180f, 320f), dur = 1.1f, startScale = 0.5f, endScale = 1.2f, spin = Random.Range(-240f, 240f) });
            }
            FxSound?.Invoke("sparkle_buff");
        }

        void OnGradeChanged(int from, int to)
        {
            _roomBumpUntil = Time.unscaledTime + 0.6f;
            FxSound?.Invoke(to > from ? "room_up" : "room_down");
        }

        /// <summary>오프라인 보상: 화면 가운데에서 모래알 여러 개가 표시줄로 날아간다.</summary>
        void OnOfflineClaimed(int amount)
        {
            if (_fx == null || amount <= 0) return;
            int n = Mathf.Clamp(amount / 100 + 3, 3, 8);
            int each = amount / n, rest = amount - each * n;
            float w = Root.layout.width, h = Root.layout.height;
            for (int i = 0; i < n; i++)
            {
                int a = each + (i == 0 ? rest : 0);
                var fly = new VisualElement { pickingMode = PickingMode.Ignore };
                fly.AddToClassList("fly");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("fly-icon");
                if (sandIcon) icon.style.backgroundImage = new StyleBackground(sandIcon);
                fly.Add(icon);
                if (i == 0)
                {
                    var label = new Label($"+{amount:N0}") { pickingMode = PickingMode.Ignore };
                    label.AddToClassList("fly-label"); label.AddToClassList("bold");
                    fly.Add(label);
                }
                fly.style.opacity = 0f;
                _fx.Add(fly);
                var p = new Vector2(w * 0.5f + Random.Range(-160f, 160f), h * 0.5f + Random.Range(-60f, 120f));
                _flies.Add(new Fly { el = fly, amount = a, hasPanel = true, panel = p, delay = i * 0.08f });
                _inFlight += a;
            }
        }

        // ---------- 호감도 단계 상승 ----------

        void OnStageUp(CharacterController2D c, int from, int to)
        {
            _stageUps.RemoveAll(s => s.c == c);
            _stageUps.Add(new StageUpFx { c = c, stage = to });
        }

        void UpdateStageUps()
        {
            for (int i = _stageUps.Count - 1; i >= 0; i--)
            {
                var s = _stageUps[i];
                if (!s.c) { _stageUps.RemoveAt(i); continue; }
                s.waited += Time.unscaledDeltaTime;
                // 행동 중이면 끝날 때까지 기다린다 (최대 20초). 자는 친구는 깨우지 않는다
                bool busy = s.c.CurrentPhase == CharacterController2D.Phase.Interacting || s.c.IsSleeping || s.c.IsReacting;
                if (busy && s.waited < 20f) continue;
                if (DecorateMode.I && DecorateMode.I.Active) continue;
                _stageUps.RemoveAt(i);
                PlayStageUp(s.c, s.stage);
            }
        }

        /// <summary>단계 상승 연출: 선물·자랑 포즈 + 반짝이 + 하트 업 + 대사.</summary>
        public void PlayStageUp(CharacterController2D c, int stage)
        {
            if (_fx == null || !c) return;
            var cfg = c.config;
            if (!c.IsSleeping) c.PlayReaction(cfg.stageUpPose, MotionType.Squash, 2.2f, squish: true);
            var lines = cfg.stageUpLines;
            if (lines != null && lines.Length > 0) ShowBubble(c, lines[Random.Range(0, lines.Length)]);

            // 반짝이: 머리 둘레로 퍼진다
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("sparkle-fx");
                if (sparkleIcon) el.style.backgroundImage = new StyleBackground(sparkleIcon);
                el.style.opacity = 0f;
                _fx.Add(el);
                float r = Random.Range(150f, 210f);
                _floaters.Add(new Floater { el = el, c = c, offset = new Vector2(0f, 40f), drift = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f), t = -i * 0.03f, dur = 1.1f, startScale = 0.3f, endScale = 1f, spin = Random.Range(-160f, 160f) });
            }
            // 하트 업: 크게 떠올라 사라진다
            var up = new VisualElement { pickingMode = PickingMode.Ignore };
            up.AddToClassList("heartup-fx");
            if (heartUpIcon) up.style.backgroundImage = new StyleBackground(heartUpIcon);
            up.style.opacity = 0f;
            _fx.Add(up);
            _floaters.Add(new Floater { el = up, c = c, offset = new Vector2(0f, -20f), drift = new Vector2(0f, -170f), t = -0.15f, dur = 1.8f, startScale = 0.4f, endScale = 1.1f });
            for (int i = 0; i < 3; i++) SpawnHeart(c, 0.3f + i * 0.15f);
            FxSound?.Invoke("stage_up");
        }

        // ---------- 좌표 ----------

        /// <summary>말풍선은 화면 밖으로 나가지 않게 좌우로 밀고, 꼬리는 계속 머리를 가리키게 한다.</summary>
        void PlaceBubble(Bubble b)
        {
            var p = WorldToPanel(b.c.HeadWorld);
            float w = b.el.resolvedStyle.width;
            float x = ClampX(p.x, w);
            b.el.style.left = x;
            b.el.style.top = p.y - 26f;
            if (!float.IsNaN(w) && w > 0f)
                b.tail.style.left = Mathf.Clamp(w * 0.5f + (p.x - x), 40f, w - 40f);
        }

        /// <summary>가운데 기준 x를 화면 안쪽 여백(24) 안으로.</summary>
        float ClampX(float centerX, float width)
        {
            float W = _fx.layout.width;
            if (float.IsNaN(width) || width <= 0f || float.IsNaN(W) || W <= 0f) return centerX;
            float half = width * 0.5f + 24f;
            return half * 2f >= W ? W * 0.5f : Mathf.Clamp(centerX, half, W - half);
        }

        Vector2 WorldToPanel(Vector3 world)
        {
            var cam = Camera.main;
            if (!cam || Root?.panel == null) return Vector2.zero;
            Vector3 s = cam.WorldToScreenPoint(world);
            var panelPos = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(s.x, Screen.height - s.y));
            return _fx.WorldToLocal(panelPos);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
