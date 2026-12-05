using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 방에 굴러다니는 먼지 (최대 10개). 게임 중에도 조금씩, 꺼져 있는 동안에도 쌓이고, 눌러서 치운다.
    /// 먼지는 행복·생산을 직접 깎지 않는다: 청결도(방 점수)와 친구별 방 만족도를 통해서만 작용한다 (RoomScore).
    /// 연속으로 치우면 콤보 보너스, 많이 쌓인 먼지를 다 치우면 '반짝반짝' 버프 (생산 +10%).
    /// 많이 쌓이면 친구들이 먼지 얘기를 하고 재채기하며, 청소하는 친구는 청소를 마칠 때 하나씩 치운다.
    /// </summary>
    public class DustManager : MonoBehaviour
    {
        public static DustManager I { get; private set; }

        public GameBalance balance;
        public Sprite[] sprites;

        /// <summary>(새로 쌓인 수, 비운 시간(시간)). 들어온 뒤 잠깐 있다가 알린다.</summary>
        public static event Action<int, float> Accumulated;
        /// <summary>(치운 먼지 위치, 받은 모래알, 콤보 수). 콤보는 플레이어가 치울 때만 1 이상.</summary>
        public static event Action<Vector3, int, int> Cleared;
        /// <summary>먼지 수가 바뀜.</summary>
        public static event Action<int> CountChanged;
        /// <summary>단계가 바뀜 (이전, 새 단계).</summary>
        public static event Action<int, int> StageChanged;
        /// <summary>많이 쌓였던 먼지를 다 치움 (그때 최대 개수). 반짝반짝 버프가 시작된다.</summary>
        public static event Action<int> AllCleared;
        /// <summary>친구가 먼지에 대해 한마디 (말풍선용).</summary>
        public static event Action<CharacterController2D, string> Remark;
        /// <summary>청소하는 친구가 먼지를 치움.</summary>
        public static event Action<CharacterController2D, Vector3> CleanedBy;

        readonly List<DustBunny> _dust = new List<DustBunny>();
        readonly Dictionary<CharacterController2D, double> _nextRemark = new Dictionary<CharacterController2D, double>();
        bool _initialized;
        double _onlineTimer;        // 게임 초
        int _peak;                  // 마지막으로 0개였던 뒤 가장 많이 쌓인 수
        int _lastStage;
        int _combo;
        float _lastClearTime = -99f;
        float _remarkCheck;

        public int Count { get { _dust.RemoveAll(d => !d || d.Clearing); return _dust.Count; } }
        public IReadOnlyList<DustBunny> Bunnies => _dust;
        public int Stage => balance ? balance.DustStage(Count) : 0;
        public int Combo => Time.unscaledTime - _lastClearTime <= (balance ? balance.dustComboSeconds : 2f) ? _combo : 0;

        // ---------- 반짝반짝 버프 ----------

        /// <summary>버프가 끝나는 게임 초 (저장됨).</summary>
        public double SparkleUntil { get; private set; }
        static double Now => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;
        public bool SparkleActive => Now < SparkleUntil;
        public float SparkleMinutesLeft => SparkleActive ? (float)((SparkleUntil - Now) / 60.0) : 0f;

        /// <summary>반짝반짝 버프로 더해지는 생산 비율 (0 또는 0.1).</summary>
        public static float SparkleProductionBonus => I && I.balance && I.SparkleActive ? I.balance.sparkleProductionBonus : 0f;

        // ---------- 수명 ----------

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void OnEnable() => CharacterController2D.BehaviorCompleted += OnBehaviorCompleted;
        void OnDisable() => CharacterController2D.BehaviorCompleted -= OnBehaviorCompleted;

        void Start()
        {
            if (!_initialized) Init(0, 0f, 0.0);   // 저장 시스템이 없을 때 (첫 실행과 같음)
        }

        /// <summary>남아 있던 먼지 + 꺼져 있던 동안 쌓인 먼지를 놓는다. 한 번만 한다.</summary>
        public void Init(int saved, float awayHours, double sparkleUntil)
        {
            if (_initialized || !balance) return;
            _initialized = true;
            SparkleUntil = sparkleUntil;
            saved = Mathf.Clamp(saved, 0, balance.dustMax);
            int total = Mathf.Min(balance.dustMax, saved + NewDustFor(awayHours));
            int add = Mathf.Max(0, total - saved);
            for (int i = 0; i < total; i++) Spawn(null, false);
            _peak = total;
            _lastStage = Stage;
            if (total > 0) CountChanged?.Invoke(Count);
            if (add > 0) StartCoroutine(Announce(add, awayHours));
        }

        IEnumerator Announce(int add, float away)
        {
            yield return new WaitForSecondsRealtime(1.6f);   // 화면이 밝아지고 UI가 준비된 뒤
            Accumulated?.Invoke(add, away);
        }

        void Update()
        {
            if (!balance || !_initialized) return;
            // 게임 중에도 조금씩 쌓인다 (게임 시간 기준: 테스트 모드면 빨라짐)
            float dt = GameClock.I ? GameClock.I.DeltaGame : Time.deltaTime;
            _onlineTimer += dt;
            double period = balance.dustOnlineMinutes * 60.0;
            if (period > 0 && _onlineTimer >= period)
            {
                _onlineTimer -= period;
                if (Count < balance.dustMax) Spawn();
            }
            CheckStage();
            if (Time.unscaledTime >= _remarkCheck)
            {
                _remarkCheck = Time.unscaledTime + 5f;
                TryRemarks();
            }
        }

        void CheckStage()
        {
            int s = Stage;
            if (s == _lastStage) return;
            int was = _lastStage;
            _lastStage = s;
            if (s >= 2 && s > was)
            {
                // 단계가 오르면 곧 한두 명이 반응하도록 다음 대사 시각을 당긴다
                foreach (var c in CharacterController2D.All) _nextRemark[c] = Now + UnityEngine.Random.Range(10f, 40f) * (GameClock.I ? GameClock.I.TimeScale : 1f);
            }
            StageChanged?.Invoke(was, s);
        }

        // ---------- 쌓이기 ----------

        /// <summary>꺼져 있던 시간에 따라 새로 쌓이는 먼지 수.</summary>
        public int NewDustFor(float awayHours) => balance ? Mathf.Min(balance.dustMax, balance.OfflineDustFor(awayHours)) : 0;

        /// <summary>자리를 비운 것처럼 먼지를 쌓는다 (디버그·테스트).</summary>
        public int SimulateAway(float hours)
        {
            int add = Mathf.Min(NewDustFor(hours), balance.dustMax - Count);
            for (int i = 0; i < add; i++) Spawn();
            if (add > 0) Accumulated?.Invoke(add, hours);
            return add;
        }

        void OnBehaviorCompleted(CharacterController2D c, BehaviorData b)
        {
            if (!balance || !b || !c) return;
            // 활동적인 행동은 가끔 먼지를 일으킨다
            if ((b.category == BehaviorCategory.HobbyActive || b.category == BehaviorCategory.Eat)
                && Count < balance.dustMax && UnityEngine.Random.value < balance.dustActiveChance)
                Spawn(c.transform.position);
            // 청소하는 친구는 청소를 마치면 가까운 먼지를 하나 치운다
            if (b.category == BehaviorCategory.Clean && CanClean(c)) CleanNearest(c);
        }

        public DustBunny Spawn() => Spawn(null, true);

        public DustBunny Spawn(Vector2? near, bool notify = true)
        {
            Vector2 pos = FreeSpot(near);
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            var d = go.AddComponent<DustBunny>();
            if (sprites != null && sprites.Length > 0) sr.sprite = sprites[UnityEngine.Random.Range(0, sprites.Length)];
            d.SetScale(UnityEngine.Random.Range(0.8f, 1.15f));
            _dust.Add(d);
            _peak = Mathf.Max(_peak, Count);
            if (notify) CountChanged?.Invoke(Count);
            return d;
        }

        Vector2 FreeSpot(Vector2? near)
        {
            var g = RoomGrid.I;
            if (!g) return UnityEngine.Random.insideUnitCircle * 2f + new Vector2(0f, -2f);
            for (int tries = 0; tries < 60; tries++)
            {
                Vector2Int cell;
                if (near.HasValue && tries < 30)
                    cell = g.WorldToCell(near.Value + UnityEngine.Random.insideUnitCircle * 1.2f);
                else
                    cell = new Vector2Int(UnityEngine.Random.Range(1, g.cols - 1), UnityEngine.Random.Range(0, g.rows - 1));
                if (cell.x < 0 || cell.y < 0 || cell.x >= g.cols || cell.y >= g.rows) continue;
                var f = g.OccupantAt(cell);
                if (f && !f.data.flatOnFloor) continue;
                bool close = false;   // 먼지끼리 너무 붙지 않게
                Vector2 p = g.CellCenter(cell);
                foreach (var d in _dust) if (d && ((Vector2)d.transform.position - p).sqrMagnitude < 0.5f) { close = true; break; }
                if (!close) return p;
            }
            return g.WorldRect.center;
        }

        /// <summary>3단계(뭉치)일 때 이 위치 근처에 먼지가 있으면 true (친구가 그 가구를 피한다).</summary>
        public bool IsDustyNear(Vector2 world)
        {
            if (!balance || Stage < 3) return false;
            float cell = RoomGrid.I ? RoomGrid.I.cellSize : 0.5f;
            float r = (balance.dustyFurnitureRadius + 0.75f) * cell;
            foreach (var d in _dust)
                if (d && !d.Clearing && ((Vector2)d.transform.position - world).sqrMagnitude <= r * r) return true;
            return false;
        }

        // ---------- 치우기 ----------

        /// <summary>누른 곳에 먼지가 있으면 치우고 true. aboveOrder보다 앞에 그려진 먼지만 (뒤에 가려진 먼지는 친구가 받는다).</summary>
        public bool TryTap(Vector2 world, int aboveOrder = int.MinValue)
        {
            DustBunny best = null; float bestD = float.MaxValue;
            foreach (var d in _dust)
            {
                if (!d || !d.Contains(world) || d.SortingOrder <= aboveOrder) continue;
                float dd = ((Vector2)d.transform.position - world).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = d; }
            }
            if (!best) return false;
            ClearOne(best);
            return true;
        }

        /// <summary>플레이어가 치움: 기본 보상 + 연속 치우기 보너스.</summary>
        public void ClearOne(DustBunny d) => ClearInternal(d, true);

        void ClearInternal(DustBunny d, bool byPlayer)
        {
            if (!d || d.Clearing) return;
            d.Clear();
            _dust.Remove(d);
            int reward = balance ? balance.dustClearReward : 0;
            int combo = 0;
            if (byPlayer && balance)
            {
                combo = Time.unscaledTime - _lastClearTime <= balance.dustComboSeconds ? _combo + 1 : 1;
                _combo = combo;
                _lastClearTime = Time.unscaledTime;
                if (combo >= balance.dustComboFrom) reward += balance.dustComboBonus;
            }
            if (reward > 0 && Wallet.I) Wallet.I.Add(reward, "dust");
            Cleared?.Invoke(d.transform.position, reward, combo);
            int left = Count;
            CountChanged?.Invoke(left);
            if (left == 0) OnEmptied();
        }

        public void ClearAll()
        {
            foreach (var d in _dust.ToArray()) ClearOne(d);
        }

        void OnEmptied()
        {
            int peak = _peak;
            _peak = 0;
            CheckStage();
            if (!balance || peak < balance.sparkleMinDust) return;
            SparkleUntil = Now + balance.sparkleMinutes * 60.0;
            foreach (var c in CharacterController2D.All)
            {
                if (!Available(c, true)) continue;
                var lines = c.config.dustClearedLines;
                if (c.config.HasPose(c.config.dustClearedPose)) c.PlayReaction(c.config.dustClearedPose, MotionType.Bounce, 1.6f);
                if (lines != null && lines.Length > 0) Remark?.Invoke(c, lines[UnityEngine.Random.Range(0, lines.Length)]);
            }
            AllCleared?.Invoke(peak);
        }

        // ---------- 청소하는 친구 ----------

        static string Today => DateTime.Now.ToString("yyyy-MM-dd");

        public bool CanClean(CharacterController2D c)
        {
            if (!balance || !c || !c.config.cleansDust || Count == 0) return false;
            var s = c.State;
            if (s.dustCleanDay != Today) return true;
            return s.dustCleansToday < balance.cleanerDailyClears;
        }

        /// <summary>청소 행동을 우선해야 하는지 (먼지가 많고 오늘 더 치울 수 있음).</summary>
        public bool WantsCleaning(CharacterController2D c) => balance && Count >= balance.cleanerDustFrom && CanClean(c);

        void CleanNearest(CharacterController2D c)
        {
            DustBunny best = null; float bestD = float.MaxValue;
            foreach (var d in _dust)
            {
                if (!d || d.Clearing) continue;
                float dd = ((Vector2)d.transform.position - (Vector2)c.transform.position).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = d; }
            }
            if (!best) return;
            var s = c.State;
            if (s.dustCleanDay != Today) { s.dustCleanDay = Today; s.dustCleansToday = 0; }
            s.dustCleansToday++;
            var pos = best.transform.position;
            ClearInternal(best, false);
            CleanedBy?.Invoke(c, pos);
        }

        // ---------- 친구 반응 ----------

        static bool Available(CharacterController2D c, bool allowBusy)
        {
            if (!c || !c.config || c.IsSleeping || c.IsHeld || c.IsDropping) return false;
            return allowBusy || !c.IsReacting;
        }

        /// <summary>하던 일을 멈추게 해도 되는지 (쉬거나 산책 중일 때만 재채기로 멈춘다).</summary>
        static bool Idle(CharacterController2D c) =>
            c.CurrentPhase == CharacterController2D.Phase.Waiting || c.CurrentPlan.kind == PlanKind.Walk;

        void TryRemarks()
        {
            int stage = Stage;
            if (stage < 2) return;
            double now = Now;
            float scale = GameClock.I ? GameClock.I.TimeScale : 1f;
            foreach (var c in CharacterController2D.All)
            {
                if (!Available(c, false)) continue;
                if (!_nextRemark.TryGetValue(c, out var next)) { _nextRemark[c] = now + UnityEngine.Random.Range(20f, 60f) * scale; continue; }
                if (now < next) continue;
                var lines = stage >= 3 ? c.config.dustLines3 : c.config.dustLines2;
                if (lines == null || lines.Length == 0) continue;
                _nextRemark[c] = now + balance.dustRemarkMinutes * 60.0 * UnityEngine.Random.Range(0.8f, 1.2f);
                if (Idle(c) && UnityEngine.Random.value < c.config.dustInterruptChance && c.config.HasPose(c.config.dustReactPose))
                    c.PlayReaction(c.config.dustReactPose, c.config.dustReactMotion, 1.2f);
                Remark?.Invoke(c, lines[UnityEngine.Random.Range(0, lines.Length)]);
                break;   // 한 번에 한 명만
            }
        }

        /// <summary>테스트용: 다음 확인 때 모든 친구가 바로 반응할 수 있게.</summary>
        public void ResetRemarkTimers()
        {
            _nextRemark.Clear();
            foreach (var c in CharacterController2D.All) _nextRemark[c] = 0.0;
            _remarkCheck = 0f;
        }
    }
}
