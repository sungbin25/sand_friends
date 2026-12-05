using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SandFriends.UI
{
    /// <summary>설정 화면: 소리 크기·끄기, 진동, 절전 모드, 첫날 다시 보기, 타이틀로, 데이터 초기화(확인 창).</summary>
    public partial class HomeUIController
    {
        [Header("설정")]
        [Tooltip("'타이틀로'에서 불러올 장면")]
        public string titleScene = "Title";

        public bool SettingsOpen { get; private set; }
        public bool ConfirmOpen { get; private set; }

        VisualElement _settings, _settingsSheet, _confirm, _confirmCard, _hudSettings;
        Slider _setBgm, _setSfx;
        Button _setVibration, _setPowerSave;
        Label _confirmTitle, _confirmBody, _confirmYesLabel;
        Action _confirmYes;

        void BindSettings(VisualElement root)
        {
            _settings = root.Q("settings");
            _settingsSheet = root.Q("settings-sheet");
            _confirm = root.Q("confirm");
            _confirmCard = root.Q("confirm-card");
            _hudSettings = root.Q("hud-settings");
            _setBgm = root.Q<Slider>("set-bgm");
            _setSfx = root.Q<Slider>("set-sfx");
            _setVibration = root.Q<Button>("set-vibration");
            _setPowerSave = root.Q<Button>("set-powersave");
            _confirmTitle = root.Q<Label>("confirm-title");
            _confirmBody = root.Q<Label>("confirm-body");
            _confirmYesLabel = root.Q<Label>("confirm-yes-label");

            root.Q<Button>("hud-settings").clicked += OpenSettings;
            root.Q<Button>("settings-close").clicked += CloseSettings;
            _settings.RegisterCallback<PointerDownEvent>(e => { if (e.target == _settings) CloseSettings(); });

            _setBgm.RegisterValueChangedCallback(e => SetBgmVolume(e.newValue / 100f));
            _setSfx.RegisterValueChangedCallback(e => SetSfxVolume(e.newValue / 100f));
            root.Q<Button>("set-bgm-mute").clicked += ToggleBgmMute;
            root.Q<Button>("set-sfx-mute").clicked += ToggleSfxMute;
            _setVibration.clicked += () => SetVibration(!GameSettings.Vibration);
            _setPowerSave.clicked += () => SetPowerSave(!GameSettings.PowerSave);
            root.Q<Button>("set-replay").clicked += ReplayPrologue;
            root.Q<Button>("set-title").clicked += GoToTitle;
            root.Q<Button>("set-reset").clicked += AskResetData;

            root.Q<Button>("confirm-no").clicked += CloseConfirm;
            root.Q<Button>("confirm-yes").clicked += AcceptConfirm;
            _confirm.RegisterCallback<PointerDownEvent>(e => { if (e.target == _confirm) CloseConfirm(); });

            var ver = root.Q<Label>("set-version");
            if (ver != null) ver.text = $"모래알 친구들 · 버전 {Application.version}";
            RefreshSettings();
        }

        // ---------- 열고 닫기 ----------

        public void OpenSettings()
        {
            if (_settings == null || PrologueMode) return;
            CloseDaily(); CloseAlbum(); CloseFriends(); CloseShop(); CloseGiftPicker();
            SettingsOpen = true;
            RefreshSettings();
            UISound?.Invoke("open");
            _settings.RemoveFromClassList("hidden");
            _settingsSheet.schedule.Execute(() => _settingsSheet.RemoveFromClassList("sheet--closed")).StartingIn(16);
        }

        public void CloseSettings()
        {
            if (!SettingsOpen) return;
            SettingsOpen = false;
            CloseConfirm();
            GameSettings.Flush();
            UISound?.Invoke("close");
            _settingsSheet.AddToClassList("sheet--closed");
            _settings.schedule.Execute(() => { if (!SettingsOpen) _settings.AddToClassList("hidden"); }).StartingIn(220);
        }

        /// <summary>현재 환경 설정 값을 화면에 반영한다.</summary>
        public void RefreshSettings()
        {
            if (_setBgm == null) return;
            _setBgm.SetValueWithoutNotify(Mathf.Round(GameSettings.Bgm * 100f));
            _setSfx.SetValueWithoutNotify(Mathf.Round(GameSettings.Sfx * 100f));
            Root.Q<Label>("set-bgm-value").text = GameSettings.BgmMuted ? "끔" : Mathf.RoundToInt(GameSettings.Bgm * 100f).ToString();
            Root.Q<Label>("set-sfx-value").text = GameSettings.SfxMuted ? "끔" : Mathf.RoundToInt(GameSettings.Sfx * 100f).ToString();
            Root.Q("set-bgm-icon").EnableInClassList("set-sound-icon--off", GameSettings.BgmMuted);
            Root.Q("set-sfx-icon").EnableInClassList("set-sound-icon--off", GameSettings.SfxMuted);
            _setBgm.EnableInClassList("set-slider--muted", GameSettings.BgmMuted);
            _setSfx.EnableInClassList("set-slider--muted", GameSettings.SfxMuted);
            _setVibration.EnableInClassList("set-toggle--off", !GameSettings.Vibration);
            _setPowerSave.EnableInClassList("set-toggle--off", !GameSettings.PowerSave);
            Root.Q<Button>("set-replay").SetEnabled(PrologueController.I != null);
        }

        // ---------- 값 바꾸기 ----------

        public void SetBgmVolume(float v)
        {
            GameSettings.Bgm = v;
            if (v > 0f) GameSettings.BgmMuted = false;   // 막대를 움직이면 다시 켠다
            RefreshSettings();
        }

        public void SetSfxVolume(float v)
        {
            GameSettings.Sfx = v;
            if (v > 0f) GameSettings.SfxMuted = false;
            RefreshSettings();
        }

        public void ToggleBgmMute()
        {
            GameSettings.BgmMuted = !GameSettings.BgmMuted;
            UISound?.Invoke("click");
            RefreshSettings();
        }

        public void ToggleSfxMute()
        {
            GameSettings.SfxMuted = !GameSettings.SfxMuted;
            UISound?.Invoke("click");
            RefreshSettings();
        }

        public void SetVibration(bool on)
        {
            GameSettings.Vibration = on;
            UISound?.Invoke("click");
            if (on) GameSettings.Vibrate();   // 켰을 때 한 번 울려 알려 준다
            RefreshSettings();
        }

        public void SetPowerSave(bool on)
        {
            GameSettings.PowerSave = on;
            UISound?.Invoke("click");
            RefreshSettings();
        }

        // ---------- 게임 ----------

        /// <summary>첫날 프롤로그를 다시 본다 (기록은 그대로).</summary>
        public void ReplayPrologue()
        {
            if (!PrologueController.I || PrologueController.Active) return;
            CloseSettings();
            if (DecorateMode.I && DecorateMode.I.Active) DecorateMode.I.Cancel();
            PrologueController.I.Play();
        }

        /// <summary>저장하고 타이틀 화면으로.</summary>
        public void GoToTitle()
        {
            UISound?.Invoke("click");
            GameSettings.Flush();
            if (SaveSystem.I) { SaveSystem.I.MarkDirty(); SaveSystem.I.Save(); }
            SceneManager.LoadScene(titleScene);
        }

        public void AskResetData()
        {
            ShowConfirm("처음부터 다시 할까요?",
                "모래알·가구·선물·앨범과 친구들과의 추억이 모두 지워져요.\n지운 기록은 되돌릴 수 없어요.",
                "모두 지우기", ResetData);
        }

        void ResetData()
        {
            CloseSettings();
            if (SaveSystem.I) SaveSystem.I.DeleteAndRestart();
        }

        // ---------- 확인 창 ----------

        public void ShowConfirm(string title, string body, string yes, Action onYes, string no = "그만두기")
        {
            if (_confirm == null) return;
            Root.Q<Label>("confirm-no-label").text = no;
            _confirmTitle.text = title;
            _confirmBody.text = body;
            _confirmYesLabel.text = yes;
            _confirmYes = onYes;
            ConfirmOpen = true;
            UISound?.Invoke("open");
            _confirm.RemoveFromClassList("hidden");
            _confirmCard.schedule.Execute(() => _confirmCard.AddToClassList("offline-card--on")).StartingIn(16);
        }

        public void CloseConfirm()
        {
            if (!ConfirmOpen) return;
            ConfirmOpen = false;
            _confirmYes = null;
            _confirmCard.RemoveFromClassList("offline-card--on");
            _confirm.AddToClassList("hidden");
        }

        public void AcceptConfirm()
        {
            var act = _confirmYes;
            UISound?.Invoke("click");
            CloseConfirm();
            act?.Invoke();
        }
    }
}
