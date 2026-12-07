using System.Collections.Generic;
using SandFriends.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SandFriends
{
    /// <summary>
    /// 효과음. 게임이 켜질 때 저절로 하나 생겨 장면이 바뀌어도 남는다.
    /// 소리 파일은 Resources/SFX/키.wav (키 = 코드가 부르는 이름, Docs/Design/SoundList.md).
    /// 소리를 부르는 곳:
    ///  - 이벤트 이름으로 부르는 곳: HomeUIController.UISound, HomeFxController.FxSound, TitleController.Sound, PrologueController.Sound
    ///  - 게임 이벤트를 직접 듣는 것: 말풍선(친구 옹알이), 친구 사이 하트·단계, 시간대, 조명 딸깍, 행동 시작(차·간식·물·비질·노래·춤·공)
    ///  - 계속 지켜보는 것: 레코드 플레이어 고리 소리, 자는 친구 코골이
    /// 크기는 GameSettings.SfxVolume을 따른다.
    /// 소리를 듣는 귀(AudioListener)도 이 물체에 붙어 있다. 장면(Title·Home)의 카메라에는 귀가 없어서,
    /// 이것이 없으면 효과음·배경음이 '재생 중'이어도 아무 소리가 나지 않는다 (빌드에서 소리가 안 나던 원인).
    /// 장면이 따로 귀를 가져오면 이쪽 귀는 꺼서 귀가 둘이 되지 않게 한다.
    /// </summary>
    public class SoundPlayer : MonoBehaviour
    {
        public static SoundPlayer I { get; private set; }

        const int Voices = 10;
        const float SameKeyGap = 0.05f;      // 같은 소리가 한 프레임에 여러 번 와도 한 번만 (모래알이 한꺼번에 도착할 때)
        const float VoiceGap = 0.35f;        // 한 친구의 옹알이 간격
        const float LoopFade = 0.8f;         // 레코드 고리 소리 켜고 끄는 시간

        /// <summary>키별 기본 크기 (1 = 원래 크기). 자주 겹치는 소리는 작게.</summary>
        static readonly Dictionary<string, float> Gain = new Dictionary<string, float>
        {
            { "sand_arrive", 0.45f }, { "sand_pop", 0.55f }, { "step", 0.5f }, { "snore", 0.45f },
            { "lamp_on", 0.7f }, { "lamp_off", 0.6f }, { "record_loop", 0.35f }, { "phase_chime", 0.7f },
            { "tea", 0.6f }, { "snack", 0.6f }, { "water", 0.6f }, { "sweep", 0.55f }, { "sing", 0.6f }, { "dance", 0.6f }, { "ball", 0.6f },
            { "voice_umong", 0.7f }, { "voice_mongzi", 0.7f }, { "voice_dam", 0.7f },
        };

        /// <summary>행동 포즈 → 시작할 때 나는 소리.</summary>
        static readonly Dictionary<string, string> BehaviorSound = new Dictionary<string, string>
        {
            { "tea", "tea" }, { "snack", "snack" }, { "water", "water" }, { "sweep", "sweep" }, { "dust", "sweep" },
            { "sing", "sing" }, { "dance", "dance" }, { "ball", "ball" },
        };

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, List<AudioClip>> _variants = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        readonly Dictionary<CharacterController2D, float> _nextSnore = new Dictionary<CharacterController2D, float>();
        AudioSource[] _pool;
        int _next;
        AudioSource _loop;
        AudioListener _ear;
        float _loopGoal, _loopLevel, _nextScan;

        HomeUIController _ui;
        HomeFxController _fx;
        TitleController _title;

        /// <summary>소리를 하나 냈다 (키). 진동·자막 같은 것을 붙일 때 쓴다.</summary>
        public static event System.Action<string> Played;
        public bool LoopPlaying => _loop && _loop.isPlaying && _loopLevel > 0f;
        public int ClipCount => _clips.Count;
        /// <summary>켜져 있는 귀(AudioListener)의 수. 소리가 들리려면 정확히 1이어야 한다.</summary>
        public static int ActiveListeners
        {
            get { int n = 0; foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) if (l.isActiveAndEnabled) n++; return n; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("SoundPlayer");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundPlayer>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            _ear = GetComponent<AudioListener>();
            if (!_ear) _ear = gameObject.AddComponent<AudioListener>();
            foreach (var c in Resources.LoadAll<AudioClip>("SFX"))
            {
                _clips[c.name] = c;
                // voice_dam, voice_dam_2 … → 'voice_dam' 묶음
                string baseKey = c.name;
                int u = baseKey.LastIndexOf('_');
                if (u > 0 && int.TryParse(baseKey.Substring(u + 1), out int num) && num > 1 && !baseKey.StartsWith("dust_combo")) baseKey = baseKey.Substring(0, u);
                if (!_variants.TryGetValue(baseKey, out var list)) _variants[baseKey] = list = new List<AudioClip>();
                list.Add(c);
            }
            _pool = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) _pool[i] = NewSource();
            _loop = NewSource();
            _loop.loop = true;

            SceneManager.sceneLoaded += OnSceneLoaded;
            PrologueController.Sound += Play;
            FriendBonds.Gained += OnBondGained;
            FriendBonds.StageUp += OnBondStageUp;
            DayCycle.PhaseChanged += OnPhaseChanged;
            DayCycle.LampSwitched += OnLampSwitched;
            CharacterController2D.BehaviorStarted += OnBehaviorStarted;
            GameSettings.Changed += OnSettingsChanged;
        }

        void OnDestroy()
        {
            if (I != this) return;
            I = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PrologueController.Sound -= Play;
            FriendBonds.Gained -= OnBondGained;
            FriendBonds.StageUp -= OnBondStageUp;
            DayCycle.PhaseChanged -= OnPhaseChanged;
            DayCycle.LampSwitched -= OnLampSwitched;
            CharacterController2D.BehaviorStarted -= OnBehaviorStarted;
            GameSettings.Changed -= OnSettingsChanged;
            Unhook();
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        // ---------- 장면마다 이벤트 이름 연결 ----------

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UpdateEar();
            Unhook();
            _ui = FindAnyObjectByType<HomeUIController>();
            _fx = FindAnyObjectByType<HomeFxController>();
            _title = FindAnyObjectByType<TitleController>();
            if (_ui) _ui.UISound += Play;
            if (_fx) { _fx.FxSound += Play; _fx.Spoke += OnSpoke; }
            if (_title) _title.Sound += Play;
            _nextSnore.Clear();
            _loopGoal = 0f;
        }

        /// <summary>장면에 다른 귀가 있으면 이쪽 귀를 끄고, 없으면 켠다.</summary>
        void UpdateEar()
        {
            if (!_ear) return;
            bool other = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                if (l != _ear && l.isActiveAndEnabled) { other = true; break; }
            _ear.enabled = !other;
        }

        void Unhook()
        {
            if (_ui) _ui.UISound -= Play;
            if (_fx) { _fx.FxSound -= Play; _fx.Spoke -= OnSpoke; }
            if (_title) _title.Sound -= Play;
            _ui = null; _fx = null; _title = null;
        }

        // ---------- 재생 ----------

        /// <summary>키 이름으로 한 번 재생. 같은 이름의 _2, _3 … 변형이 있으면 그중 하나를 고른다.</summary>
        public void Play(string key) => Play(key, 1f);

        public void Play(string key, float volume)
        {
            if (string.IsNullOrEmpty(key)) return;
            float vol = GameSettings.SfxVolume * volume * (Gain.TryGetValue(key, out var g) ? g : 1f);
            if (vol <= 0f) return;
            AudioClip clip = null;
            if (_variants.TryGetValue(key, out var list) && list.Count > 0) clip = list[Random.Range(0, list.Count)];
            else _clips.TryGetValue(key, out clip);
            if (!clip) return;
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(key, out var last) && now - last < SameKeyGap) return;
            _lastPlayed[key] = now;

            // 쉬고 있는 소리통을 먼저, 없으면 가장 오래된 것
            AudioSource src = null;
            for (int i = 0; i < _pool.Length && src == null; i++)
            {
                var s = _pool[(_next + i) % _pool.Length];
                if (!s.isPlaying) src = s;
            }
            if (src == null) src = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            src.pitch = key.StartsWith("voice_") ? Random.Range(0.95f, 1.06f) : 1f;
            src.PlayOneShot(clip, vol);
            Played?.Invoke(key);
        }

        // ---------- 게임 이벤트 ----------

        void OnSpoke(CharacterController2D c)
        {
            if (!c || !c.config) return;
            string key = "voice_" + c.config.id.ToLowerInvariant();
            if (!_variants.ContainsKey(key)) return;
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(key, out var last) && now - last < VoiceGap) return;
            Play(key);
        }

        void OnBondGained(string a, string b, int gain) { if (gain > 0) Play("bond_heart"); }
        void OnBondStageUp(string a, string b, int stage) => Play("toast");
        void OnPhaseChanged(DayPhase from, DayPhase to) => Play("phase_chime");
        void OnLampSwitched(bool on) => Play(on ? "lamp_on" : "lamp_off");

        void OnBehaviorStarted(CharacterController2D c, BehaviorData b)
        {
            if (b && BehaviorSound.TryGetValue(b.poseKey ?? "", out var key)) Play(key);
        }

        void OnSettingsChanged() { if (_loop) _loop.volume = LoopVolume(); }

        float LoopVolume() => GameSettings.SfxVolume * Gain["record_loop"] * _loopLevel;

        // ---------- 계속 나는 소리 ----------

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _nextScan)
            {
                _nextScan = now + 0.4f;
                Scan(now);
            }
            // 레코드 고리 소리: 켜고 끌 때 부드럽게
            if (_loop && _clips.TryGetValue("record_loop", out var rec))
            {
                _loopLevel = Mathf.MoveTowards(_loopLevel, _loopGoal, Time.unscaledDeltaTime / LoopFade);
                if (_loopLevel > 0f && !_loop.isPlaying) { _loop.clip = rec; _loop.Play(); }
                _loop.volume = LoopVolume();
                if (_loopLevel <= 0f && _loop.isPlaying) _loop.Stop();
            }
        }

        void Scan(float now)
        {
            bool record = false;
            foreach (var c in CharacterController2D.All)
            {
                if (!c) continue;
                bool using_ = c.CurrentPhase == CharacterController2D.Phase.Interacting;
                var plan = c.CurrentPlan;
                if (using_ && plan.furniture && plan.furniture.data && plan.furniture.data.id.Contains("record")) record = true;
                // 코골이: 잠든 동안 몇 초에 한 번
                if (using_ && plan.behavior && plan.behavior.poseKey == "sleep")
                {
                    if (!_nextSnore.TryGetValue(c, out var t)) _nextSnore[c] = t = now + Random.Range(1.5f, 3f);
                    if (now >= t) { Play("snore"); _nextSnore[c] = now + Random.Range(5f, 8f); }
                }
                else _nextSnore.Remove(c);
            }
            _loopGoal = record && Time.timeScale > 0f ? 1f : 0f;
        }
    }
}
