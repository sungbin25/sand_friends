using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 게임 시간. 시각은 기기 시각과 연동하고, 테스트 모드에서는 timeScale만큼 빨리 흐른다.
    /// 욕구 감소·행동 시간·쿨다운은 게임 시간(DeltaGame)을, 걷기·모션은 실제 시간을 쓴다.
    /// </summary>
    public class GameClock : MonoBehaviour
    {
        public static GameClock I { get; private set; }

        public GameBalance balance;
        [Tooltip("시각 확인용 오프셋(시간). 디버그에서 밤 테스트 등에 사용")]
        public float hourOffset;

        public float TimeScale => balance && balance.testMode ? balance.testTimeScale : 1f;
        public float DeltaGame { get; private set; }
        /// <summary>시작 후 흐른 게임 초.</summary>
        public double GameSeconds { get; private set; }

        DateTime _startLocal;

        void Awake()
        {
            I = this;
            _startLocal = DateTime.Now;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Update()
        {
            DeltaGame = Time.deltaTime * TimeScale;
            GameSeconds += DeltaGame;
        }

        /// <summary>저장에서 불러온 게임 시계로 맞춘다. 시각(Now)은 지금 기기 시각을 그대로 따른다.</summary>
        public void Restore(double gameSeconds)
        {
            GameSeconds = Math.Max(0.0, gameSeconds);
            _startLocal = DateTime.Now.AddSeconds(-GameSeconds);
        }

        public DateTime Now => _startLocal.AddSeconds(GameSeconds).AddHours(hourOffset);

        public float Hour
        {
            get { var n = Now; return n.Hour + n.Minute / 60f; }
        }

        public TimeOfDay Period => GetPeriod(Hour);

        public static TimeOfDay GetPeriod(float hour)
        {
            if (hour >= 22f || hour < 6f) return TimeOfDay.Night;
            if (hour < 11f) return TimeOfDay.Morning;
            if (hour < 17f) return TimeOfDay.Day;
            return TimeOfDay.Evening;
        }
    }
}
