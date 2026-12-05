using UnityEngine;

namespace SandFriends.DebugTools
{
    /// <summary>
    /// 개발용 오버레이: 친구별 욕구·행복도·감정·현재 행동과 직전 행동 선택 점수.
    /// 테스트 모드(10배속)와 시각 오프셋을 여기서 바꾼다. 출시 빌드에서는 enabled를 끈다.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        public bool visible = false;
        GUIStyle _box, _label;

        // 출시 빌드(개발 빌드가 아님)에서는 감춘다. 에디터·개발 빌드에서는 그대로
        void Awake()
        {
            if (!Debug.isDebugBuild) enabled = false;
        }

        void OnGUI()
        {
            float scale = Screen.height / 1920f * 2.2f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;

            if (GUI.Button(new Rect(w - 74, 4, 70, 22), visible ? "디버그 ▲" : "디버그 ▼")) visible = !visible;
            if (!visible) return;

            _label ??= new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = false, richText = true };
            _box ??= new GUIStyle(GUI.skin.box);

            var clock = GameClock.I;
            var sched = BehaviorScheduler.I;
            float y = 30;
            GUI.Box(new Rect(4, y, w - 8, 44), GUIContent.none, _box);
            if (clock)
            {
                GUI.Label(new Rect(10, y + 2, 260, 18),
                    $"{clock.Now:HH:mm} ({clock.Period})  ×{clock.TimeScale:0}", _label);
                if (clock.balance && GUI.Button(new Rect(10, y + 20, 90, 20), clock.balance.testMode ? "테스트 모드 ON" : "테스트 모드 OFF"))
                    clock.balance.testMode = !clock.balance.testMode;
                if (GUI.Button(new Rect(104, y + 20, 60, 20), "+3시간")) clock.hourOffset += 3f;
                if (GUI.Button(new Rect(168, y + 20, 60, 20), "시각 초기화")) clock.hourOffset = 0f;
                if (DustManager.I)
                {
                    if (GUI.Button(new Rect(232, y + 20, 70, 20), "8시간 비움")) DustManager.I.SimulateAway(8f);
                    if (GUI.Button(new Rect(306, y + 20, 70, 20), $"먼지 치움({DustManager.I.Count})")) DustManager.I.ClearAll();
                }
            }
            y += 48;
            if (SaveSystem.I)
            {
                var sv = SaveSystem.I;
                GUI.Box(new Rect(4, y, w - 8, 24), GUIContent.none, _box);
                string when = sv.LastSaveUtc == default ? "없음" : sv.LastSaveUtc.ToLocalTime().ToString("HH:mm:ss");
                GUI.Label(new Rect(10, y + 3, 200, 18), SaveSystem.Disabled ? "저장 꺼짐 (테스트)" : $"마지막 저장 {when}", _label);
                if (GUI.Button(new Rect(w - 160, y + 2, 70, 20), "지금 저장")) sv.Save();
                if (PrologueController.I && GUI.Button(new Rect(w - 234, y + 2, 70, 20), "프롤로그")) PrologueController.I.Play();
                if (GUI.Button(new Rect(w - 86, y + 2, 78, 20), "저장 초기화")) sv.DeleteAndRestart();
                y += 28;
            }

            foreach (var c in CharacterController2D.All)
            {
                var s = c.State;
                string hex = ColorUtility.ToHtmlStringRGB(c.config.themeColor);
                string text =
                    $"<b><color=#{hex}>{c.config.displayName}</color></b>  행복 {c.Happiness:0}  감정 {s.emotion}  <b>{c.CurrentPlan.Label}</b> ({c.CurrentPhase})\n" +
                    $"배부름 {s.needs[0]:0}  휴식 {s.needs[1]:0}  놀이 {s.needs[2]:0}  사교 {s.needs[3]:0}  발견 {s.discovered.Count}\n" +
                    (sched ? sched.GetLastDecision(c) : "");
                float h = _label.CalcHeight(new GUIContent(text), w - 20) + 6;
                GUI.Box(new Rect(4, y, w - 8, h), GUIContent.none, _box);
                GUI.Label(new Rect(10, y + 2, w - 20, h), text, _label);
                y += h + 4;
            }
        }
    }
}
