using UnityEngine;
using UnityEngine.InputSystem;

namespace SandFriends.UI
{
    /// <summary>
    /// 안드로이드 뒤로가기 (Input System에서는 Esc 키로 들어온다; PC에서 Esc도 같은 동작).
    /// 위에 떠 있는 것부터 하나씩 닫고, 홈 화면에서는 끝낼지 묻는다.
    /// </summary>
    public partial class HomeUIController
    {
        /// <summary>뒤로가기로 일어난 일 (테스트·로그용).</summary>
        public string LastBackAction { get; private set; }

        bool _escWasDown;

        void UpdateBack()
        {
            var kb = Keyboard.current;
            if (kb == null) { _escWasDown = false; return; }
            // 누른 프레임을 놓쳐도(누르고 떼기가 한 프레임에 들어온 경우 포함) 한 번만 처리
            bool down = kb.escapeKey.isPressed;
            if (kb.escapeKey.wasPressedThisFrame || (down && !_escWasDown)) HandleBack();
            _escWasDown = down;
        }

        /// <summary>뒤로가기 한 번. 무엇을 했는지 돌려준다.</summary>
        public string HandleBack()
        {
            LastBackAction = DoBack();
            return LastBackAction;
        }

        string DoBack()
        {
            if (Root == null) return "none";
            if (ConfirmOpen) { CloseConfirm(); return "confirm"; }
            if (PrologueController.Active) return "prologue";   // 실수로 건너뛰지 않게 (건너뛰기 버튼은 따로 있음)
            if (_albumFlyT >= 0f) return "busy";
            if (AlbumDetailOpen) { CloseAlbumDetail(); return "album-detail"; }
            if (OfflineOpen) { ClaimOffline(); return "offline"; }   // 받기만 가능한 창: 받고 닫는다
            if (DailyOpen) { CloseDaily(); return "daily"; }
            if (GiftPickerOpen) { CloseGiftPicker(); return "gift"; }
            if (SettingsOpen) { CloseSettings(); return "settings"; }
            if (AlbumOpen) { CloseAlbum(); return "album"; }
            if (ShopOpen) { CloseShop(); return "shop"; }
            if (FriendsOpen) { CloseFriends(); return "friends"; }
            var dm = DecorateMode.I;
            if (dm && dm.Active)
            {
                if (dm.Selected && dm.Selected.Interactable) { dm.Select(null); return "deselect"; }
                ShowConfirm("꾸미기를 그만둘까요?", "이번에 바꾼 배치는 저장되지 않고 처음대로 돌아가요.", "그만두기", CancelDecorate, "계속 꾸미기");
                return "decorate-ask";
            }
            ShowConfirm("게임을 끝낼까요?", "친구들은 기다리는 동안에도 모래알을 모아 둘게요.", "끝내기", QuitGame, "더 놀기");
            return "quit-ask";
        }

        /// <summary>저장하고 앱을 끝낸다.</summary>
        public void QuitGame()
        {
            GameSettings.Flush();
            if (SaveSystem.I) { SaveSystem.I.MarkDirty(); SaveSystem.I.Save(); }
#if UNITY_EDITOR
            Debug.Log("[Home] 끝내기 (에디터에서는 앱을 닫지 않음)");
#else
            Application.Quit();
#endif
        }
    }
}
