using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 매일 들어올 이유: 출석 도장(7칸, 마지막 칸은 보물상자)과 오늘의 부탁(친구마다 하나, 하루 3개).
    /// 날짜는 게임 시계(GameClock.Now) 기준이라 평소에는 기기 날짜와 같고, 디버그 시각 조정으로 넘겨 볼 수 있다.
    /// 도장은 연속이 아니어도 된다 (빠진 날이 있어도 다음 칸을 찍는다).
    /// </summary>
    public class DailySystem : MonoBehaviour
    {
        public static DailySystem I { get; private set; }

        public enum Kind { Behavior = 0, Touch = 1, Gift = 2 }

        [Serializable]
        public struct StampReward
        {
            public int sand;
            public int stars;
            public bool gift;
        }

        [Tooltip("도장 7칸의 보상 (7번째가 보물상자)")]
        public StampReward[] stampRewards =
        {
            new StampReward { sand = 50 },
            new StampReward { stars = 1 },
            new StampReward { sand = 100 },
            new StampReward { gift = true },
            new StampReward { stars = 1 },
            new StampReward { sand = 150 },
            new StampReward { sand = 200, stars = 3 },
        };

        [Header("오늘의 부탁")]
        public int behaviorSand = 60, touchSand = 40, giftSand = 50;
        public int behaviorAffection = 4, touchAffection = 3, giftAffection = 3;
        [Tooltip("쓰다듬기 부탁의 횟수")]
        public int touchNeed = 3;
        [Tooltip("세 부탁을 다 들어주면 받는 별")]
        public int bonusStars = 1;

        [Tooltip("테스트: 오늘 날짜에 더하는 일 수")]
        public int dayOffset;

        public class Request
        {
            public Kind kind;
            public string characterId;
            public string param;
            public int need = 1;
            public int progress;
            public bool claimed;
            public bool Done => progress >= need;
        }

        readonly List<Request> _requests = new List<Request>();
        int _stampCount, _lastStampDay = -1, _cards, _requestDay = -1, _autoOpenDay = -1;
        bool _bonusClaimed, _begun;
        float _nextDayCheck;

        /// <summary>도장·부탁·보상에 변화 (저장·화면 갱신).</summary>
        public event Action Changed;
        /// <summary>부탁 하나를 다 들어줌 (보상은 오늘 화면에서 받는다).</summary>
        public static event Action<Request> RequestDone;
        /// <summary>도장을 찍음 (몇 번째 칸, 보상).</summary>
        public static event Action<int, StampReward> Stamped;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void OnEnable()
        {
            CharacterController2D.BehaviorCompleted += OnBehavior;
            CharacterTouch.Reacted += OnTouch;
            GiftSystem.Sent += OnGift;
        }

        void OnDisable()
        {
            CharacterController2D.BehaviorCompleted -= OnBehavior;
            CharacterTouch.Reacted -= OnTouch;
            GiftSystem.Sent -= OnGift;
        }

        void Start()
        {
            if (!_begun) Begin(null);
        }

        void Update()
        {
            if (Time.unscaledTime < _nextDayCheck) return;
            _nextDayCheck = Time.unscaledTime + 1f;
            EnsureToday();   // 자정을 넘기면 새 부탁
        }

        // ---------- 날짜 ----------

        static readonly DateTime Epoch = new DateTime(2000, 1, 1);

        public DateTime TodayDate => (GameClock.I ? GameClock.I.Now : DateTime.Now).Date.AddDays(dayOffset);
        public int Today => DayNumber(TodayDate);
        public static int DayNumber(DateTime d) => (int)(d.Date - Epoch).TotalDays;

        // ---------- 저장 ----------

        public void Begin(DailySave s)
        {
            _begun = true;
            _requests.Clear();
            _stampCount = 0; _lastStampDay = -1; _cards = 0; _requestDay = -1; _bonusClaimed = false; _autoOpenDay = -1;
            if (s != null)
            {
                _stampCount = Mathf.Clamp(s.stampCount, 0, 7);
                _lastStampDay = s.lastStampDay;
                _cards = Mathf.Max(0, s.cards);
                _requestDay = s.requestDay;
                _bonusClaimed = s.bonusClaimed;
                _autoOpenDay = s.autoOpenDay;
                foreach (var r in s.requests)
                    if (r != null && !string.IsNullOrEmpty(r.characterId))
                        _requests.Add(new Request { kind = (Kind)r.kind, characterId = r.characterId, param = r.param, need = Mathf.Max(1, r.need), progress = r.progress, claimed = r.claimed });
            }
            EnsureToday(false);
        }

        public DailySave Capture()
        {
            var s = new DailySave
            {
                stampCount = _stampCount, lastStampDay = _lastStampDay, cards = _cards,
                requestDay = _requestDay, bonusClaimed = _bonusClaimed, autoOpenDay = _autoOpenDay,
            };
            foreach (var r in _requests)
                s.requests.Add(new DailyRequestSave { kind = (int)r.kind, characterId = r.characterId, param = r.param, need = r.need, progress = r.progress, claimed = r.claimed });
            return s;
        }

        // ---------- 출석 도장 ----------

        public bool CanStamp => _lastStampDay != Today;
        /// <summary>지금 도장판에 찍힌 칸 수 (오늘 새 판을 시작할 차례면 0).</summary>
        public int StampsShown => _stampCount >= 7 && CanStamp ? 0 : _stampCount;
        public int Cards => _cards;
        public StampReward RewardAt(int index) => stampRewards[Mathf.Clamp(index, 0, stampRewards.Length - 1)];

        /// <summary>오늘 도장 찍기. 이미 찍었으면 false.</summary>
        public bool Stamp()
        {
            if (!CanStamp) return false;
            if (_stampCount >= 7) _stampCount = 0;   // 새 도장판
            var reward = RewardAt(_stampCount);
            _stampCount++;
            _lastStampDay = Today;
            if (_stampCount == 7) _cards++;
            Grant(reward);
            Stamped?.Invoke(_stampCount, reward);
            Changed?.Invoke();
            return true;
        }

        void Grant(StampReward r)
        {
            if (Wallet.I) { Wallet.I.Add(r.sand, "daily_stamp"); Wallet.I.AddStars(r.stars, "daily_stamp"); }
            if (r.gift) { var g = StampGift(); if (g && GiftBag.I) GiftBag.I.Add(g); }
        }

        /// <summary>선물 칸에서 주는 선물 (오늘 날짜로 고름).</summary>
        public GiftData StampGift()
        {
            var cat = SaveSystem.I ? SaveSystem.I.giftCatalog : null;
            if (cat == null || cat.Length == 0) return null;
            return cat[Mathf.Abs(Today) % cat.Length];
        }

        // ---------- 오늘의 부탁 ----------

        public IReadOnlyList<Request> Requests { get { EnsureToday(); return _requests; } }
        public bool BonusClaimed => _bonusClaimed;
        public bool AllClaimed { get { EnsureToday(); if (_requests.Count == 0) return false; foreach (var r in _requests) if (!r.claimed) return false; return true; } }
        public bool CanClaimBonus => AllClaimed && !_bonusClaimed;

        /// <summary>받을 것이 있음 (빨간 점).</summary>
        public bool HasClaimable
        {
            get
            {
                if (CanStamp || CanClaimBonus) return true;
                foreach (var r in Requests) if (r.Done && !r.claimed) return true;
                return false;
            }
        }

        /// <summary>오늘 화면을 저절로 띄울 차례인가 (둘째 날부터, 하루 한 번).</summary>
        public bool ShouldAutoOpen => CanStamp && _autoOpenDay != Today && (_stampCount > 0 || _cards > 0);
        public void MarkAutoOpened() { if (_autoOpenDay != Today) { _autoOpenDay = Today; Changed?.Invoke(); } }

        public int RewardSand(Request r) => r.kind == Kind.Behavior ? behaviorSand : r.kind == Kind.Touch ? touchSand : giftSand;
        public int RewardAffection(Request r) => r.kind == Kind.Behavior ? behaviorAffection : r.kind == Kind.Touch ? touchAffection : giftAffection;

        public bool Claim(int index)
        {
            EnsureToday();
            if (index < 0 || index >= _requests.Count) return false;
            var r = _requests[index];
            if (!r.Done || r.claimed) return false;
            r.claimed = true;
            if (Wallet.I) Wallet.I.Add(RewardSand(r), "daily_request");
            var c = FindCharacter(r.characterId);
            if (c && AffectionSystem.I) AffectionSystem.I.Add(c, RewardAffection(r), "daily");
            Changed?.Invoke();
            return true;
        }

        public bool ClaimBonus()
        {
            if (!CanClaimBonus) return false;
            _bonusClaimed = true;
            if (Wallet.I) Wallet.I.AddStars(bonusStars, "daily_bonus");
            Changed?.Invoke();
            return true;
        }

        /// <summary>날짜가 바뀌었으면 새 부탁을 만든다.</summary>
        public void EnsureToday(bool notify = true)
        {
            int today = Today;
            if (_requestDay == today && _requests.Count > 0) return;
            if (CharacterController2D.All.Count == 0) return;   // 친구가 아직 없으면 다음에
            Generate(today);
            if (notify) Changed?.Invoke();
        }

        void Generate(int day)
        {
            _requests.Clear();
            _requestDay = day;
            _bonusClaimed = false;
            var rng = new System.Random(day * 92821 + 17);
            var chars = new List<CharacterController2D>();
            foreach (var c in CharacterController2D.All) if (c && c.config) chars.Add(c);
            chars.Sort((a, b) => string.CompareOrdinal(a.config.id, b.config.id));
            // 쓰다듬기·선물 부탁은 하루에 하나씩만 (같은 부탁이 겹치지 않게), 나머지는 행동 지켜보기
            bool touchUsed = false, giftUsed = false;
            foreach (var c in chars)
            {
                double roll = rng.NextDouble();
                var r = new Request { characterId = c.config.id };
                var behaviors = BehaviorsFor(c.config.id);
                Kind kind = roll < 0.6 ? Kind.Behavior : roll < 0.85 ? Kind.Touch : Kind.Gift;
                if (kind == Kind.Touch && touchUsed) kind = giftUsed ? Kind.Behavior : Kind.Gift;
                if (kind == Kind.Gift && giftUsed) kind = touchUsed ? Kind.Behavior : Kind.Touch;
                if (kind == Kind.Behavior && behaviors.Count == 0) kind = touchUsed ? Kind.Gift : Kind.Touch;
                r.kind = kind;
                if (kind == Kind.Behavior) r.param = PickWeighted(behaviors, rng).id;
                if (kind == Kind.Touch) { r.need = Mathf.Max(1, touchNeed); touchUsed = true; }
                if (kind == Kind.Gift) giftUsed = true;
                _requests.Add(r);
            }
        }

        // 놓여 있는 가구로 할 수 있는 행동을 세 배 더 자주 고른다 (청소는 먼지가 있어야 해서 뺀다)
        BehaviorData PickWeighted(List<BehaviorData> list, System.Random rng)
        {
            float total = 0f;
            var w = new float[list.Count];
            for (int i = 0; i < list.Count; i++) { w[i] = PlacedFurnitureFor(list[i]) ? 3f : 1f; total += w[i]; }
            double x = rng.NextDouble() * total;
            for (int i = 0; i < list.Count; i++) { x -= w[i]; if (x <= 0) return list[i]; }
            return list[list.Count - 1];
        }

        /// <summary>가구가 '광고'하는 이 친구의 행동들.</summary>
        public static List<BehaviorData> BehaviorsFor(string characterId)
        {
            var result = new List<BehaviorData>();
            var cat = SaveSystem.I ? SaveSystem.I.furnitureCatalog : null;
            if (cat == null) return result;
            foreach (var f in cat)
            {
                if (!f || f.advertisements == null) continue;
                foreach (var b in f.advertisements)
                    if (b && b.characterId == characterId && b.category != BehaviorCategory.Clean && !result.Contains(b)) result.Add(b);
            }
            return result;
        }

        public static BehaviorData FindBehavior(string id)
        {
            var cat = SaveSystem.I ? SaveSystem.I.furnitureCatalog : null;
            if (cat == null || string.IsNullOrEmpty(id)) return null;
            foreach (var f in cat)
                if (f && f.advertisements != null)
                    foreach (var b in f.advertisements) if (b && b.id == id) return b;
            return null;
        }

        /// <summary>이 행동을 광고하는 가구 (값싼 것부터). 일반 가구를 세트 가구보다, 모래알 가구를 별 가구보다 먼저.</summary>
        public static FurnitureData FurnitureFor(BehaviorData b)
        {
            var cat = SaveSystem.I ? SaveSystem.I.furnitureCatalog : null;
            if (cat == null || !b) return null;
            FurnitureData best = null;
            foreach (var f in cat)
                if (f && f.advertisements != null && Array.IndexOf(f.advertisements, b) >= 0)
                    if (!best || Rank(f) < Rank(best) || (Rank(f) == Rank(best) && f.price < best.price)) best = f;
            return best;
        }

        static int Rank(FurnitureData f) => (f.set ? 1 : 0) + (f.starPrice > 0 ? 2 : 0);

        /// <summary>이 행동을 할 수 있는 가구가 방에 놓여 있는지.</summary>
        public static bool PlacedFurnitureFor(BehaviorData b)
        {
            var fm = FurnitureManager.I;
            if (!fm || !b) return false;
            foreach (var f in fm.Placed)
                if (f && f.data && f.gameObject.activeInHierarchy && f.data.advertisements != null && Array.IndexOf(f.data.advertisements, b) >= 0) return true;
            return false;
        }

        // ---------- 글 ----------

        public static CharacterController2D FindCharacter(string id)
        {
            foreach (var c in CharacterController2D.All) if (c && c.config && c.config.id == id) return c;
            return null;
        }

        public string NameOf(Request r)
        {
            var c = FindCharacter(r.characterId);
            return c ? c.config.displayName : r.characterId;
        }

        public string Describe(Request r)
        {
            switch (r.kind)
            {
                case Kind.Behavior:
                {
                    var b = FindBehavior(r.param);
                    string what = b ? b.displayName : "놀기";
                    return $"오늘은 {what}{Josa(what, "을", "를")} 하고 싶대요";
                }
                case Kind.Touch: return "오늘은 많이 쓰다듬어 줬으면 좋겠대요";
                default: return "작은 선물을 받고 싶대요";
            }
        }

        public string Hint(Request r)
        {
            if (r.claimed) return "고마워요!";
            if (r.Done) return "보상을 받아 주세요";
            switch (r.kind)
            {
                case Kind.Behavior:
                {
                    var b = FindBehavior(r.param);
                    var f = FurnitureFor(b);
                    if (!f) return "방에서 스스로 할 때까지 지켜봐 주세요";
                    if (PlacedFurnitureFor(b)) return $"{f.displayName}{Josa(f.displayName, "이", "가")} 있어요. 스스로 할 때까지 지켜봐 주세요";
                    return $"{f.displayName}{Josa(f.displayName, "이", "가")} 방에 있어야 해요";
                }
                case Kind.Touch: return $"친구를 톡톡 눌러 주세요 ({Mathf.Min(r.progress, r.need)}/{r.need})";
                default: return "상점에서 선물을 사서 친구 화면에서 건네요";
            }
        }

        /// <summary>받침이 있으면 a(을/이), 없으면 b(를/가).</summary>
        public static string Josa(string word, string withFinal, string withoutFinal)
        {
            if (string.IsNullOrEmpty(word)) return withoutFinal;
            char ch = word[word.Length - 1];
            if (ch < 0xAC00 || ch > 0xD7A3) return withoutFinal;
            return (ch - 0xAC00) % 28 != 0 ? withFinal : withoutFinal;
        }

        // ---------- 진행 ----------

        void Progress(Kind kind, CharacterController2D c, string param)
        {
            if (!_begun || !c || !c.config || PrologueController.Active) return;
            EnsureToday();
            bool any = false;
            foreach (var r in _requests)
            {
                if (r.kind != kind || r.claimed || r.Done || r.characterId != c.config.id) continue;
                if (kind == Kind.Behavior && r.param != param) continue;
                r.progress++;
                any = true;
                if (r.Done) RequestDone?.Invoke(r);
            }
            if (any) Changed?.Invoke();
        }

        void OnBehavior(CharacterController2D c, BehaviorData b) { if (b) Progress(Kind.Behavior, c, b.id); }
        void OnTouch(CharacterController2D c, TouchReaction r) => Progress(Kind.Touch, c, null);
        void OnGift(CharacterController2D c, GiftData g) => Progress(Kind.Gift, c, null);

        // ---------- 테스트 ----------

        /// <summary>테스트·디버그: 부탁을 정해 둔다.</summary>
        public void SetRequestsForTest(IEnumerable<Request> list)
        {
            _requests.Clear();
            _requests.AddRange(list);
            _requestDay = Today;
            _bonusClaimed = false;
            Changed?.Invoke();
        }
    }
}
