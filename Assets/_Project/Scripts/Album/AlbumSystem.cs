using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 추억 앨범: 친구들이 스스로 한 일을 지켜보다 조건이 맞으면 일러스트가 '찍힌다'.
    /// 해금은 조건이 맞는 즉시 기록하고 보상을 주며, 찰칵 연출은 화면이 한가할 때(받기 화면·꾸미기 밖) 하나씩 보여 준다.
    /// </summary>
    public class AlbumSystem : MonoBehaviour
    {
        public static AlbumSystem I { get; private set; }

        public AlbumData data;
        [Tooltip("찰칵 연출 사이 간격 (실제 초)")]
        public float announceGap = 3f;
        [Tooltip("시작 후 처음 판정까지 (실제 초): 화면이 밝아지고 받기 화면이 먼저 뜨도록")]
        public float startDelay = 2.5f;

        public class Record
        {
            public string id;
            public long utcTicks;
            public bool seen;
            public bool grainFound;
        }

        readonly Dictionary<string, Record> _unlocked = new Dictionary<string, Record>();
        readonly HashSet<string> _bought = new HashSet<string>();
        readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        readonly Queue<AlbumEntry> _announce = new Queue<AlbumEntry>();
        float _startAt, _nextPoll, _nextAnnounce;
        bool _begun;

        /// <summary>찰칵 연출을 미룰 때 true (UI가 연결: 받기 화면, 상세 보기 등).</summary>
        public Func<bool> IsBusy;

        /// <summary>새 일러스트가 찍혔음 (연출 시점).</summary>
        public static event Action<AlbumEntry> Captured;
        /// <summary>숨은 모래알을 찾음 (일러스트, 보상).</summary>
        public static event Action<AlbumEntry, int> GrainFound;
        /// <summary>해금·확인·모래알 등 저장할 변화.</summary>
        public event Action Changed;

        public int UnlockedCount => _unlocked.Count;
        public int TotalCount => data ? data.entries.Length : 0;
        public bool HasUnseen { get { foreach (var r in _unlocked.Values) if (!r.seen) return true; return false; } }
        public int PendingAnnouncements => _announce.Count;

        void Awake() => I = this;

        void OnEnable()
        {
            CharacterController2D.BehaviorDiscovered += OnDiscovered;
            CharacterController2D.BehaviorCompleted += OnCompleted;
            AffectionSystem.StageUp += OnStageUp;
            CharacterTouch.Reacted += OnReacted;
        }

        void OnDisable()
        {
            CharacterController2D.BehaviorDiscovered -= OnDiscovered;
            CharacterController2D.BehaviorCompleted -= OnCompleted;
            AffectionSystem.StageUp -= OnStageUp;
            CharacterTouch.Reacted -= OnReacted;
            if (Wallet.I) { Wallet.I.Changed -= OnWallet; Wallet.I.StarsChanged -= OnWallet; }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start()
        {
            if (Wallet.I)
            {
                Wallet.I.Changed -= OnWallet; Wallet.I.Changed += OnWallet;
                Wallet.I.StarsChanged -= OnWallet; Wallet.I.StarsChanged += OnWallet;   // 별로 산 고급 가구도 '산 가구'
            }
            if (!_begun) Begin(null);   // 저장 시스템이 없을 때
        }

        // ---------- 저장 ----------

        /// <summary>저장 시스템이 불러온 뒤 부른다 (없으면 null).</summary>
        public void Begin(AlbumSave saved)
        {
            _begun = true;
            _unlocked.Clear();
            _bought.Clear();
            _counts.Clear();
            _announce.Clear();
            if (saved != null)
            {
                foreach (var r in saved.unlocked)
                    if (r != null && !string.IsNullOrEmpty(r.id) && data && data.Find(r.id) != null)
                        _unlocked[r.id] = new Record { id = r.id, utcTicks = r.utcTicks, seen = r.seen, grainFound = r.grain };
                foreach (var id in saved.bought) if (!string.IsNullOrEmpty(id)) _bought.Add(id);
                if (saved.counts != null)
                    foreach (var c in saved.counts) if (c != null && !string.IsNullOrEmpty(c.key)) _counts[c.key] = c.n;
            }
            _startAt = Time.unscaledTime + startDelay;
            _nextPoll = _startAt;
            _nextAnnounce = _startAt;
        }

        public AlbumSave Capture()
        {
            var s = new AlbumSave();
            foreach (var r in _unlocked.Values)
                s.unlocked.Add(new AlbumRecordSave { id = r.id, utcTicks = r.utcTicks, seen = r.seen, grain = r.grainFound });
            s.bought.AddRange(_bought);
            foreach (var kv in _counts) s.counts.Add(new AlbumCountSave { key = kv.Key, n = kv.Value });
            return s;
        }

        // ---------- 조회 ----------

        public bool IsUnlocked(string id) => _unlocked.ContainsKey(id);

        /// <summary>횟수 조건용: 친구가 그 행동을 마친 횟수.</summary>
        public int CountOf(string characterId, string behaviorId) =>
            _counts.TryGetValue(characterId + ":" + behaviorId, out var n) ? n : 0;
        public Record Get(string id) => _unlocked.TryGetValue(id, out var r) ? r : null;

        public int UnlockedIn(AlbumChapter ch)
        {
            int n = 0;
            if (data) foreach (var e in data.entries) if (e.chapter == ch && IsUnlocked(e.id)) n++;
            return n;
        }

        public int TotalIn(AlbumChapter ch)
        {
            int n = 0;
            if (data) foreach (var e in data.entries) if (e.chapter == ch) n++;
            return n;
        }

        public void MarkSeen(string id)
        {
            if (_unlocked.TryGetValue(id, out var r) && !r.seen) { r.seen = true; Changed?.Invoke(); }
        }

        public void MarkAllSeen()
        {
            bool any = false;
            foreach (var r in _unlocked.Values) if (!r.seen) { r.seen = true; any = true; }
            if (any) Changed?.Invoke();
        }

        /// <summary>상세 보기에서 그림을 누름 (0..1, 왼쪽 위 원점). 숨은 모래알이면 보상을 주고 true.</summary>
        public bool TryFindGrain(string id, Vector2 uv)
        {
            var e = data ? data.Find(id) : null;
            if (e == null || !_unlocked.TryGetValue(id, out var r) || r.grainFound) return false;
            if (Vector2.Distance(uv, e.grain) > data.grainHitRadius) return false;
            r.grainFound = true;
            if (Wallet.I) Wallet.I.Add(data.grainReward, "album_grain");
            GrainFound?.Invoke(e, data.grainReward);
            Changed?.Invoke();
            return true;
        }

        // ---------- 해금 ----------

        /// <summary>해금 (조건 판정·테스트·디버그). 이미 있으면 false.</summary>
        public bool Unlock(string id, bool announce = true)
        {
            var e = data ? data.Find(id) : null;
            if (e == null || _unlocked.ContainsKey(id)) return false;
            _unlocked[id] = new Record { id = id, utcTicks = DateTime.UtcNow.Ticks };
            int reward = data.Reward(e.grade);
            if (reward > 0 && Wallet.I) Wallet.I.Add(reward, "album");
            if (announce) _announce.Enqueue(e);
            Changed?.Invoke();
            return true;
        }

        /// <summary>지금 바로 찍는다 (연출이 직접 고른 순간): 해금하고 대기열 없이 찰칵 연출.</summary>
        public bool CaptureNow(string id)
        {
            if (!Unlock(id, false)) return false;
            Captured?.Invoke(data.Find(id));
            return true;
        }

        /// <summary>디버그: 모든 해금 기록 지우기.</summary>
        public void ResetAll()
        {
            _unlocked.Clear();
            _announce.Clear();
            Changed?.Invoke();
        }

        void Update()
        {
            if (!data || Time.unscaledTime < _startAt) return;
            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 0.5f;
                Poll();
            }
            if (_announce.Count > 0 && Time.unscaledTime >= _nextAnnounce && !Busy())
            {
                _nextAnnounce = Time.unscaledTime + announceGap;
                Captured?.Invoke(_announce.Dequeue());
            }
        }

        bool Busy()
        {
            if ((DecorateMode.I && DecorateMode.I.Active) || PrologueController.Active) return true;
            return IsBusy != null && IsBusy();
        }

        /// <summary>지금 상태로 판정할 수 있는 조건을 모두 확인한다.</summary>
        public void Poll()
        {
            if (!data) return;
            foreach (var e in data.entries)
            {
                if (e == null || IsUnlocked(e.id)) continue;
                if (Holds(e)) Unlock(e.id);
            }
        }

        bool Holds(AlbumEntry e)
        {
            switch (e.condition)
            {
                case AlbumCondition.FirstRun:
                    return !PrologueController.Active;   // 프롤로그가 있으면 그 끝에서 찍는다
                case AlbumCondition.BehaviorDiscovered:
                {
                    var c = Find(e.characterId);
                    return c && c.State.discovered.Contains(e.param);
                }
                case AlbumCondition.AffectionStage:
                {
                    var c = Find(e.characterId);
                    return c && AffectionSystem.I && AffectionSystem.I.Stage(c) >= e.value;
                }
                case AlbumCondition.SharedFurniture:
                    return SharedNow(e.param, Mathf.Max(2, e.value));
                case AlbumCondition.BoughtAndPlaced:
                    return BoughtPlaced();
                case AlbumCondition.NightBehavior:
                    return NightNow(e.value > 0) && Doing(Find(e.characterId), e.param);
                case AlbumCondition.BehaviorCount:
                    return CountOf(e.characterId, e.param) >= Mathf.Max(1, e.value);
                case AlbumCondition.TogetherBehaviors:
                    return TogetherNow(e.param);
                case AlbumCondition.FullRoom:
                    return FullRoomNow(Mathf.Max(1, e.value));
                default:
                    return false;   // 이벤트로만 판정
            }
        }

        static CharacterController2D Find(string id)
        {
            foreach (var c in CharacterController2D.All) if (c && c.config && c.config.id == id) return c;
            return null;
        }

        /// <summary>가구 furnitureId 하나를 친구 need명 이상이 동시에 쓰고 있는지.</summary>
        public static bool SharedNow(string furnitureId, int need)
        {
            var fm = FurnitureManager.I;
            if (!fm) return false;
            foreach (var f in fm.Placed)
            {
                if (!f || !f.data || f.data.id != furnitureId || !f.gameObject.activeInHierarchy) continue;
                int n = 0;
                foreach (var c in CharacterController2D.All)
                    if (c && c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.furniture == f) n++;
                if (n >= need) return true;
            }
            return false;
        }

        /// <summary>친구 c가 지금 행동 behaviorId를 하는 중인지.</summary>
        public static bool Doing(CharacterController2D c, string behaviorId) =>
            c && c.CurrentPhase == CharacterController2D.Phase.Interacting && c.CurrentPlan.behavior && c.CurrentPlan.behavior.id == behaviorId;

        /// <summary>저녁·밤인지. needLamp면 스탠드 불빛(조명 가구)도 켜져 있어야 한다.</summary>
        public static bool NightNow(bool needLamp)
        {
            var day = DayCycle.I;
            if (!day || (day.Phase != DayPhase.Evening && day.Phase != DayPhase.Night)) return false;
            if (!needLamp) return true;
            if (day.LampLevel <= 0.01f || !FurnitureManager.I) return false;
            foreach (var f in FurnitureManager.I.Placed)
                if (f && f.data && f.data.nightLight && f.gameObject.activeInHierarchy) return true;
            return false;
        }

        /// <summary>"D005,M005": 적힌 행동을 친구들이 동시에 하는 중인지.</summary>
        public static bool TogetherNow(string behaviorIds)
        {
            if (string.IsNullOrEmpty(behaviorIds)) return false;
            foreach (var raw in behaviorIds.Split(','))
            {
                string id = raw.Trim();
                bool any = false;
                foreach (var c in CharacterController2D.All) if (Doing(c, id)) { any = true; break; }
                if (!any) return false;
            }
            return true;
        }

        /// <summary>확정된 방에 가구가 need개 이상이고, 친구 모두가 무언가를 하는 중인지.</summary>
        public static bool FullRoomNow(int need)
        {
            var fm = FurnitureManager.I;
            if (!fm || (DecorateMode.I && DecorateMode.I.Active)) return false;
            int n = 0;
            foreach (var f in fm.Placed) if (f && f.data && f.gameObject.activeInHierarchy) n++;
            if (n < need) return false;
            int friends = 0;
            foreach (var c in CharacterController2D.All)
            {
                if (!c) continue;
                friends++;
                if (c.CurrentPhase != CharacterController2D.Phase.Interacting) return false;
            }
            return friends > 0;
        }

        bool BoughtPlaced()
        {
            var fm = FurnitureManager.I;
            if (!fm || (DecorateMode.I && DecorateMode.I.Active)) return false;   // 확정된 방만
            foreach (var f in fm.Placed)
            {
                if (!f || !f.data || !f.gameObject.activeInHierarchy) continue;
                if (_bought.Contains(f.data.id) || Array.IndexOf(data.starterFurniture, f.data.id) < 0) return true;
            }
            return false;
        }

        // ---------- 이벤트 ----------

        void OnDiscovered(CharacterController2D c, BehaviorData b)
        {
            if (!_begun || !data || !c || !b) return;
            foreach (var e in data.entries)
                if (e.condition == AlbumCondition.BehaviorDiscovered && e.param == b.id && (string.IsNullOrEmpty(e.characterId) || c.config.id == e.characterId))
                    Unlock(e.id);
        }

        void OnCompleted(CharacterController2D c, BehaviorData b)
        {
            if (!_begun || !data || !c || !b || !c.config) return;
            bool counted = false;
            foreach (var e in data.entries)
            {
                if (e.condition != AlbumCondition.BehaviorCount || e.param != b.id || c.config.id != e.characterId) continue;
                if (!counted)
                {
                    string key = c.config.id + ":" + b.id;
                    _counts.TryGetValue(key, out var n);
                    _counts[key] = n + 1;
                    counted = true;
                    Changed?.Invoke();
                }
                if (!IsUnlocked(e.id) && CountOf(e.characterId, e.param) >= Mathf.Max(1, e.value)) Unlock(e.id);
            }
        }

        void OnStageUp(CharacterController2D c, int from, int to)
        {
            if (!_begun || !data || !c) return;
            foreach (var e in data.entries)
                if (e.condition == AlbumCondition.AffectionStage && c.config.id == e.characterId && to >= e.value)
                    Unlock(e.id);
        }

        void OnReacted(CharacterController2D c, TouchReaction r)
        {
            if (!_begun || !data || !c || r.kind != TouchReactionKind.Spam) return;
            foreach (var e in data.entries)
                if (e.condition == AlbumCondition.SpamReaction && c.config.id == e.characterId)
                    Unlock(e.id);
        }

        void OnWallet(int delta, string reason)
        {
            if (delta >= 0 || reason == null || !reason.StartsWith("shop:")) return;
            if (_bought.Add(reason.Substring(5))) Changed?.Invoke();
        }
    }
}
