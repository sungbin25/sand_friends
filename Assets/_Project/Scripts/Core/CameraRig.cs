using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 세로형 모바일 화면 맞춤 카메라.
    /// - 방 폭(roomWidth)이 항상 다 보이도록 Ortho 크기를 정한다. 9:16보다 길쭉한 기기는 위쪽(벽)이 더 보인다.
    /// - 화면 아래가 방 바닥 끝(roomBottom)에 붙는다.
    /// - 꾸미기 중에는 하단 시트에 가리지 않도록 방 바닥 전체가 시트 위로 오게 카메라를 내린다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [Tooltip("항상 보여야 하는 방 폭 (유닛)")] public float roomWidth = 7.2f;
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

        void LateUpdate()
        {
            float aspect = Mathf.Max(0.1f, _cam.aspect);
            float ortho = Mathf.Max(baseOrthoSize, roomWidth * 0.5f / aspect);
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
