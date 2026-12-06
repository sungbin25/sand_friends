using UnityEngine;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>왼쪽 위 시간 표시: 지금 시간대의 바깥 풍경(동그라미)과 "아침 9:12".</summary>
    public partial class HomeUIController
    {
        VisualElement _hudTime, _hudTimeIcon;
        Label _hudTimeValue;
        Sprite _hudTimeSprite;
        float _nextTimeUpdate;

        void BindTime(VisualElement root)
        {
            _hudTime = root.Q("hud-time");
            _hudTimeIcon = root.Q("hud-time-icon");
            _hudTimeValue = root.Q<Label>("hud-time-value");
            _nextTimeUpdate = 0f;
        }

        void UpdateTime()
        {
            if (_hudTime == null || Time.unscaledTime < _nextTimeUpdate) return;
            _nextTimeUpdate = Time.unscaledTime + 0.5f;
            var day = DayCycle.I;
            _hudTime.EnableInClassList("hidden", !day || !GameClock.I);
            if (!day || !GameClock.I) return;
            _hudTimeValue.text = TimeText();
            var v = day.PhaseView;
            if (v != _hudTimeSprite)
            {
                _hudTimeSprite = v;
                _hudTimeIcon.style.backgroundImage = v ? new StyleBackground(v) : new StyleBackground();
            }
        }

        /// <summary>"아침 9:12" (시간 표시 · 테스트용).</summary>
        public static string TimeText()
        {
            if (!DayCycle.I || !GameClock.I) return "";
            var n = GameClock.I.Now;
            return $"{DayCycle.I.PhaseName} {n.Hour}:{n.Minute:00}";
        }
    }
}
