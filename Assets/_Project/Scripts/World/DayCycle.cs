using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SandFriends
{
    /// <summary>창문·조명에 쓰는 시간대 (그림 순서와 같다). 행동 쪽 TimeOfDay(4단계)와는 따로 둔다.</summary>
    public enum DayPhase { Dawn, Morning, Midday, Evening, Night }

    /// <summary>
    /// 시간대별 방 모습: 창밖 풍경, 방 조명(전역 2D 조명의 색·밝기), 어두워지면 저절로 켜지는 스탠드 불빛.
    /// 조명은 모두 따뜻한 쪽으로: 밤에도 푸르게 식지 않고 어둑한 호박빛, 켜진 스탠드가 방 전체를 조금 데운다.
    /// 시각은 GameClock(기기 시각 연동)을 따른다. 시간대가 바뀔 때는 blendHours 동안 부드럽게 넘어간다.
    /// 창문 종류는 RoomTheme에서 고른다.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle I { get; private set; }

        [Header("창문 (방에 그리는 곳)")]
        public SpriteRenderer frameRenderer;
        [Tooltip("지난 시간대 풍경")]
        public SpriteRenderer glassFrom;
        [Tooltip("새 시간대 풍경 (넘어가는 동안 위에 겹쳐 서서히 나타남)")]
        public SpriteRenderer glassTo;

        [Header("시간대")]
        [Tooltip("시간대가 시작하는 시각 (새벽·아침·한낮·저녁·밤)")]
        public float[] phaseStart = { 5f, 7f, 10.5f, 16.5f, 19f };
        [Tooltip("시간대가 넘어가는 데 걸리는 게임 시간(시간)")]
        public float blendHours = 1f;
        public string[] phaseNames = { "새벽", "아침", "한낮", "저녁", "밤" };
        [Tooltip("시간대별 바깥 풍경 (상단 시간 표시용)")]
        public Sprite[] views;

        [Header("방 조명 (시간대별)")]
        [Tooltip("방 조명 색 (새벽·아침·한낮·저녁·밤). 모두 빨강 ≥ 파랑인 따뜻한 색")]
        public Color[] lightColors =
        {
            new Color(1.00f, 0.88f, 0.84f),   // 새벽: 복숭앗빛
            new Color(1.00f, 0.96f, 0.88f),   // 아침: 크림빛 햇살
            new Color(1.00f, 0.99f, 0.95f),   // 한낮: 따뜻한 흰빛
            new Color(1.00f, 0.82f, 0.64f),   // 저녁: 노을 호박빛
            new Color(0.80f, 0.70f, 0.72f),   // 밤: 어둑한 장밋빛 (푸르게 식히지 않는다)
        };
        [Tooltip("방 밝기 (전역 조명 세기, 시간대별)")]
        public float[] lightIntensity = { 0.80f, 0.96f, 1.00f, 0.84f, 0.50f };

        [Header("스탠드 (조명 가구)")]
        [Tooltip("방 밝기가 이보다 어두우면 스탠드가 저절로 켜진다")]
        public float lampOnBelow = 0.9f;
        [Tooltip("막 켜질 때의 세기 (어스름)")]
        public float lampMin = 0.55f;
        [Tooltip("가장 어두울 때(밤)의 세기")]
        public float lampMax = 1.15f;
        public Color lampColor = new Color(1f, 0.76f, 0.46f);
        public float lampRadius = 2.8f;
        [Tooltip("켜질 때 페이드 (실제 초)")]
        public float lampFadeOn = 0.8f;
        [Tooltip("꺼질 때 페이드 (실제 초)")]
        public float lampFadeOff = 1.6f;
        [Tooltip("스탠드마다 켜지는 순간을 조금씩 어긋나게 (실제 초, 최대)")]
        public float lampStagger = 1.2f;
        [Tooltip("켜진 스탠드가 방 전체 색을 스탠드 빛 쪽으로 데우는 정도 (스탠드 2개 이상이면 최대)")]
        public float lampWarmFill = 0.28f;
        [Tooltip("켜진 스탠드가 방 밝기에 더하는 양 (스탠드 2개 이상이면 최대)")]
        public float lampBrightnessBoost = 0.14f;
        [Tooltip("방 배경 바깥(카메라 바탕색)도 조명색으로 물들인다")]
        public Camera roomCamera;

        public DayPhase Phase { get; private set; }
        /// <summary>넘어가는 중이면 이전 시간대, 아니면 Phase와 같다.</summary>
        public DayPhase FromPhase { get; private set; }
        /// <summary>FromPhase → Phase 진행도 (0..1, 1이면 다 넘어감).</summary>
        public float Blend { get; private set; } = 1f;
        /// <summary>시간대 조명 색 (스탠드 빛을 넣기 전).</summary>
        public Color LightColor { get; private set; } = Color.white;
        /// <summary>시간대 방 밝기 (스탠드 빛을 넣기 전).</summary>
        public float Brightness { get; private set; } = 1f;
        /// <summary>실제로 방에 비추는 색: 시간대 색 + 켜진 스탠드의 따뜻한 빛.</summary>
        public Color RoomColor { get; private set; } = Color.white;
        /// <summary>실제로 방에 비추는 밝기 (전역 조명 세기).</summary>
        public float RoomBrightness { get; private set; } = 1f;
        /// <summary>지금 밝기에서 스탠드가 켜질 세기 (0이면 꺼짐). 각 스탠드는 페이드하며 이 값까지 간다.</summary>
        public float LampLevel { get; private set; }
        /// <summary>켜진 스탠드 빛의 합 (스탠드 하나가 최대 세기면 1).</summary>
        public float LampGlow { get; private set; }
        public string PhaseName => phaseNames != null && (int)Phase < phaseNames.Length ? phaseNames[(int)Phase] : Phase.ToString();
        public Sprite PhaseView => views != null && (int)Phase < views.Length ? views[(int)Phase] : null;

        /// <summary>(이전, 새) 시간대.</summary>
        public static event Action<DayPhase, DayPhase> PhaseChanged;
        /// <summary>방이 어두워져 스탠드가 켜져야 할 때(true) / 밝아져 꺼져야 할 때(false). 친구가 직접 켜러 갈 수 있다 (HoldLampSwitch).</summary>
        public static event Action<bool> LampsWanted;
        /// <summary>스탠드 하나가 실제로 딸깍 켜지거나(true) 꺼진(false) 순간 (스위치 소리). 처음 켤 때·시간 건너뛰기에는 안 온다.</summary>
        public static event Action<bool> LampSwitched;

        /// <summary>지금 시간대가 시작하고 지난 시간 (게임 시간).</summary>
        public float HoursIntoPhase => phaseStart != null && (int)Phase < phaseStart.Length ? Mathf.Repeat(CurrentHour() - phaseStart[(int)Phase], 24f) : 0f;

        /// <summary>스탠드 켜고 끄기를 잠깐 멈춘다 (친구가 켜러 가는 동안). 시간이 지나거나 Release하면 평소대로.</summary>
        public void HoldLampSwitch(float realSeconds) => _holdUntil = Time.unscaledTime + realSeconds;
        public void ReleaseLampSwitch() => _holdUntil = 0f;
        public bool LampSwitchHeld => Time.unscaledTime < _holdUntil;
        float _holdUntil;
        bool _lastWant;

        Light2D _global;
        Color _camBase;
        bool _started;

        class Lamp { public Light2D light; public bool on, clicked; public float delay, level; }
        readonly Dictionary<Furniture, Lamp> _lamps = new Dictionary<Furniture, Lamp>();
        readonly List<Furniture> _gone = new List<Furniture>();

        void Awake()
        {
            I = this;
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
                if (l.lightType == Light2D.LightType.Global) { _global = l; break; }
            if (roomCamera) _camBase = roomCamera.backgroundColor;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void OnEnable()
        {
            if (RoomTheme.I) RoomTheme.I.Changed += ApplyWindow;
        }

        void OnDisable()
        {
            if (RoomTheme.I) RoomTheme.I.Changed -= ApplyWindow;
        }

        void Start()
        {
            if (RoomTheme.I) { RoomTheme.I.Changed -= ApplyWindow; RoomTheme.I.Changed += ApplyWindow; }
            Tick(true);   // 밤에 켜면 스탠드가 이미 켜져 있다
        }

        void LateUpdate() => Tick();

        float CurrentHour()
        {
            if (!GameClock.I) return 12f;
            var n = GameClock.I.Now;
            return n.Hour + n.Minute / 60f + n.Second / 3600f;
        }

        /// <summary>
        /// 지금 시각으로 다시 계산해 그린다 (테스트·디버그에서 시각을 옮긴 뒤 부르면 된다).
        /// instant면 스탠드가 페이드 없이 바로 켜지고 꺼진다.
        /// </summary>
        public void Tick(bool instant = false)
        {
            var (from, to, t) = Evaluate(CurrentHour(), phaseStart, blendHours);
            var was = Phase;
            FromPhase = from; Phase = to; Blend = t;
            LightColor = Color.Lerp(At(lightColors, from, Color.white), At(lightColors, to, Color.white), t);
            Brightness = Mathf.Lerp(At(lightIntensity, from, 1f), At(lightIntensity, to, 1f), t);
            LampLevel = LampLevelFor(Brightness);
            ApplyWindow();
            UpdateLamps(instant);
            // 켜진 스탠드가 방을 데운다: 색은 스탠드 빛 쪽으로, 밝기는 조금 더
            float fill = Mathf.Clamp01(LampGlow / 2f);
            RoomColor = Color.Lerp(LightColor, lampColor, lampWarmFill * fill);
            RoomBrightness = Brightness + lampBrightnessBoost * fill;
            if (_global) { _global.color = RoomColor; _global.intensity = RoomBrightness; }
            if (roomCamera) roomCamera.backgroundColor = _camBase * RoomColor * Mathf.Min(1f, RoomBrightness);
            if (_started && was != Phase) PhaseChanged?.Invoke(was, Phase);
            _started = true;
        }

        /// <summary>시각 → (이전 시간대, 지금 시간대, 넘어간 정도). 시간대가 시작하고 blendHours 동안 넘어간다.</summary>
        public static (DayPhase from, DayPhase to, float t) Evaluate(float hour, float[] starts, float blendHours)
        {
            int n = starts.Length;
            hour = Mathf.Repeat(hour, 24f);
            int p = n - 1;   // 첫 시작 전(새벽 전)은 마지막 시간대(밤)
            for (int i = 0; i < n; i++) if (hour >= starts[i]) p = i;
            float elapsed = Mathf.Repeat(hour - starts[p], 24f);
            if (blendHours > 0f && elapsed < blendHours)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / blendHours);
                return ((DayPhase)((p + n - 1) % n), (DayPhase)p, t);
            }
            return ((DayPhase)p, (DayPhase)p, 1f);
        }

        static T At<T>(T[] a, DayPhase p, T fallback) => a != null && (int)p < a.Length ? a[(int)p] : fallback;

        public static Sprite GlassFor(RoomTheme.WindowOption w, DayPhase p) =>
            w != null && w.glass != null && (int)p < w.glass.Length ? w.glass[(int)p] : null;

        void ApplyWindow()
        {
            var w = RoomTheme.I ? RoomTheme.I.CurrentWindow : null;
            if (frameRenderer) { frameRenderer.sprite = w?.tile; frameRenderer.enabled = w != null && w.tile; }
            if (glassFrom)
            {
                glassFrom.sprite = GlassFor(w, Blend < 1f ? FromPhase : Phase);
                glassFrom.enabled = glassFrom.sprite;
            }
            if (glassTo)
            {
                bool blending = Blend < 1f;
                glassTo.sprite = GlassFor(w, Phase);
                glassTo.enabled = blending && glassTo.sprite;
                var c = glassTo.color; c.a = blending ? Blend : 0f; glassTo.color = c;
            }
        }

        // ---------- 어두워지면 켜지는 스탠드 ----------

        /// <summary>방 밝기 → 스탠드 세기: lampOnBelow보다 어두우면 켜지고, 가장 어두울수록 lampMax까지.</summary>
        public float LampLevelFor(float brightness)
        {
            if (brightness >= lampOnBelow) return 0f;
            float darkest = lightIntensity != null && lightIntensity.Length > 0 ? Mathf.Min(lightIntensity) : 0.5f;
            float k = Mathf.InverseLerp(lampOnBelow, Mathf.Min(darkest, lampOnBelow - 0.01f), brightness);
            return Mathf.Lerp(lampMin, lampMax, k);
        }

        void UpdateLamps(bool instant)
        {
            var fm = FurnitureManager.I;
            if (fm)
                foreach (var f in fm.Placed)
                    if (f && f.data && f.data.nightLight && !_lamps.ContainsKey(f))
                        _lamps[f] = new Lamp { light = MakeLamp(f) };
            _gone.Clear();
            bool wantAny = LampLevel > 0.01f;
            if (wantAny != _lastWant)
            {
                _lastWant = wantAny;
                if (_started && !instant) LampsWanted?.Invoke(wantAny);   // 친구가 켜러 가면 여기서 HoldLampSwitch를 건다
            }
            bool held = LampSwitchHeld;
            float dt = Time.unscaledDeltaTime, glow = 0f;
            foreach (var kv in _lamps)
            {
                var lamp = kv.Value;
                if (!kv.Key || !lamp.light) { _gone.Add(kv.Key); continue; }
                bool want = LampLevel > 0.01f && kv.Key.gameObject.activeInHierarchy;
                if (held) want = lamp.on;   // 친구가 스위치에 닿을 때까지 그대로
                if (want && !lamp.on) { lamp.on = true; lamp.clicked = instant; lamp.delay = instant ? 0f : UnityEngine.Random.Range(0f, lampStagger); }   // 하나씩 딸깍
                else if (!want && lamp.on) { lamp.on = false; lamp.delay = 0f; if (!instant) LampSwitched?.Invoke(false); }
                if (lamp.delay > 0f) lamp.delay -= dt;
                if (lamp.on && !lamp.clicked && lamp.delay <= 0f) { lamp.clicked = true; LampSwitched?.Invoke(true); }
                float goal = lamp.on && lamp.delay <= 0f ? LampLevel : 0f;
                if (instant) lamp.level = goal;
                else
                {
                    float fade = goal > lamp.level ? lampFadeOn : lampFadeOff;
                    lamp.level = Mathf.MoveTowards(lamp.level, goal, (fade > 0f ? dt / fade : 1f) * Mathf.Max(lampMax, 0.01f));
                }
                lamp.light.intensity = lamp.level;
                lamp.light.enabled = lamp.level > 0.001f;
                lamp.light.transform.position = LampPoint(kv.Key);
                if (lampMax > 0f) glow += lamp.level / lampMax;
            }
            LampGlow = glow;
            foreach (var f in _gone) { if (_lamps.TryGetValue(f, out var l) && l.light) Destroy(l.light.gameObject); _lamps.Remove(f); }
        }

        /// <summary>이 스탠드가 켜져 있는지 (켜지는 중 포함).</summary>
        public bool IsLampOn(Furniture f) => f && _lamps.TryGetValue(f, out var l) && l.on;

        /// <summary>불빛 자리: 가구 그림 위쪽 (갓 부근).</summary>
        static Vector3 LampPoint(Furniture f)
        {
            var sr = f.GetComponent<SpriteRenderer>();
            if (!sr || !sr.sprite) return f.transform.position;
            var b = sr.bounds;
            if (f.data && f.data.onWall) return new Vector3(b.center.x, b.center.y, 0f);   // 벽등은 가운데가 빛난다
            return new Vector3(b.center.x, b.max.y - Mathf.Min(0.35f, b.size.y * 0.25f), 0f);
        }

        Light2D MakeLamp(Furniture f)
        {
            var go = new GameObject("NightLight_" + f.data.id);
            go.transform.SetParent(transform, false);
            go.transform.position = LampPoint(f);
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = lampColor;
            l.pointLightOuterRadius = lampRadius;
            l.pointLightInnerRadius = 0.3f;
            l.falloffIntensity = 0.55f;   // 가운데는 포근하게 밝고 가장자리는 부드럽게
            l.intensity = 0f;
            EnsureSortingLayers(l);
            return l;
        }

        /// <summary>코드로 만든 2D 조명은 비춰 줄 정렬 레이어가 비어 있을 수 있어 모든 레이어를 넣는다.</summary>
        static void EnsureSortingLayers(Light2D l)
        {
            var field = typeof(Light2D).GetField("m_ApplyToSortingLayers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field == null) return;
            var cur = field.GetValue(l) as int[];
            if (cur != null && cur.Length > 0) return;
            var layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
            field.SetValue(l, ids);
        }

        /// <summary>테스트용: 이 가구에 붙은 불빛.</summary>
        public Light2D LampOf(Furniture f) => f && _lamps.TryGetValue(f, out var l) ? l.light : null;
    }
}
