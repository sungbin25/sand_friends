using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>
    /// 타이틀 화면: 캐릭터가 차례로 날아 들어오고 로고가 튀어나온다 (ArtSource/Title_Motion_Preview.html 모션을 옮김).
    /// 화면을 누르면 친구들이 각자 들어온 방향으로 물러나고, 크림색으로 덮인 뒤 Home 씬으로 넘어간다.
    /// 등장 중에 누르면 등장을 끝 상태로 건너뛴다.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public class TitleController : MonoBehaviour
    {
        public string nextScene = "Home";
        public Sprite background, umong, mongzi, dam, logo;

        /// <summary>효과음 연결 지점: "arrive_umong", "arrive_dam", "arrive_mongzi", "logo", "tap", "leave".</summary>
        public event System.Action<string> Sound;

        public enum State { Intro, Ready, Leaving, Loading }
        public State Current { get; private set; } = State.Intro;

        // ---------- 키프레임 ----------
        enum Ease { Linear, Out, InOut, EaseOut, EaseIn, Back }

        struct Key
        {
            public float at;            // 0..1 (트랙 안 위치)
            public Vector2 move;        // 요소 크기 대비 %
            public float rot;           // 도
            public Vector2 scale;
            public float alpha;
            public Ease ease;           // 이 키에서 다음 키까지의 곡선
            public Key(float at, float mx, float my, float rot, float sx, float sy, Ease e, float alpha = 1f)
            { this.at = at; move = new Vector2(mx, my); this.rot = rot; scale = new Vector2(sx, sy); this.alpha = alpha; ease = e; }
        }

        struct Track
        {
            public float delay, duration; public Key[] keys; public string sound;
            public float End => delay + duration;
        }

        class Actor
        {
            public string name; public VisualElement el; public Sprite sprite;
            public float left, top, width; public Vector2 origin;    // 무대(3:4) 대비 %
            public Track arrive, leave;
        }

        static readonly Key Rest = new Key(1f, 0, 0, 0, 1, 1, Ease.Linear);

        Actor[] _actors;
        VisualElement _root, _stage, _prompt, _fade;
        PanelRenderer _renderer;
        int _version = -1;
        float _t;              // 현재 상태 안에서 흐른 시간 (ms)
        bool _leaveDone;
        int _readyFrames;      // UI가 준비된 뒤 그린 프레임 수 (등장은 몇 프레임 그린 뒤 시작)
        [Tooltip("등장 전 잠깐 멈춤 (ms): 첫 화면이 뜨자마자 친구들이 들어오지 않게")]
        public float introHoldMs = 300f;
        [Tooltip("한 프레임에 진행할 최대 시간 (ms): 기기에서 첫 프레임들이 길어도 등장을 건너뛰지 않고 그만큼 늦춘다")]
        public float maxStepMs = 50f;

        void Awake()
        {
            _renderer = GetComponent<PanelRenderer>();
            // 원본 HTML의 위치·크기·변형 원점과 키프레임 (translate %는 요소 자신의 크기 기준)
            _actors = new[]
            {
                new Actor { name = "umong", left = 11f, top = 2f, width = 84f, origin = new Vector2(50, 45),
                    arrive = new Track { delay = 180, duration = 890, sound = "arrive_umong", keys = new[] {
                        new Key(0f,   -9, -112, -11,  .97f, .97f, Ease.Out),
                        new Key(.71f,  0,    4,   2, 1.025f, .95f, Ease.InOut),
                        new Key(.88f,  0,   -1, -.5f, .993f, 1.015f, Ease.EaseOut), Rest } },
                    leave = new Track { delay = 160, duration = 620, keys = new[] {
                        new Key(0f,    0,    0,   0, 1, 1, Ease.EaseOut),
                        new Key(.28f,  0,    3,   2, 1.03f, .95f, Ease.EaseIn),
                        new Key(1f,   -9, -118, -11, .97f, .97f, Ease.Linear) } } },
                new Actor { name = "mongzi", left = 15.4f, top = 48.2f, width = 43f, origin = new Vector2(50, 75),
                    arrive = new Track { delay = 1410, duration = 920, sound = "arrive_mongzi", keys = new[] {
                        new Key(0f, -121, 58, -13, 1, .94f, Ease.Out),
                        new Key(.62f,  4, -10,  5, .98f, 1.035f, Ease.EaseIn),
                        new Key(.82f,  0,   2,  0, 1.045f, .96f, Ease.EaseOut), Rest } },
                    leave = new Track { delay = 0, duration = 600, keys = new[] {
                        new Key(0f,    0,  0,   0, 1, 1, Ease.EaseOut),
                        new Key(.28f,  3, -4,   4, .97f, 1.04f, Ease.EaseIn),
                        new Key(1f, -125, 62, -13, 1, .94f, Ease.Linear) } } },
                new Actor { name = "dam", left = 45f, top = 30.3f, width = 40f, origin = new Vector2(50, 60),
                    arrive = new Track { delay = 790, duration = 880, sound = "arrive_dam", keys = new[] {
                        new Key(0f,  148, -29, 20, 1, 1, Ease.Out),
                        new Key(.66f, -5,   4, -7, 1, 1, Ease.InOut),
                        new Key(.88f,  1,  -1,  2, 1, 1, Ease.EaseOut), Rest } },
                    leave = new Track { delay = 80, duration = 600, keys = new[] {
                        new Key(0f,    0,  0,  0, 1, 1, Ease.EaseOut),
                        new Key(.28f, -4,  2, -6, 1, 1, Ease.EaseIn),
                        new Key(1f,  152, -30, 20, 1, 1, Ease.Linear) } } },
                new Actor { name = "logo", left = 57.8f, top = 73.5f, width = 34.7f, origin = new Vector2(51, 70),
                    arrive = new Track { delay = 2140, duration = 620, sound = "logo", keys = new[] {
                        new Key(0f,   0, 12, 0, .76f, .76f, Ease.Out, 0f),
                        new Key(.67f, 0, -2, 0, 1.045f, 1.045f, Ease.InOut, 1f), Rest } },
                    leave = new Track { delay = 0, duration = 360, keys = new[] {
                        new Key(0f,   0, 0, 0, 1, 1, Ease.EaseOut, 1f),
                        new Key(.35f, 0, -3, 0, 1.06f, 1.06f, Ease.EaseIn, 1f),
                        new Key(1f,   0, 8, 0, .7f, .7f, Ease.Linear, 0f) } } },
            };
        }

        void OnEnable() => _renderer.RegisterUIReloadCallback(OnUIReload);
        void OnDisable() => _renderer.UnregisterUIReloadCallback(OnUIReload);

        void OnUIReload(PanelRenderer r, VisualElement root, int version)
        {
            if (version == _version) return;
            _version = version;
            _root = root;
            _stage = root.Q("title-stage");
            _prompt = root.Q("tap-prompt");
            _fade = root.Q("title-fade");
            var bg = root.Q("title-bg");
            if (_stage == null || bg == null)
            {
                Debug.LogError("[Title] Title.uxml elements not found: check the PanelRenderer's Source Asset");
                _root = null;
                return;
            }
            if (background) bg.style.backgroundImage = new StyleBackground(background);

            foreach (var a in _actors)
            {
                a.sprite = a.name switch { "umong" => umong, "mongzi" => mongzi, "dam" => dam, _ => logo };
                a.el = root.Q($"actor-{a.name}");
                if (a.sprite) a.el.style.backgroundImage = new StyleBackground(a.sprite);
                a.el.style.left = Length.Percent(a.left);
                a.el.style.top = Length.Percent(a.top);
                a.el.style.width = Length.Percent(a.width);
                a.el.style.transformOrigin = new TransformOrigin(Length.Percent(a.origin.x), Length.Percent(a.origin.y));
            }
            root.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            root.RegisterCallback<PointerDownEvent>(_ => OnTap());
            Layout();
            Apply();
        }

        // 무대는 화면 폭에 맞춘 3:4. 캐릭터 높이는 이미지 비율로 정한다 (USS에는 비율 고정이 없어서 코드로)
        void Layout()
        {
            if (_root == null) return;
            float w = _root.layout.width, h = _root.layout.height;
            if (float.IsNaN(w) || w <= 0f) return;
            float stageW = Mathf.Min(w, h * 0.75f), stageH = stageW * 4f / 3f;
            _stage.style.width = stageW;
            _stage.style.height = stageH;
            _stage.style.left = (w - stageW) * 0.5f;
            _stage.style.top = (h - stageH) * 0.45f;
            foreach (var a in _actors)
                if (a.sprite) a.el.style.height = stageW * a.width / 100f * a.sprite.rect.height / a.sprite.rect.width;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime * 1000f;
            if (Current == State.Intro)
            {
                // 폰에서는 장면이 뜬 직후 몇 프레임이 길다(그림 올리기). 그동안 시간이 흘러 등장이 끝나 버리지 않게:
                // UI가 준비되고 몇 프레임 그린 뒤부터 세고, 한 프레임은 최대 maxStepMs만 진행
                if (_root == null) return;
                if (_readyFrames < 3) { _readyFrames++; _t = -introHoldMs; Apply(); return; }
                dt = Mathf.Min(dt, maxStepMs);
            }
            float before = _t;
            _t += dt;

            switch (Current)
            {
                case State.Intro:
                    foreach (var a in _actors)
                        if (before < a.arrive.delay && _t >= a.arrive.delay) Sound?.Invoke(a.arrive.sound);
                    if (_t >= IntroEnd) GoReady();
                    break;
                case State.Ready:
                    if (_prompt != null)   // 천천히 깜빡이는 안내
                        _prompt.style.opacity = Mathf.Min(1f, _t / 400f) * (0.55f + 0.45f * (0.5f + 0.5f * Mathf.Cos(_t / 1000f * Mathf.PI * 1.6f)));
                    break;
                case State.Leaving:
                    if (_prompt != null) _prompt.style.opacity = Mathf.Max(0f, 1f - _t / 150f);
                    if (!_leaveDone && _t >= LeaveEnd)
                    {
                        _leaveDone = true;
                        StartCoroutine(FadeAndLoad());
                    }
                    break;
            }
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
                OnTap();
            Apply();
        }

        float IntroEnd { get { float e = 0; foreach (var a in _actors) e = Mathf.Max(e, a.arrive.End); return e; } }
        float LeaveEnd { get { float e = 0; foreach (var a in _actors) e = Mathf.Max(e, a.leave.End); return e; } }

        /// <summary>화면 터치: 등장 중이면 끝 상태로 건너뛰고, 준비 상태면 퇴장을 시작한다.</summary>
        public void OnTap()
        {
            if (Current == State.Intro) { GoReady(); return; }
            if (Current == State.Ready) Leave();
        }

        public void GoReady()
        {
            Current = State.Ready;
            _t = 0f;
        }

        public void Leave()
        {
            Sound?.Invoke("tap");
            Sound?.Invoke("leave");
            Current = State.Leaving;
            _t = 0f;
            _leaveDone = false;
        }

        IEnumerator FadeAndLoad()
        {
            PrologueController.FromTitle = true;   // 새 게임이면 Home에서 첫날 프롤로그를 재생
            var op = SceneManager.LoadSceneAsync(nextScene);
            if (op != null) op.allowSceneActivation = false;
            for (float f = 0f; f < 1f; f += Time.unscaledDeltaTime / 0.35f)
            {
                if (_fade != null) _fade.style.opacity = f;
                yield return null;
            }
            if (_fade != null) _fade.style.opacity = 1f;
            Current = State.Loading;
            if (op != null) op.allowSceneActivation = true;
            else Debug.LogError($"[Title] scene '{nextScene}' is not in Build Settings");
        }

        void Apply()
        {
            if (_root == null || _actors == null) return;
            foreach (var a in _actors)
            {
                Key k = Current switch
                {
                    State.Intro => Sample(a.arrive, _t),
                    State.Ready => Rest,
                    _ => Sample(a.leave, _t),
                };
                var s = a.el.style;
                s.translate = new Translate(Length.Percent(k.move.x), Length.Percent(k.move.y));
                s.rotate = new Rotate(new Angle(k.rot, AngleUnit.Degree));
                s.scale = new Scale(new Vector3(k.scale.x, k.scale.y, 1f));
                s.opacity = k.alpha;
            }
            if (Current == State.Intro && _prompt != null) _prompt.style.opacity = 0f;
        }

        static Key Sample(Track tr, float ms)
        {
            var keys = tr.keys;
            float u = Mathf.Clamp01((ms - tr.delay) / tr.duration);
            int i = 0;
            while (i < keys.Length - 2 && u > keys[i + 1].at) i++;
            var a = keys[i]; var b = keys[i + 1];
            float f = b.at > a.at ? Mathf.Clamp01((u - a.at) / (b.at - a.at)) : 1f;
            f = Evaluate(a.ease, f);
            return new Key(u, Mathf.LerpUnclamped(a.move.x, b.move.x, f), Mathf.LerpUnclamped(a.move.y, b.move.y, f),
                Mathf.LerpUnclamped(a.rot, b.rot, f), Mathf.LerpUnclamped(a.scale.x, b.scale.x, f), Mathf.LerpUnclamped(a.scale.y, b.scale.y, f),
                Ease.Linear, Mathf.LerpUnclamped(a.alpha, b.alpha, f));
        }

        // CSS 곡선: Out = cubic-bezier(.12,.68,.24,1) (원본 easeOut), ease-in-out / ease-out / ease-in 은 CSS 기본값
        static float Evaluate(Ease e, float x) => e switch
        {
            Ease.Out => Bezier(.12f, .68f, .24f, 1f, x),
            Ease.InOut => Bezier(.42f, 0f, .58f, 1f, x),
            Ease.EaseOut => Bezier(0f, 0f, .58f, 1f, x),
            Ease.EaseIn => Bezier(.42f, 0f, 1f, 1f, x),
            _ => x,
        };

        static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            float lo = 0f, hi = 1f, t = x;
            for (int i = 0; i < 20; i++)
            {
                float cx = Cubic(x1, x2, t);
                if (Mathf.Abs(cx - x) < 1e-4f) break;
                if (cx < x) lo = t; else hi = t;
                t = (lo + hi) * 0.5f;
            }
            return Cubic(y1, y2, t);
        }

        static float Cubic(float p1, float p2, float t)
        {
            float u = 1f - t;
            return 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t;
        }
    }
}
