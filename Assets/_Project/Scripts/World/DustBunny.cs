using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 굴러다니는 먼지 한 뭉치. 바닥 위를 천천히 데굴데굴 굴러다니다 가끔 멈추고 방향을 바꾼다.
    /// 가구 칸과 방 가장자리에 닿으면 튕겨 나온다. 누르면 퐁 하고 흩어진다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class DustBunny : MonoBehaviour
    {
        public float speed = 0.22f;
        [Tooltip("탭 판정 반지름 (월드)")]
        public float radius = 0.34f;

        public bool Clearing { get; private set; }

        SpriteRenderer _sr;
        public int SortingOrder => _sr ? _sr.sortingOrder : 0;
        Vector2 _dir;
        float _pauseLeft, _runLeft, _phase, _clearT, _baseScale = 1f;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _phase = Random.value * 10f;
            _dir = Random.insideUnitCircle.normalized;
            _runLeft = Random.Range(2f, 6f);
            transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        public void SetScale(float s)
        {
            _baseScale = s;
            transform.localScale = new Vector3(s, s, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Clearing) { UpdateClear(dt); return; }

            _phase += dt;
            // 굴러가기 ↔ 잠깐 쉬기 (바람에 밀리는 느낌)
            if (_pauseLeft > 0f)
            {
                _pauseLeft -= dt;
                if (_pauseLeft <= 0f) { _dir = Rotate(_dir, Random.Range(-100f, 100f)); _runLeft = Random.Range(2.5f, 7f); }
            }
            else
            {
                _runLeft -= dt;
                if (_runLeft <= 0f) _pauseLeft = Random.Range(0.8f, 3f);
                // 출발·정지가 부드럽게
                float ease = Mathf.Clamp01(_runLeft);   // 멈추기 전 1초 동안 느려진다
                _dir = Rotate(_dir, Mathf.Sin(_phase * 0.7f) * 25f * dt);
                Step(_dir * speed * ease * dt);
            }

            // 숨 쉬듯 살짝 부풀었다 줄었다
            float b = 1f + Mathf.Sin(_phase * 2.3f) * 0.03f;
            transform.localScale = new Vector3(_baseScale * b, _baseScale / b, 1f);
            _sr.sortingOrder = SortOrder.FromY(transform.position.y - radius);
        }

        void Step(Vector2 delta)
        {
            Vector2 p = transform.position;
            Vector2 next = p + delta;
            if (Blocked(new Vector2(next.x, p.y))) { _dir.x = -_dir.x; delta.x = -delta.x; }
            if (Blocked(new Vector2(p.x, next.y))) { _dir.y = -_dir.y; delta.y = -delta.y; }
            next = p + delta;
            if (Blocked(next)) return;
            transform.position = next;
            // 굴러간 거리만큼 돈다 (오른쪽으로 가면 시계 방향)
            transform.Rotate(0f, 0f, -delta.x / radius * Mathf.Rad2Deg * 0.8f);
        }

        bool Blocked(Vector2 p)
        {
            var g = RoomGrid.I;
            if (!g) return false;
            var r = g.WorldRect;
            float m = radius * 0.7f;
            if (p.x < r.xMin + m || p.x > r.xMax - m || p.y < r.yMin + m * 0.5f || p.y > r.yMax - m * 0.3f) return true;
            var f = g.OccupantAt(g.WorldToCell(p));
            return f && !f.data.flatOnFloor;   // 러그·쿠션 위는 굴러다녀도 된다
        }

        static Vector2 Rotate(Vector2 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public bool Contains(Vector2 world) => !Clearing && ((Vector2)transform.position - world).sqrMagnitude <= radius * radius * _baseScale * _baseScale * 1.3f;

        /// <summary>퐁: 부풀며 빙글 돌고 흐려진 뒤 사라진다.</summary>
        public void Clear()
        {
            if (Clearing) return;
            Clearing = true;
            _clearT = 0f;
        }

        void UpdateClear(float dt)
        {
            _clearT += dt;
            float k = Mathf.Clamp01(_clearT / 0.35f);
            float s = _baseScale * (1f + 0.6f * (1f - (1f - k) * (1f - k)));
            transform.localScale = new Vector3(s, s, 1f);
            transform.Rotate(0f, 0f, 720f * dt);
            var c = _sr.color; c.a = 1f - k; _sr.color = c;
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
