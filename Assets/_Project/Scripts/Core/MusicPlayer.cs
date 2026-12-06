using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 배경음. 게임이 켜질 때 저절로 하나 생겨 장면이 바뀌어도 남는다.
    /// 곡 파일: Resources/BGM/bgm_title, bgm_day, bgm_night.
    ///  - 타이틀: bgm_title. 홈(프롤로그 포함) 새벽~낮: bgm_day, 저녁~밤: bgm_night. 장면·시간대가 바뀌면 겹쳐 넘긴다.
    ///  - 곡 끝이 페이드아웃으로 끝나서(약 6초), 끝나기 조금 전에 처음부터 다시 틀며 겹쳐 넘긴다 (이음새 없이 반복).
    /// 크기는 GameSettings.BgmVolume을 따른다.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer I { get; private set; }

        const float BaseVolume = 0.5f;      // 효과음이 묻히지 않게
        const float SwitchFade = 3f;        // 낮 ↔ 밤
        const float LoopFade = 4f;          // 곡 끝 → 처음
        const float FirstFade = 1.5f;       // 게임을 켰을 때
        const float DefaultTail = 6.5f;     // 곡 끝 몇 초 전에 다시 시작할지

        /// <summary>곡별 '다시 시작' 지점 (끝에서 몇 초 전). 곡 끝의 페이드아웃 길이에 맞춘다.</summary>
        static readonly Dictionary<string, float> LoopTail = new Dictionary<string, float> { { "bgm_title", 7f }, { "bgm_day", 7f }, { "bgm_night", 6.5f } };

        class Voice { public AudioSource src; public float level, goal, speed; }
        readonly List<Voice> _voices = new List<Voice>();
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        Voice _current;
        float _nextCheck;

        /// <summary>지금 틀고 있는 곡 (키). 없으면 null.</summary>
        public string Current { get; private set; }
        /// <summary>곡이 처음부터 다시 시작한 횟수 (테스트·디버그용).</summary>
        public int Loops { get; private set; }
        /// <summary>지금 소리 나는 곡의 수 (넘기는 동안 2).</summary>
        public int Audible { get { int n = 0; foreach (var v in _voices) if (v.src.isPlaying && v.level > 0f) n++; return n; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            foreach (var c in Resources.LoadAll<AudioClip>("BGM")) _clips[c.name] = c;
            for (int i = 0; i < 3; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.priority = 0;
                _voices.Add(new Voice { src = s });
            }
        }

        void OnDestroy() { if (I == this) I = null; }

        /// <summary>지금 틀어야 할 곡.</summary>
        static string Wanted()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Title") return "bgm_title";
            var day = DayCycle.I;
            if (day && (day.Phase == DayPhase.Evening || day.Phase == DayPhase.Night)) return "bgm_night";
            return "bgm_day";
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _nextCheck)
            {
                _nextCheck = now + 0.5f;
                string want = Wanted();
                if (want != Current && _clips.ContainsKey(want)) CrossTo(want, Current == null ? FirstFade : SwitchFade);
            }
            // 곡 끝이 다가오면 처음부터 다시 (겹쳐 넘기기)
            if (_current != null && _current.src.clip && _current.src.isPlaying)
            {
                float tail = LoopTail.TryGetValue(Current, out var t) ? t : DefaultTail;
                if (_current.src.time >= _current.src.clip.length - tail) { CrossTo(Current, LoopFade); Loops++; }
            }
            float vol = GameSettings.BgmVolume * BaseVolume, dt = Time.unscaledDeltaTime;
            foreach (var v in _voices)
            {
                v.level = Mathf.MoveTowards(v.level, v.goal, v.speed * dt);
                v.src.volume = v.level * vol;
                if (v.level <= 0f && v.goal <= 0f && v.src.isPlaying) v.src.Stop();
            }
        }

        /// <summary>곡을 처음부터 틀며 지금 곡은 줄인다.</summary>
        void CrossTo(string key, float fade)
        {
            if (!_clips.TryGetValue(key, out var clip)) return;
            // 쉬고 있거나 가장 작은 소리통을 쓴다 (지금 곡은 빼고)
            Voice next = null;
            foreach (var v in _voices)
                if (v != _current && (next == null || v.level < next.level)) next = v;
            float speed = 1f / Mathf.Max(0.05f, fade);
            if (_current != null) { _current.goal = 0f; _current.speed = speed; }
            next.src.Stop();
            next.src.clip = clip;
            next.src.time = 0f;
            next.level = 0f; next.goal = 1f; next.speed = speed;
            next.src.volume = 0f;
            next.src.Play();
            _current = next;
            Current = key;
        }
    }
}
