using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    public enum PlanKind { Idle, Walk, Behavior, Scene }

    public class ActionPlan
    {
        public PlanKind kind;
        public BehaviorData behavior;
        public Furniture furniture;
        public int slot = -1;
        public Vector2 target;
        public bool forced;
        public InteractionData scene;   // PlanKind.Scene: 친구에게 걸어가 할 장면

        public string Label => kind switch
        {
            PlanKind.Behavior => behavior ? $"{behavior.id} {behavior.displayName}" : "?",
            PlanKind.Scene => scene ? $"{scene.id} {scene.displayName}" : "장면?",
            PlanKind.Walk => "산책",
            _ => "대기",
        };
    }

    /// <summary>
    /// 캐릭터 1명의 상태 흐름: 대기 → 행동 선택 → 이동(경로) → 사용 → 완료 → 대기.
    /// 무엇을 할지는 BehaviorScheduler가 정하고, 이 컴포넌트는 실행만 한다.
    /// </summary>
    public class CharacterController2D : MonoBehaviour
    {
        public enum Phase { Waiting, Moving, Interacting, Event }

        public static readonly List<CharacterController2D> All = new List<CharacterController2D>();
        /// <summary>행동을 처음 해 본 순간 (추억·발견 보상 연결용).</summary>
        public static event Action<CharacterController2D, BehaviorData> BehaviorDiscovered;
        /// <summary>친구 화면의 숨긴 선호가 공개된 순간 (가구 첫 사용, 선호 시간대).</summary>
        public static event Action<CharacterController2D> PreferenceRevealed;
        /// <summary>행동을 마친 순간 (모래알 톡 연출 등).</summary>
        public static event Action<CharacterController2D, BehaviorData> BehaviorCompleted;
        /// <summary>감정이 새로 붙은 순간 (머리 위 감정 아이콘).</summary>
        public static event Action<CharacterController2D, Emotion> EmotionChanged;
        /// <summary>이 친구가 그 가구를 처음 써 본 순간 (가구 종류 기준).</summary>
        public static event Action<CharacterController2D, FurnitureData> FurnitureFirstUsed;
        /// <summary>행동을 하러 걷기 시작한 순간 (머리 위 생각 풍선).</summary>
        public static event Action<CharacterController2D, BehaviorData> BehaviorHeadingTo;
        /// <summary>가구 앞에 도착해 행동을 시작한 순간 (행동 효과음).</summary>
        public static event Action<CharacterController2D, BehaviorData> BehaviorStarted;

        public CharacterConfig config;
        public SpriteMotionController motion;

        public CharacterState State = new CharacterState();
        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public ActionPlan CurrentPlan { get; private set; } = new ActionPlan();
        public float Happiness { get; private set; }
        /// <summary>남은 경로 (디버그·테스트용).</summary>
        public IReadOnlyList<Vector2> Path => _path;

        float _timer;          // 게임 초
        float _moveTime;       // 실제 초 (끼임 방지)
        float _walkFrameTimer;
        bool _walkFrame;
        readonly List<Vector2> _path = new List<Vector2>();
        bool _repathPending;
        float _reactLeft;      // 터치 반응 남은 시간 (실제 초)
        Sprite _behaviorPose;  // 이번 행동에 고른 포즈 (변형 중 하나)
        string _idleKey;       // 대기 포즈 키와 고른 변형 (매 프레임 다시 고르지 않게)
        Sprite _idlePose;

        const float ArriveDistance = 0.04f;
        const float SeparationRadius = 0.7f;
        const float MaxMoveSeconds = 20f;

        GameBalance Balance => BehaviorScheduler.I ? BehaviorScheduler.I.balance : null;
        double Now => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            if (RoomGrid.I) RoomGrid.I.Changed -= OnGridChanged;
        }

        bool _stateRestored;

        /// <summary>방 만족도 (좋아하는 분위기·가구, 방 등급, 먼지 × 민감도). 행복도에 더해진다.</summary>
        public float RoomSatisfaction => RoomScore.I ? RoomScore.I.SatisfactionOf(config).Total : 0f;

        /// <summary>저장 데이터 복원용. Start 전에 불러야 시작 욕구를 덮어쓰지 않는다.</summary>
        public void RestoreState(CharacterState s, Vector2? feet)
        {
            State = s;
            _stateRestored = true;
            if (feet.HasValue)
            {
                Vector2 p = feet.Value;
                var g = RoomGrid.I;
                if (g)
                {
                    var r = g.WorldRect;
                    p = new Vector2(Mathf.Clamp(p.x, r.xMin + 0.1f, r.xMax - 0.1f), Mathf.Clamp(p.y, r.yMin + 0.1f, r.yMax - 0.1f));
                    p = g.NearestFreePoint(p);
                }
                transform.position = new Vector3(p.x, p.y, transform.position.z);
            }
        }

        void Start()
        {
            if (!_stateRestored)
                for (int i = 0; i < State.needs.Length; i++)
                    State.needs[i] = Mathf.Clamp(config.startingNeed + UnityEngine.Random.Range(-15f, 15f), 0f, 100f);
            motion.tempo = config.motionTempo;
            if (RoomGrid.I) RoomGrid.I.Changed += OnGridChanged;
            Wait(UnityEngine.Random.Range(0.5f, 2.5f));
        }

        void Update()
        {
            var b = Balance;
            if (!b) return;
            float dtGame = GameClock.I ? GameClock.I.DeltaGame : Time.deltaTime;
            UpdateHold();

            State.Decay(dtGame / 60f, b, config);
            State.TickEmotion(Now);
            Happiness = Mathf.Clamp(State.Happiness(b, Now) + RoomSatisfaction, 0f, 100f);   // 방 취향·먼지에 따라 친구마다 다르게

            if (_repathPending) { _repathPending = false; HandleGridChange(); }

            // 터치 반응 중: 하던 행동(사용 타이머)은 그대로 흐르고, 대기·이동만 잠깐 멈춘다
            if (_reactLeft > 0f)
            {
                _reactLeft -= Time.deltaTime;
                if (_reactLeft <= 0f) EndReaction();
            }
            bool reacting = _reactLeft > 0f;

            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    if (reacting) break;
                    ShowIdle(b);
                    if (IsScripted) break;
                    _timer -= dtGame;
                    if (_timer <= 0f) Decide();
                    break;
                case Phase.Moving:
                    if (!reacting) Move(b);
                    break;
                case Phase.Interacting:
                    if (InteractionPaused) break;   // 친구와 짝 장면 중: 하던 일은 잠깐 멈춤
                    _timer -= dtGame;
                    if (_timer <= 0f) Complete(b);
                    break;
            }
        }

        void LateUpdate()
        {
            if (IsHeld || _dropping) { motion.spriteRenderer.sortingOrder = 30000; return; }   // 들려 있으면 맨 앞
            // 화면 아래(발이 낮을수록) 앞. 가구를 쓰는 중이면 그 가구 바로 앞(앉기) 또는 뒤(식탁 너머)
            int own = SortOrder.FromY(transform.position.y);
            motion.spriteRenderer.sortingOrder = CurrentPhase == Phase.Interacting && CurrentPlan.furniture
                ? SortOrder.ForUser(own, CurrentPlan.furniture, CurrentPlan.slot) : own;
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
                    // 가구 칸 안에서 멍하니 서 있지 않게
                    if (StandingOnFurniture()) StepAside();
                    break;
                case PlanKind.Walk:
                    plan.target = BehaviorScheduler.I.PickFreeSpot(this);
                    BeginMove();
                    break;
                case PlanKind.Behavior:
                    if (plan.furniture) plan.target = plan.furniture.GetUsePoint(plan.slot);
                    // 가구 없는 행동은 제자리에서, 다만 친구와 붙어 있거나 가구 칸 위면 빈 곳으로 옮겨서
                    else plan.target = TooCloseToOthers(transform.position) || StandingOnFurniture()
                        ? BehaviorScheduler.I.PickFreeSpot(this, 1.6f) : (Vector2)transform.position;
                    BeginMove();
                    break;
                case PlanKind.Scene:
                    // 친구에게 장면을 건다: 실행기가 연출로 넘긴다. 못 시작하면(거절 대사 없음 등) 잠깐 쉬었다 다시 고른다
                    var fi = FriendInteractions.I;
                    if (fi && plan.scene && fi.TryStart(plan.scene, this, FriendInteractions.Character(plan.scene.partnerId))) break;
                    Wait(1f);
                    break;
            }
        }

        void BeginMove()
        {
            _moveTime = 0f;
            if (!BuildPath())
            {
                // 길이 없다: 잠시 이 행동을 고르지 않게 하고 쉰다
                if (CurrentPlan.kind == PlanKind.Behavior && CurrentPlan.behavior && Balance)
                    State.cooldowns[CurrentPlan.behavior.id] = Now + Balance.unreachableRetrySeconds;
                AbortPlan();
                return;
            }
            CurrentPhase = Phase.Moving;
            motion.SetMotion(MotionType.Bounce);
            if (CurrentPlan.kind == PlanKind.Behavior && CurrentPlan.behavior && _path.Count > 1)
                BehaviorHeadingTo?.Invoke(this, CurrentPlan.behavior);
        }

        bool BuildPath()
        {
            _path.Clear();
            var grid = RoomGrid.I;
            Vector2 pos = transform.position;
            if (!grid) { _path.Add(CurrentPlan.target); return true; }
            if ((CurrentPlan.target - pos).sqrMagnitude < ArriveDistance * ArriveDistance) { _path.Add(CurrentPlan.target); return true; }
            var p = grid.FindPath(pos, CurrentPlan.target, CurrentPlan.furniture);
            if (p == null) return false;
            _path.AddRange(p);
            return true;
        }

        void Move(GameBalance b)
        {
            _moveTime += Time.deltaTime;
            if (_moveTime > MaxMoveSeconds) { AbortPlan(); return; } // 끼임 방지 (연출 걷기면 그 자리에 멈춤)
            if (_path.Count == 0) { Arrive(b); return; }

            Vector2 pos = transform.position;
            Vector2 wp = _path[0];
            Vector2 to = wp - pos;
            float dist = to.magnitude;
            bool last = _path.Count == 1;

            bool night = GameClock.I && GameClock.I.Period == TimeOfDay.Night;
            float speed = config.walkSpeed * (night ? b.nightWalkSpeed : 1f);
            float stepLen = speed * Time.deltaTime;

            if (dist <= Mathf.Max(ArriveDistance, last ? 0f : stepLen))
            {
                transform.position = wp;
                _path.RemoveAt(0);
                if (_path.Count == 0) Arrive(b);
                return;
            }

            Vector2 delta = to / dist * stepLen;

            // 친구와 겹치지 않게 살짝 비켜 간다. 목표 근처에서는 약하게, 가구 칸으로는 밀지 않는다.
            Vector2 sep = Vector2.zero;
            foreach (var o in All)
            {
                if (o == this) continue;
                Vector2 d = pos - (Vector2)o.transform.position;
                float m = d.magnitude;
                if (m < SeparationRadius && m > 0.001f)
                    sep += d / m * (SeparationRadius - m) / SeparationRadius;
            }
            float remaining = DistanceAlongPath(pos);
            sep *= stepLen * Mathf.Clamp01(remaining / 0.6f) * 0.6f;
            Vector2 next = pos + delta + sep;
            if (RoomGrid.I && !RoomGrid.I.IsFreeWorld(next, CurrentPlan.furniture) && RoomGrid.I.IsFreeWorld(pos, CurrentPlan.furniture))
                next = pos + delta;
            transform.position = next;

            // 걷기: 서기/걷기 포즈 교대 + 바운스
            motion.SetFacing(Mathf.Abs(to.x) > 0.05f ? (int)Mathf.Sign(to.x) : 0);
            _walkFrameTimer -= Time.deltaTime * config.motionTempo;
            if (_walkFrameTimer <= 0f)
            {
                _walkFrameTimer = 0.24f;
                _walkFrame = !_walkFrame;
                // 두 번째 걷기 프레임(walk2)이 있으면 걷기 두 장을 번갈아, 없으면 서기와 번갈아
                string second = config.HasPose("walk2") ? "walk2" : "stand";
                motion.SetPose(config.GetPose(_walkFrame ? "walk" : second), false);
            }
        }

        float DistanceAlongPath(Vector2 pos)
        {
            float d = 0f; Vector2 a = pos;
            foreach (var p in _path) { d += Vector2.Distance(a, p); a = p; }
            return d;
        }

        void Arrive(GameBalance b)
        {
            var plan = CurrentPlan;
            transform.position = plan.target;
            if (IsScripted) { StopScriptedWalk(); return; }
            if (plan.kind == PlanKind.Walk || plan.kind == PlanKind.Idle)
            {
                Wait(UnityEngine.Random.Range(b.nextDecisionDelay.x, b.nextDecisionDelay.y));
                return;
            }
            if (plan.furniture && (!plan.furniture.IsUsedBy(this) || !plan.furniture.Interactable)) { AbortPlan(); return; }

            CurrentPhase = Phase.Interacting;
            InteractionPaused = false;
            var bd = plan.behavior;
            _timer = UnityEngine.Random.Range(bd.durationRange.x, bd.durationRange.y);
            if (plan.furniture) motion.SetFacing(plan.furniture.GetFacing(plan.slot));
            _behaviorPose = config.GetPoseVariant(bd.poseKey);
            motion.SetPose(_behaviorPose);
            motion.SetMotion(bd.motion);
            BehaviorStarted?.Invoke(this, bd);
        }

        void Complete(GameBalance b)
        {
            var plan = CurrentPlan;
            var bd = plan.behavior;
            double now = Now;
            bool first = !State.discovered.Contains(bd.id);
            bool revealed = false;

            State.AddNeed(bd.need, bd.needRestore);
            State.RecordBehavior(bd.id, now, bd.cooldownSeconds);
            if (config.GetWeight(bd.category) >= b.preferredWeightThreshold)
                State.preferredCompletions.Add(now);
            if (bd.completeEmotion != Emotion.Calm && UnityEngine.Random.value < bd.completeEmotionChance)
                SetEmotion(bd.completeEmotion, UnityEngine.Random.Range(b.emotionDurationMinutes.x, b.emotionDurationMinutes.y));

            bool firstFurniture = false;
            if (plan.furniture)
            {
                firstFurniture = !State.HasUsed(plan.furniture.data.id);
                revealed |= firstFurniture;
                State.RecordFurnitureUse(plan.furniture.data.id);
            }
            if (!State.preferredPeriodRevealed && GameClock.I && GameClock.I.Period == config.preferredPeriod)
            {
                State.preferredPeriodRevealed = true;
                revealed = true;
            }

            if (first) BehaviorDiscovered?.Invoke(this, bd);
            if (firstFurniture) FurnitureFirstUsed?.Invoke(this, plan.furniture.data);
            if (revealed) PreferenceRevealed?.Invoke(this);
            BehaviorCompleted?.Invoke(this, bd);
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

        void Wait(float gameSeconds)
        {
            InteractionPaused = false;
            CurrentPhase = Phase.Waiting;
            CurrentPlan = new ActionPlan { kind = PlanKind.Idle };
            _path.Clear();
            _timer = gameSeconds;
        }

        void AbortPlan()
        {
            if (CurrentPlan.furniture) CurrentPlan.furniture.Release(this);
            if (IsScripted) { StopScriptedWalk(); return; }
            Wait(0.5f);
        }

        void StepAside()
        {
            CurrentPlan = new ActionPlan { kind = PlanKind.Walk, target = RoomGrid.I.NearestFreePoint(transform.position) };
            if (StandingOnFurniture()) CurrentPlan.target = BehaviorScheduler.I.PickFreeSpot(this, 1.6f);
            BeginMove();
        }

        bool TooCloseToOthers(Vector2 p)
        {
            foreach (var o in All)
                if (o != this && Vector2.Distance(p, o.transform.position) < SeparationRadius) return true;
            return false;
        }

        bool StandingOnFurniture()
        {
            var g = RoomGrid.I;
            if (!g) return false;
            var occ = g.OccupantAt(g.WorldToCell(transform.position));
            return occ && !(CurrentPhase == Phase.Interacting && occ == CurrentPlan.furniture);
        }

        // ---------- 외부 변화 ----------

        void OnGridChanged() => _repathPending = true; // 한 프레임에 여러 번 바뀌어도 한 번만 처리

        void HandleGridChange()
        {
            switch (CurrentPhase)
            {
                case Phase.Moving:
                    if (CurrentPlan.kind == PlanKind.Walk && RoomGrid.I && !RoomGrid.I.IsFreeWorld(CurrentPlan.target))
                        CurrentPlan.target = BehaviorScheduler.I.PickFreeSpot(this);
                    if (!BuildPath()) AbortPlan();
                    break;
                case Phase.Waiting:
                    if (StandingOnFurniture()) StepAside(); // 내 자리에 가구가 놓였다
                    break;
                case Phase.Interacting:
                    if (!CurrentPlan.furniture && StandingOnFurniture()) StepAside();
                    break;
            }
        }

        /// <summary>쓰던(가려던) 가구가 옮겨지거나 치워졌다: 정상 종료하고 새 목적지를 찾는다.</summary>
        public void OnFurnitureLost(Furniture f)
        {
            if (CurrentPlan.furniture != f) return;
            bool wasUsing = CurrentPhase == Phase.Interacting;
            CurrentPlan.furniture = null;
            Wait(0.5f);
            if (wasUsing) motion.Pop();
        }

        /// <summary>곧 다음 행동을 고르게 한다 (구매 직후 보장 규칙). 대기·산책 중이면 즉시.</summary>
        public void RequestDecisionWithin(float gameSeconds)
        {
            if (CurrentPhase == Phase.Event || IsHeld || _dropping || IsScripted) return;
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

        /// <summary>감정을 붙이고 알린다 (게임 분 단위).</summary>
        public void SetEmotion(Emotion e, float minutes)
        {
            State.SetEmotion(e, Now, minutes);
            _idleKey = null;   // 대기 포즈를 새 감정에 맞게 다시 고른다
            EmotionChanged?.Invoke(this, e);
        }

        // ---------- 잡기 ----------

        /// <summary>손에 들려 있는 중.</summary>
        public bool IsHeld { get; private set; }
        /// <summary>내려놓아 떨어지는 중.</summary>
        public bool IsDropping => _dropping;
        public static event Action<CharacterController2D> Landed;

        Vector2 _holdTarget, _holdVel, _dropFrom, _dropTo;
        float _swing, _swingVel, _dropT, _dropDur;
        bool _dropping;

        /// <summary>
        /// 가구를 쓰던 중 친구와 짝 장면을 하는 동안 사용 시간이 흐르지 않는다 (FriendInteractions가 켜고 끈다).
        /// 대기·연출·잡기로 바뀌면 저절로 꺼진다.
        /// </summary>
        public bool InteractionPaused { get; set; }

        /// <summary>연출(프롤로그 등)이 직접 움직이는 중: 스스로 행동을 고르지 않는다.</summary>
        public bool IsScripted { get; private set; }

        /// <summary>연출 시작: 하던 일을 그만두고 제자리에 멈춘다. 위치·포즈는 연출이 정한다.</summary>
        public void BeginScripted()
        {
            if (IsHeld) EndHold();
            if (CurrentPlan.furniture) CurrentPlan.furniture.Release(this);
            _reactLeft = 0f;
            _dropping = false;
            _path.Clear();
            InteractionPaused = false;
            CurrentPlan = new ActionPlan { kind = PlanKind.Idle };
            CurrentPhase = Phase.Event;
            IsScripted = true;
        }

        /// <summary>연출 끝: 잠시 서 있다가 평소처럼 지낸다.</summary>
        public void EndScripted(float waitGameSeconds = 3f)
        {
            if (!IsScripted) return;
            IsScripted = false;
            if (IsHeld || _dropping) return;   // 들려 있으면 손을 놓을 때 알아서 돌아간다
            Wait(waitGameSeconds);
        }

        /// <summary>연출 중 길을 찾아 걸어가는 중.</summary>
        public bool IsScriptedWalking => IsScripted && CurrentPhase == Phase.Moving;

        /// <summary>연출 중 target까지 길을 찾아 걷는다 (평소 걷기와 같음). 도착하면 연출 상태로 멈춘다. 길이 없으면 false.</summary>
        public bool ScriptedWalkTo(Vector2 target)
        {
            if (!IsScripted || IsHeld || _dropping) return false;
            CurrentPlan = new ActionPlan { kind = PlanKind.Walk, target = target };
            _moveTime = 0f;
            if (!BuildPath()) { StopScriptedWalk(); return false; }
            CurrentPhase = Phase.Moving;
            motion.SetMotion(MotionType.Bounce);
            return true;
        }

        void StopScriptedWalk()
        {
            _path.Clear();
            CurrentPlan = new ActionPlan { kind = PlanKind.Idle };
            CurrentPhase = Phase.Event;
            motion.SetPose(config.GetPose("stand"), false);
            motion.SetMotion(MotionType.Breathe);
        }

        /// <summary>들어 올린다: 하던 행동은 끝내지 않고 그만두며(보상 없음), 매달린 포즈로 바꾼다.</summary>
        public void BeginHold(Vector2 grabPoint)
        {
            if (IsHeld) return;
            if (CurrentPlan.furniture) CurrentPlan.furniture.Release(this);
            InteractionPaused = false;
            _reactLeft = 0f;
            _dropping = false;
            _path.Clear();
            CurrentPlan = new ActionPlan { kind = PlanKind.Idle };
            CurrentPhase = Phase.Event;
            IsHeld = true;
            _holdTarget = grabPoint;
            _holdVel = Vector2.zero;
            _swing = 0f; _swingVel = 0f;
            var pose = config.HasPose(config.heldPose) ? config.GetPose(config.heldPose) : config.GetPose("surprise") ?? config.GetPose("stand");
            motion.SetPose(pose);
            motion.SetMotion(MotionType.None);
            motion.Pop();
            // 피벗이 머리 위인 그림이면 손끝에 머리가 오도록 바로 옮긴다
            transform.position = new Vector3(grabPoint.x, grabPoint.y, transform.position.z);
        }

        /// <summary>들고 있는 손 위치 (월드). 방 안쪽으로만.</summary>
        public void HoldAt(Vector2 grabPoint)
        {
            if (!IsHeld) return;
            var g = RoomGrid.I;
            if (g)
            {
                var r = g.WorldRect;
                grabPoint.x = Mathf.Clamp(grabPoint.x, r.xMin + 0.2f, r.xMax - 0.2f);
                grabPoint.y = Mathf.Clamp(grabPoint.y, r.yMin + 1.4f, r.yMax + 4.0f);
            }
            _holdTarget = grabPoint;
        }

        /// <summary>손을 놓는다: 아래 바닥의 빈 곳으로 톡 떨어진다.</summary>
        public void EndHold()
        {
            if (!IsHeld) return;
            IsHeld = false;
            motion.swing = 0f;
            float hang = motion.spriteRenderer.bounds.size.y * 0.92f;
            Vector2 feet = (Vector2)transform.position - new Vector2(0f, hang);
            Vector2 land = feet;
            var g = RoomGrid.I;
            if (g)
            {
                var r = g.WorldRect;
                land.x = Mathf.Clamp(land.x, r.xMin + 0.3f, r.xMax - 0.3f);
                land.y = Mathf.Clamp(land.y, r.yMin + 0.3f, r.yMax - 0.3f);   // 벽에 대고 놓으면 바닥 위끝으로
                land = g.NearestFreePoint(land);
            }
            // 서 있는 포즈(발 피벗)로 바꾸고 같은 자리에서 떨어지기 시작
            motion.SetPose(config.GetPose(config.HasPose("surprise") ? "surprise" : "stand"));
            _dropFrom = new Vector2(land.x, Mathf.Max(feet.y, land.y));
            _dropTo = land;
            transform.position = new Vector3(_dropFrom.x, _dropFrom.y, transform.position.z);
            _dropDur = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, _dropFrom.y - _dropTo.y) / 9f) * 1.4f, 0.12f, 0.45f);
            _dropT = 0f;
            _dropping = true;
        }

        void UpdateHold()
        {
            float dt = Time.deltaTime;
            if (IsHeld)
            {
                Vector2 pos = transform.position;
                Vector2 next = Vector2.Lerp(pos, _holdTarget, 1f - Mathf.Exp(-22f * dt));
                Vector2 vel = dt > 0f ? (next - pos) / dt : Vector2.zero;
                _holdVel = Vector2.Lerp(_holdVel, vel, 0.3f);
                transform.position = new Vector3(next.x, next.y, transform.position.z);
                // 진자: 손이 오른쪽으로 가면 몸은 뒤로(왼쪽) 처진다 → 반시계(+) 회전
                float target = Mathf.Clamp(_holdVel.x * 9f, -38f, 38f) + Mathf.Sin(Time.time * 2.4f) * 3f;
                _swingVel += (target - _swing) * 60f * dt;
                _swingVel *= Mathf.Exp(-8f * dt);
                _swing += _swingVel * dt;
                motion.swing = _swing;
                return;
            }
            if (!_dropping) return;
            _dropT += dt;
            float k = Mathf.Clamp01(_dropT / _dropDur);
            Vector2 p = Vector2.Lerp(_dropFrom, _dropTo, k * k);   // 점점 빨리
            transform.position = new Vector3(p.x, p.y, transform.position.z);
            if (k < 1f) return;
            _dropping = false;
            // 착지: 찌부 → 잠깐 착지 포즈 → 하던 대로
            Wait(UnityEngine.Random.Range(1.5f, 3f));
            PlayReaction(config.landPose, config.landMotion, 1.4f, squish: true);
            Landed?.Invoke(this);
        }

        // ---------- 터치 반응 ----------

        public bool IsReacting => _reactLeft > 0f;

        /// <summary>자는 중 (낮잠·수면 행동, 졸린 감정): 탭해도 깨우지 않는다.</summary>
        public bool IsSleeping =>
            (CurrentPhase == Phase.Interacting && CurrentPlan.behavior && CurrentPlan.behavior.poseKey == "sleep")
            || (CurrentPhase == Phase.Waiting && State.emotion == Emotion.Sleepy);

        /// <summary>머리 위 (말풍선·하트 위치).</summary>
        public Vector3 HeadWorld
        {
            get
            {
                var b = motion.spriteRenderer.bounds;
                return new Vector3(b.center.x, b.max.y, 0f);
            }
        }

        /// <summary>
        /// 1~2초 짧은 반응: 포즈·모션을 잠깐 바꾸고 끝나면 하던 대로 돌아간다. 진행 중인 행동은 끊지 않는다.
        /// poseKey가 없거나 비어 있으면 지금 포즈를 유지한다.
        /// </summary>
        public void PlayReaction(string poseKey, MotionType motionType, float seconds, bool squish = false)
        {
            _reactLeft = Mathf.Max(_reactLeft, seconds);
            if (!string.IsNullOrEmpty(poseKey) && config.HasPose(poseKey)) motion.SetPose(config.GetPose(poseKey));
            else motion.Pop();
            if (motionType != MotionType.None) motion.SetMotion(motionType);
            if (squish) motion.Squish(seconds * 0.7f);
        }

        void EndReaction()
        {
            _reactLeft = 0f;
            switch (CurrentPhase)
            {
                case Phase.Interacting when CurrentPlan.behavior:
                    motion.SetPose(_behaviorPose ? _behaviorPose : config.GetPose(CurrentPlan.behavior.poseKey));
                    motion.SetMotion(CurrentPlan.behavior.motion);
                    break;
                case Phase.Moving:
                    motion.SetPose(config.GetPose("stand"));
                    motion.SetMotion(MotionType.Bounce);
                    break;
                // Waiting: 다음 프레임 ShowIdle이 되돌린다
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
            if (pose != _idleKey || !_idlePose) { _idleKey = pose; _idlePose = config.GetPoseVariant(pose); }
            motion.SetPose(_idlePose);
            motion.SetMotion(m);
        }
    }
}
