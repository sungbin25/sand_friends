using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 기기별 환경 설정 (PlayerPrefs): 배경음·효과음 크기와 끄기, 진동, 절전 모드.
    /// 게임 저장과 따로 두어 '데이터 초기화'를 해도 남는다.
    /// 소리를 내는 쪽은 BgmVolume / SfxVolume을 곱해 쓰고, Changed가 오면 다시 읽는다.
    /// </summary>
    public static class GameSettings
    {
        const string KBgm = "set.bgm", KSfx = "set.sfx", KBgmMute = "set.bgmMute", KSfxMute = "set.sfxMute",
                     KVibrate = "set.vibrate", KPowerSave = "set.powerSave";

        public const float DefaultVolume = 0.8f;
        public const int NormalFps = 60, PowerSaveFps = 30;

        /// <summary>값이 바뀜 (소리·화면이 다시 적용할 때).</summary>
        public static event Action Changed;

        public static float Bgm
        {
            get => PlayerPrefs.GetFloat(KBgm, DefaultVolume);
            set => SetFloat(KBgm, Mathf.Clamp01(value));
        }

        public static float Sfx
        {
            get => PlayerPrefs.GetFloat(KSfx, DefaultVolume);
            set => SetFloat(KSfx, Mathf.Clamp01(value));
        }

        public static bool BgmMuted
        {
            get => PlayerPrefs.GetInt(KBgmMute, 0) == 1;
            set => SetBool(KBgmMute, value);
        }

        public static bool SfxMuted
        {
            get => PlayerPrefs.GetInt(KSfxMute, 0) == 1;
            set => SetBool(KSfxMute, value);
        }

        public static bool Vibration
        {
            get => PlayerPrefs.GetInt(KVibrate, 1) == 1;
            set => SetBool(KVibrate, value);
        }

        /// <summary>절전 모드: 30프레임으로 그려 배터리를 아낀다.</summary>
        public static bool PowerSave
        {
            get => PlayerPrefs.GetInt(KPowerSave, 0) == 1;
            set { SetBool(KPowerSave, value); ApplyFrameRate(); }
        }

        /// <summary>실제로 쓸 배경음 크기 (끄면 0).</summary>
        public static float BgmVolume => BgmMuted ? 0f : Bgm;
        /// <summary>실제로 쓸 효과음 크기 (끄면 0).</summary>
        public static float SfxVolume => SfxMuted ? 0f : Sfx;

        /// <summary>진동을 켠 경우에만 짧게 진동 (휴대폰에서만).</summary>
        public static void Vibrate()
        {
            if (!Vibration) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

        /// <summary>바뀐 값을 디스크에 쓴다 (설정 화면을 닫을 때).</summary>
        public static void Flush() => PlayerPrefs.Save();

        /// <summary>환경 설정만 처음 값으로 (테스트).</summary>
        public static void ResetToDefaults()
        {
            foreach (var k in new[] { KBgm, KSfx, KBgmMute, KSfxMute, KVibrate, KPowerSave }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            ApplyFrameRate();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnStart() => ApplyFrameRate();

        static void ApplyFrameRate() => Application.targetFrameRate = PowerSave ? PowerSaveFps : NormalFps;

        static void SetFloat(string key, float v)
        {
            if (Mathf.Approximately(PlayerPrefs.GetFloat(key, float.NaN), v)) return;
            PlayerPrefs.SetFloat(key, v);   // 슬라이더를 움직이는 동안 자주 바뀌므로 디스크에는 Flush에서 쓴다
            Changed?.Invoke();
        }

        static void SetBool(string key, bool v)
        {
            int i = v ? 1 : 0;
            if (PlayerPrefs.HasKey(key) && PlayerPrefs.GetInt(key) == i) return;
            PlayerPrefs.SetInt(key, i);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
