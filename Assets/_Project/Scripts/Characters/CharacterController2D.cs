using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    public enum PlanKind { Idle, Walk, Behavior }

    public class ActionPlan
    {
        public PlanKind kind;
        public BehaviorData behavior;
        public Furniture furniture;
        public int slot = -1;
        public Vector2 target;
        public bool forced;

        public string Label => kind switch
        {
            PlanKind.Behavior => behavior ? $"{behavior.id} {behavior.displayName}" : "?",
            PlanKind.Walk => "산책",
            _ => "대기",
        };
    }

    /// <summary>
    /// 캐릭터 1명의 상태 흐름: 대기 → 행동 선택 → 이동 → 사용 → 완료 → 대기.
    /// 무엇을 할지는 BehaviorScheduler가 정하고, 이 컴포넌트는 실행만 한다.
    /// </summary>
    public class CharacterController2D : MonoBehaviour
    {
        public enum Phase { Waiting, Moving, Interacting, Event }

        public static readonly List<CharacterController2D> All = new List<CharacterController2D>();
        /// <summary>행동을 처음 해 본 순간 (추억·발견 보상 연결용).</summary>
        public static event Action<CharacterController2D, BehaviorData> BehaviorDiscovered;

        public CharacterConfig config;
        public SpriteMotionController motion;

        public CharacterState State = new CharacterState();
        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public ActionPlan CurrentPlan { get; private set; } = new ActionPlan();
        public float Happiness { get; private set; }

        float _timer;          // 게임 초
        float _moveTime;       // 실제 초 (끼임 방지)
        float _walkFrameTimer;
        bool _walkFrame;

        const float ArriveDistance = 0.04f;
        const float SeparationRadius = 0.85f;
        const float MaxMoveSeconds = 15f;

        GameBalance Balance => BehaviorScheduler.I ? BehaviorScheduler.I.balance : null;
        double Now => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            for (int i = 0; i < State.needs.Length; i++)
                State.needs[i] = Mathf.Clamp(config.startingNeed + UnityEngine.Random.Range(-15f, 15f), 0f, 100f);
            motion.tempo = config.motionTempo;
            Wait(UnityEngine.Random.Range(0.5f, 2.5f));
        }

        void Update()
        {
            var b = Balance;
            if (!b) return;
            float dtGame = GameClock.I ? GameClock.I.DeltaGame : Time.deltaTime;

            State.Decay(dtGame / 60f, b, config);
            State.TickEmotion(Now);
            Happiness = State.Happiness(b, Now);

            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    ShowIdle(b);
                    _timer -= dtGame;
                    if (_timer <= 0f) Decide();
                    break;
                case Phase.Moving:
                    Move(b);
                    break;
                case Phase.Interacting:
                    _timer -= dtGame;
                    if (_timer <= 0f) Complete(b);
                    break;
            }
        }

        void LateUpdate()
        {
            int bias = 0;
            if (CurrentPhase == Phase.Interacting && CurrentPlan.furniture)
                bias = CurrentPlan.furniture.data.userInFront ? 2 : -2;
            motion.spriteRenderer.sortingOrder = SortOrder.FromY(transform.position.y) + bias;
        }

        // ---------- 흐름 ----------

        void Decide()
        {
            var plan = BehaviorScheduler.I.Choose(this);
            Execute(plan);
        }

        void Execute(ActionPlan plan)
        {
            CurrentPlan = plan;
            switch (plan.kind)
            {
                case PlanKind.Idle:
                    CurrentPhase = Phase.Waiting;
                    _timer = UnityEngine.Random.Range(4f, 9f);
                    break;
                case PlanKind.Walk:
                    plan.target = BehaviorScheduler.I.PickFreeSpot(this);
                    BeginMove();
                    break;
                case PlanKind.Behavior:
                    if (plan.furniture) plan.target = plan.furniture.GetUsePoint(plan.slot);
                    // 가구 없는 행동은 제자리에서, 다만 친구와 붙어 있으면 빈 곳으로 옮겨서
                    else plan.target = TooCloseToOthers(transform.position) ? BehaviorScheduler.I.PickFreeSpot(this) : (Vector2)transform.position;
                    BeginMove();
                    break;
            }
        }

        void BeginMove()
        {
            CurrentPhase = Phase.Moving;
            _moveTime = 0f;
            motion.SetMotion(MotionType.Bounce);
        }

        void Move(GameBalance b)
        {
            Vector2 pos = transform.position;
            Vector2 to = CurrentPlan.target - pos;
            float dist = to.magnitude;
            _moveTime += Time.deltaTime;

            if (dist <= ArriveDistance || _moveTime > MaxMoveSeconds)
            {
                if (dist > ArriveDistance) { AbortPlan(); return; } // 끼임 방지
                transform.position = CurrentPlan.target;
                Arrive(b);
                return;
            }

            bool night = GameClock.I && GameClock.I.Period == TimeOfDay.Night;
            float speed = config.walkSpeed * (night ? b.nightWalkSpeed : 1f);
            Vector2 step = to / dist * speed;

            // 다른 친구와 겹치지 않게 살짝 비켜 간다 (목표 근처에서는 약하게)
            Vector2 sep = Vector2.zero;
            foreach (var o in All)
            {
                if (o == this) continue;
                Vector2 d = pos - (Vector2)o.transform.position;
                float m = d.magnitude;
                if (m < SeparationRadius && m > 0.001f)
                    sep += d / m * (SeparationRadius - m) / SeparationRadius;
            }
            sep *= speed * Mathf.Clamp01(dist / 0.6f) * 0.9f;

            Vector2 delta = (step + sep) * Time.deltaTime;
            if (delta.magnitude > dist) delta = to;
            transform.position = pos + delta;

            // 걷기: 서기/걷기 포즈 교대 + 바운스
            motion.SetFacing(Mathf.Abs(to.x) > 0.05f ? (int)Mathf.Sign(to.x) : 0);
            _walkFrameTimer -= Time.deltaTime * config.motionTempo;
            if (_walkFrameTimer <= 0f)
            {
                _walkFrameTimer = 0.24f;
                _walkFrame = !_walkFrame;
                motion.SetPose(config.GetPose(_walkFrame ? "walk" : "stand"), false);
            }
        }

        void Arrive(GameBalance b)
        {
            var plan = CurrentPlan;
            if (plan.kind == PlanKind.Walk)
            {
                Wait(UnityEngine.Random.Range(b.nextDecisionDelay.x, b.nextDecisionDelay.y));
                return;
            }
            if (plan.furniture && !plan.furniture.IsUsedBy(this)) { AbortPlan(); return; }

            CurrentPhase = Phase.Interacting;
            var bd = plan.behavior;
            _timer = UnityEngine.Random.Range(bd.durationRange.x, bd.durationRange.y);
            if (plan.furniture) motion.SetFacing(plan.furniture.GetFacing(plan.slot));
            motion.SetPose(config.GetPose(bd.poseKey));
            motion.SetMotion(bd.motion);
        }

        void Complete(GameBalance b)
        {
            var plan = CurrentPlan;
            var bd = plan.behavior;
            double now = Now;
            bool first = !State.discovered.Contains(bd.id);

            State.AddNeed(bd.need, bd.needRestore);
            State.RecordBehavior(bd.id, now, bd.cooldownSeconds);
            if (config.GetWeight(bd.category) >= b.preferredWeightThreshold)
                State.preferredCompletions.Add(now);
            if (bd.completeEmotion != Emotion.Calm && UnityEngine.Random.value < bd.completeEmotionChance)
                State.SetEmotion(bd.completeEmotion, now,
                    UnityEngine.Random.Range(b.emotionDurationMinutes.x, b.emotionDurationMinutes.y));

            if (first) BehaviorDiscovered?.Invoke(this, bd);
            motion.Pop();

            if (plan.furniture)
            {
                // 가구에서 내려와 자리를 비워 준다 (다음 친구와 겹치지 않게)
                plan.furniture.Release(this);
                CurrentPlan = new ActionPlan { kind = PlanKind.Walk, target = BehaviorScheduler.I.PickFreeSpot(this, 1.6f) };
                BeginMove();
                return;
            }
            Wait(UnityEngine.Random.Range(b.nextDecisionDelay.x, b.nextDecisionDelay.y));
        }

        bool TooCloseToOthers(Vector2 p)
        {
            foreach (var o in All)
                if (o != this && Vector2.Distance(p, o.transform.position) < SeparationRadius) return true;
            return false;
        }

        void Wait(float gameSeconds)
        {
            CurrentPhase = Phase.Waiting;
            CurrentPlan = new ActionPlan { kind = PlanKind.Idle };
            _timer = gameSeconds;
        }

        void AbortPlan()
        {
            if (CurrentPlan.furniture) CurrentPlan.furniture.Release(this);
            Wait(0.5f);
        }

        // ---------- 외부 요청 ----------

        /// <summary>쓰던(가려던) 가구가 치워졌다: 정상 종료하고 새 목적지를 찾는다.</summary>
        public void OnFurnitureLost(Furniture f)
        {
            if (CurrentPlan.furniture == f) Wait(0.5f);
        }

        /// <summary>곧 다음 행동을 고르게 한다 (구매 직후 보장 규칙). 대기·산책 중이면 즉시.</summary>
        public void RequestDecisionWithin(float gameSeconds)
        {
            if (CurrentPhase == Phase.Event) return;
            if (CurrentPhase == Phase.Waiting || CurrentPlan.kind == PlanKind.Walk)
            {
                if (CurrentPlan.furniture) CurrentPlan.furniture.Release(this);
                Decide();
            }
            else if (CurrentPhase == Phase.Interacting)
            {
                _timer = Mathf.Min(_timer, gameSeconds);
            }
        }

        // ---------- 대기 연출 ----------

        void ShowIdle(GameBalance b)
        {
            var band = CharacterState.Band(Happiness, b);
            string pose = "stand";
            MotionType m = MotionType.Breathe;

            switch (State.emotion)
            {
                case Emotion.Joy: pose = "happy"; m = MotionType.Bounce; break;
                case Emotion.Angry: pose = "angry"; m = MotionType.Shake; break;
                case Emotion.Sulky: pose = "sulk"; m = MotionType.SlowBreathe; break;
                case Emotion.Worry: pose = "worry"; m = MotionType.Shake; break;
                case Emotion.Shy: pose = "shy"; m = MotionType.Sway; break;
                case Emotion.Sleepy: pose = "sleep"; m = MotionType.SlowBreathe; break;
                default:
                    if (band == HappinessBand.Gloomy) { pose = "sit"; m = MotionType.SlowBreathe; }
                    else if (band == HappinessBand.Excited) { m = MotionType.Sway; }
                    break;
            }
            if (!config.HasPose(pose)) pose = "stand";
            motion.SetPose(config.GetPose(pose));
            motion.SetMotion(m);
        }
    }
}
