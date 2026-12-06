using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 세로형 모바일 화면 맞춤 카메라.
    /// - 방 폭(roomWidth)이 항상 다 보이도록 Ortho 크기를 정한다. 9:16보다 길쭉한 기기는 위쪽(벽)이 더 보인다
    ///   (방 그림 밖은 RoomTheme가 같은 벽지·바닥으로 채운다). roomWidth는 바닥 격자(6.5)보다 조금 넓게 잡아 길쭉한 폰에서 방이 너무 작아지지 않게.
    /// - 화면 아래가 방 바닥 끝(roomBottom)에 붙는다.
    /// - 꾸미기 중에는 하단 시트에 가리지 않도록 방 바닥 전체가 시트 위로 오게 카메라를 내린다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [Tooltip("항상 보여야 하는 방 폭 (유닛). 바닥 격자 6.5 + 여유")] public float roomWidth = 6.8f;
        [Tooltip("기본 Ortho 크기 (9:16 기준)")] public float baseOrthoSize = 6.4f;
        [Tooltip("화면 아래 가장자리의 월드 y")] public float roomBottom = -6.4f;
        [Tooltip("꾸미기 중 시트 위에 남길 바닥 아래 끝의 월드 y")] public float floorBottom = -4.5f;
        public float floorMargin = 0.25f;
        public float smoothTime = 0.25f;

        /// <summary>화면 아래에서 UI가 가리는 비율 (0..1). 꾸미기 시트 높이를 UI가 알려준다.</summary>
        public System.Func<float> bottomCover;

        Camera _cam;
        float _vel;

        void Awake() => _cam = GetComponent<Camera>();

        float Ortho() => Mathf.Max(baseOrthoSize, roomWidth * 0.5f / Mathf.Max(0.1f, _cam.aspect));

        /// <summary>부드럽게 따라가지 않고 지금 바로 맞춘다 (첫 프레임 전에 화면 끝을 알아야 할 때: 프롤로그 등장 위치).</summary>
        public void Snap()
        {
            if (!_cam) _cam = GetComponent<Camera>();
            float ortho = Ortho();
            _cam.orthographicSize = ortho;
            var p = transform.position; p.y = roomBottom + ortho; transform.position = p;
            _vel = 0f;
        }

        void LateUpdate()
        {
            float ortho = Ortho();
            _cam.orthographicSize = ortho;

            float bottom = roomBottom;
            if (DecorateMode.I && DecorateMode.I.Active && bottomCover != null)
            {
                float cover = Mathf.Clamp01(bottomCover());
                // 시트 위쪽 경계가 바닥 아래 끝보다 아래에 오도록
                bottom = Mathf.Min(roomBottom, floorBottom - floorMargin - cover * ortho * 2f);
            }
            var p = transform.position;
            float target = bottom + ortho;
            p.y = Application.isPlaying ? Mathf.SmoothDamp(p.y, target, ref _vel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime) : target;
            transform.position = p;
        }
    }
}
