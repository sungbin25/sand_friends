using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 정적 스프라이트에 절차적 모션을 입힌다 (기획서 09장).
    /// Root는 이동·정렬만, Visual 자식에만 회전·스케일·오프셋을 적용하고 기본 Transform을 복원한다.
    /// </summary>
    public class SpriteMotionController : MonoBehaviour
    {
        public Transform visual;
        public SpriteRenderer spriteRenderer;
        [Tooltip("캐릭터 기본 크기")]
        public float baseScale = 0.8f;
        public float tempo = 1f;
        [Tooltip("잡혀서 흔들리는 각도 (도, 화면 기준). 피벗(머리 위)을 축으로 돈다")]
        public float swing;

        public MotionType Motion { get; private set; } = MotionType.Breathe;
        public Sprite CurrentPose => spriteRenderer ? spriteRenderer.sprite : null;

        float _t;
        float _popTimer;
        float _squishTimer, _squishDuration;
        int _facing = 1;
        float _phase;

        const float PopDuration = 0.18f;

        void Awake()
        {
            _phase = Random.value * 10f; // 셋이 같은 박자로 숨쉬지 않게
        }

        public void SetPose(Sprite pose, bool pop = true)
        {
            if (!pose || spriteRenderer.sprite == pose) return;
            spriteRenderer.sprite = pose;
            if (pop) _popTimer = PopDuration; // 포즈 교체 시 말랑 효과로 튐을 가린다
        }

        public void SetMotion(MotionType m)
        {
            if (Motion == m) return;
            Motion = m;
            _t = 0f;
        }

        /// <summary>-1 왼쪽, 1 오른쪽. 원본 스프라이트는 정면이라 좌우 반전만 한다.</summary>
        public int Facing => _facing;

        public void SetFacing(int dir)
        {
            if (dir != 0) _facing = dir > 0 ? 1 : -1;
        }

        public void Pop() => _popTimer = PopDuration;

        /// <summary>말랑거림: 가로세로가 번갈아 늘었다 줄며 잦아든다 (쓰다듬기).</summary>
        public void Squish(float seconds)
        {
            _squishDuration = Mathf.Max(0.1f, seconds);
            _squishTimer = _squishDuration;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _t += dt * tempo;
            float t = _t + _phase;

            Vector3 pos = Vector3.zero;
            float rot = 0f;
            float sx = 1f, sy = 1f;
            const float px = 1f / 200f; // 원본 1px (PPU 200)

            switch (Motion)
            {
                case MotionType.Breathe:
                {
                    float s = Mathf.Sin(t * Mathf.PI * 2f / 3.2f);
                    sy += 0.02f * s; sx -= 0.008f * s;
                    break;
                }
                case MotionType.SlowBreathe:
                {
                    float s = Mathf.Sin(t * Mathf.PI * 2f / 5f);
                    sy += 0.03f * s; sx -= 0.012f * s;
                    break;
                }
                case MotionType.Sway:
                    rot = 3.5f * Mathf.Sin(t * Mathf.PI * 2f / 2.2f);
                    sy += 0.01f * Mathf.Sin(t * Mathf.PI * 2f / 3.2f);
                    break;
                case MotionType.Bounce:
                    pos.y = Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.45f)) * 10f * px;
                    break;
                case MotionType.Squash:
                {
                    // 0.9초마다 점프, 착지 순간 납작
                    float cycle = Mathf.Repeat(t, 0.9f) / 0.9f;
                    if (cycle < 0.55f)
                    {
                        float k = cycle / 0.55f;
                        pos.y = Mathf.Sin(k * Mathf.PI) * 40f * px;
                        sy += 0.06f * Mathf.Sin(k * Mathf.PI); sx -= 0.04f * Mathf.Sin(k * Mathf.PI);
                    }
                    else
                    {
                        float k = (cycle - 0.55f) / 0.45f;
                        float squash = Mathf.Sin(k * Mathf.PI) * (1f - k);
                        sx += 0.08f * squash; sy -= 0.08f * squash;
                    }
                    break;
                }
                case MotionType.Shake:
                    pos.x = (Mathf.Sin(t * Mathf.PI * 2f / 0.15f) > 0 ? 1f : -1f) * 3f * px;
                    break;
                case MotionType.Tilt:
                    rot = -6f + 2f * Mathf.Sin(t * Mathf.PI * 2f / 2.5f);
                    sy += 0.01f * Mathf.Sin(t * Mathf.PI * 2f / 3.2f);
                    break;
                case MotionType.Rhythm:
                {
                    float beat = t * Mathf.PI * 2f / 1.0f;
                    rot = 5f * Mathf.Sin(beat);
                    pos.y = Mathf.Abs(Mathf.Sin(beat)) * 6f * px;
                    break;
                }
            }

            if (_popTimer > 0f)
            {
                _popTimer -= dt;
                float k = Mathf.Clamp01(_popTimer / PopDuration);
                // Squash & Stretch: X 1.08, Y 0.92 후 복원
                sx += 0.08f * k; sy -= 0.08f * k;
            }

            if (_squishTimer > 0f)
            {
                _squishTimer -= dt;
                float k = Mathf.Clamp01(_squishTimer / _squishDuration);
                float w = Mathf.Sin((1f - k) * Mathf.PI * 6f) * 0.09f * k;
                sx += w; sy -= w;
            }

            visual.localPosition = pos;
            visual.localRotation = Quaternion.Euler(0f, 0f, rot * _facing + swing);
            visual.localScale = new Vector3(baseScale * sx * _facing, baseScale * sy, 1f);
        }

        void OnDisable()
        {
            if (!visual) return;
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(baseScale, baseScale, 1f);
        }
    }
}
