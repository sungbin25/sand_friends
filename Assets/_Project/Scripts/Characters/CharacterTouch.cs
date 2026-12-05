using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SandFriends
{
    public enum TouchReactionKind
    {
        Greet,    // 탭: 성격별 인사 + 말풍선, 사교 +5 (30초 쿨다운)
        Repeat,   // 쿨다운 중 탭: 살짝 움찔만
        Spam,     // 연속 탭: 몽지 삐침 / 우몽 책으로 얼굴 가리기
        Sleep,    // 자는 친구 탭: 깨우지 않음
        Pet,      // 길게 누르기: 말랑거림 + 하트, 행복도 +3 (하루 10회)
        Grab,     // 꾹 누른 채 끌기: 번쩍 들려 매달림
        Dangle,   // 오래 들고 있을 때 가끔 한마디
        Drop,     // 손을 놓아 내려놓음
    }

    public struct TouchReaction
    {
        public TouchReactionKind kind;
        public string line;       // 말풍선 (없으면 null)
        public int hearts;        // 하트 이펙트 개수
        public bool counted;      // 수치 효과가 적용됐는지 (쿨다운·하루 한도 밖이면 false)
    }

    /// <summary>
    /// 친구 터치 (보완서 '터치와 관찰 상호작용'). 명령하지 않고 반응만 끌어낸다:
    /// 모든 반응은 진행 중인 행동을 끊지 않고 1~2초 안에 끝난다. 꾸미기 모드와 UI 위에서는 쉰다.
    /// </summary>
    public class CharacterTouch : MonoBehaviour
    {
        public static CharacterTouch I { get; private set; }

        public GameBalance balance;
        [Tooltip("이보다 많이 움직이면 탭·쓰다듬기가 아님 (px)")]
        public float moveTolerancePx = 24f;

        /// <summary>UI 위인지 판별 (HomeUIController가 연결).</summary>
        public Func<Vector2, bool> IsPointerOverUI;
        public static event Action<CharacterController2D, TouchReaction> Reacted;
        [Tooltip("매달린 채 이 시간(초)마다 한마디")]
        public float dangleLineSeconds = 3.5f;
        /// <summary>지금 들고 있는 친구.</summary>
        public CharacterController2D Holding => _holding;

        class Record { public float cooldownUntil; public readonly List<float> taps = new List<float>(); }
        readonly Dictionary<CharacterController2D, Record> _records = new Dictionary<CharacterController2D, Record>();

        CharacterController2D _pressed;
        Vector2 _pressScreen;
        float _pressTime;
        bool _petDone;
        bool _pressedAsleep;   // 누른 순간 자고 있었는지 (쓰다듬기 반응으로 상태가 바뀌어도 유지)
        Camera _cam;
        CharacterController2D _holding;
        Vector2 _grabOffset;
        float _nextDangle;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !balance) return;
            if ((DecorateMode.I && DecorateMode.I.Active) || PrologueController.Active) { _pressed = null; if (_holding) Drop(); return; }
            if (!_cam) _cam = Camera.main;
            Vector2 screen = pointer.position.ReadValue();

            // 들고 있는 중: 손을 따라가고, 떼면 내려놓는다
            if (_holding)
            {
                if (!_holding) { _holding = null; return; }
                _holding.HoldAt(ScreenToWorld(screen) + _grabOffset);
                if (Time.unscaledTime >= _nextDangle)
                {
                    _nextDangle = Time.unscaledTime + dangleLineSeconds;
                    var lines = _holding.config.dangleLines;
                    if (lines != null && lines.Length > 0)
                        Reacted?.Invoke(_holding, new TouchReaction { kind = TouchReactionKind.Dangle, line = Pick(lines) });
                }
                if (!pointer.press.isPressed) Drop();
                return;
            }

            if (pointer.press.wasPressedThisFrame)
            {
                _pressed = null;
                if (IsPointerOverUI != null && IsPointerOverUI(screen)) return;
                // 먼지가 먼저: 누른 곳의 먼지를 치운다
                // 먼지와 친구가 겹치면 화면에서 앞에 그려진 쪽을 누른 것으로 친다
                Vector2 world = ScreenToWorld(screen);
                var hit = HitTest(world);
                int above = hit ? hit.motion.spriteRenderer.sortingOrder : int.MinValue;
                if (DustManager.I && DustManager.I.TryTap(world, above)) return;
                _pressed = hit;
                _pressScreen = screen;
                _pressTime = Time.unscaledTime;
                _petDone = false;
                _pressedAsleep = _pressed && _pressed.IsSleeping;
            }
            if (!_pressed) return;

            bool moved = (screen - _pressScreen).magnitude > moveTolerancePx;
            if (moved)
            {
                // 꾹 누른 뒤에 끌면 들어 올린다 (바로 쓸어 넘기면 아무 일 없음). 자는 친구는 들지 않는다
                bool held = pointer.press.isPressed && Time.unscaledTime - _pressTime >= balance.longPressSeconds;
                if (held && !_pressedAsleep && !_pressed.IsSleeping) Grab(_pressed, ScreenToWorld(screen));
                _pressed = null;
                return;
            }

            if (pointer.press.isPressed && !_petDone && Time.unscaledTime - _pressTime >= balance.longPressSeconds)
            {
                _petDone = true;
                Pet(_pressed);
            }

            if (pointer.press.wasReleasedThisFrame)
            {
                if (!_petDone) Tap(_pressed);
                _pressed = null;
            }
        }

        // ---------- 반응 (테스트에서 직접 부를 수 있게 공개) ----------

        public TouchReaction Tap(CharacterController2D c)
        {
            var cfg = c.config;
            var rec = Get(c);
            float now = Time.unscaledTime;
            rec.taps.Add(now);
            rec.taps.RemoveAll(t => now - t > balance.spamWindowSeconds);

            int stage = AffectionSystem.I ? AffectionSystem.I.Stage(c) : 1;
            var sr = cfg.GetStageReaction(stage);

            TouchReaction r;
            if (c.IsSleeping)
            {
                // 깨우지 않는다: 살짝 뒤척이고 다시 잠. 아주 친해지면 잠꼬대
                c.PlayReaction(null, MotionType.None, 1.0f, squish: true);
                bool talk = cfg.sleepTalkFromStage > 0 && stage >= cfg.sleepTalkFromStage && cfg.sleepTalkLines != null && cfg.sleepTalkLines.Length > 0;
                r = new TouchReaction { kind = TouchReactionKind.Sleep, line = talk ? Pick(cfg.sleepTalkLines) : cfg.sleepLine };
            }
            else if (cfg.spamTaps > 0 && rec.taps.Count > cfg.spamTaps)
            {
                rec.taps.Clear();
                if (cfg.friendlySpamFromStage > 0 && stage >= cfg.friendlySpamFromStage)
                {
                    // 친해지면 장난으로 받아 준다
                    c.PlayReaction(cfg.friendlySpamPose, MotionType.Squash, 1.8f);
                    r = new TouchReaction { kind = TouchReactionKind.Spam, line = cfg.friendlySpamLine, hearts = 1 };
                }
                else
                {
                    c.PlayReaction(cfg.spamPose, MotionType.Shake, 1.8f);
                    if (cfg.spamEmotion != Emotion.Calm) c.SetEmotion(cfg.spamEmotion, cfg.spamEmotionMinutes);
                    r = new TouchReaction { kind = TouchReactionKind.Spam, line = cfg.spamLine };
                }
            }
            else if (now >= rec.cooldownUntil)
            {
                rec.cooldownUntil = now + balance.tapCooldownSeconds;
                c.State.AddNeed(NeedType.Social, balance.tapSocial);
                string pose = sr != null && !string.IsNullOrEmpty(sr.greetPose) ? sr.greetPose : cfg.greetPose;
                c.PlayReaction(pose, MotionType.Bounce, 1.6f);
                var lines = sr != null && sr.greetLines != null && sr.greetLines.Length > 0 ? sr.greetLines : cfg.greetings;
                r = new TouchReaction { kind = TouchReactionKind.Greet, line = Pick(lines), counted = true };
            }
            else
            {
                c.PlayReaction(null, MotionType.None, 0.45f, squish: true);
                r = new TouchReaction { kind = TouchReactionKind.Repeat };
            }
            Reacted?.Invoke(c, r);
            return r;
        }

        public TouchReaction Pet(CharacterController2D c)
        {
            Get(c).taps.Clear();   // 쓰다듬기는 연속 탭으로 세지 않는다
            bool counted = !c.IsSleeping
                && c.State.TryPet(GameNow, balance.petDailyLimit, DateTime.Now.ToString("yyyy-MM-dd"));
            int stage = AffectionSystem.I ? AffectionSystem.I.Stage(c) : 1;
            var sr = c.config.GetStageReaction(stage);
            string pose = sr != null && !string.IsNullOrEmpty(sr.petPose) ? sr.petPose : c.config.petPose;
            if (c.IsSleeping) c.PlayReaction(null, MotionType.None, 1.6f, squish: true);   // 자는 얼굴 그대로 말랑
            else c.PlayReaction(pose, MotionType.Breathe, 1.8f, squish: true);
            // 하트: 1~2단계 1개, 3단계 3개, 4단계 이상 5개. 하루 한도를 넘으면 1개
            int hearts = !counted ? 1 : stage >= 4 ? 5 : stage >= 3 ? 3 : 1;
            string line = counted && !c.IsSleeping && sr != null ? Pick(sr.petLines) : null;
            if (!counted && !c.IsSleeping) line = c.config.petLimitLine;
            var r = new TouchReaction { kind = TouchReactionKind.Pet, hearts = hearts, counted = counted, line = line };
            Reacted?.Invoke(c, r);
            return r;
        }

        /// <summary>들어 올린다 (월드 손 위치). 테스트에서 직접 부를 수 있다.</summary>
        public TouchReaction Grab(CharacterController2D c, Vector2 handWorld)
        {
            if (_holding) Drop();
            Get(c).taps.Clear();
            // 머리 위를 집은 것처럼: 손끝 조금 아래가 머리 꼭대기
            _grabOffset = new Vector2(0f, -0.15f);
            c.BeginHold(handWorld + _grabOffset);
            _holding = c;
            _nextDangle = Time.unscaledTime + dangleLineSeconds;
            var cfg = c.config;
            int stage = AffectionSystem.I ? AffectionSystem.I.Stage(c) : 1;
            bool close = cfg.grabCloseFromStage > 0 && stage >= cfg.grabCloseFromStage && cfg.grabLinesClose != null && cfg.grabLinesClose.Length > 0;
            if (!close && cfg.grabEmotion != Emotion.Calm) c.SetEmotion(cfg.grabEmotion, cfg.grabEmotionMinutes);
            var r = new TouchReaction { kind = TouchReactionKind.Grab, line = Pick(close ? cfg.grabLinesClose : cfg.grabLines) };
            Reacted?.Invoke(c, r);
            return r;
        }

        /// <summary>들고 있던 친구를 내려놓는다.</summary>
        public TouchReaction Drop()
        {
            var c = _holding;
            _holding = null;
            if (!c) return default;
            c.EndHold();
            var r = new TouchReaction { kind = TouchReactionKind.Drop, line = Pick(c.config.dropLines) };
            Reacted?.Invoke(c, r);
            return r;
        }

        // ---------- 내부 ----------

        static string Pick(string[] lines) =>
            lines != null && lines.Length > 0 ? lines[UnityEngine.Random.Range(0, lines.Length)] : null;

        Record Get(CharacterController2D c)
        {
            if (!_records.TryGetValue(c, out var r)) _records[c] = r = new Record();
            return r;
        }

        static double GameNow => GameClock.I ? GameClock.I.GameSeconds : Time.timeAsDouble;

        CharacterController2D HitTest(Vector2 world)
        {
            CharacterController2D best = null; int bestOrder = int.MinValue;
            foreach (var c in CharacterController2D.All)
            {
                var sr = c.motion ? c.motion.spriteRenderer : null;
                if (!sr) continue;
                var b = sr.bounds;
                // 그림 여백을 감안해 가로는 조금 좁게, 아래(발)는 조금 넉넉하게
                b.Expand(new Vector3(-b.size.x * 0.15f, 0.1f, 10f));
                if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) continue;
                if (sr.sortingOrder > bestOrder) { bestOrder = sr.sortingOrder; best = c; }
            }
            return best;
        }

        Vector2 ScreenToWorld(Vector2 s) => _cam.ScreenToWorldPoint(new Vector3(s.x, s.y, -_cam.transform.position.z));
    }
}
