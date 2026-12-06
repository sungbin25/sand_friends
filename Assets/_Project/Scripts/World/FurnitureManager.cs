using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>방에 놓인 가구 목록과 배치 이벤트.</summary>
    public class FurnitureManager : MonoBehaviour
    {
        public static FurnitureManager I { get; private set; }

        [Tooltip("방에 놓을 수 있는 가구 수 (기본 방 배치 칸 8)")]
        public int maxPlaced = 8;
        [Tooltip("벽에 걸 수 있는 장식 수 (바닥 가구 수와 따로 센다)")]
        public int maxWall = 6;

        readonly List<Furniture> _placed = new List<Furniture>();
        public IReadOnlyList<Furniture> Placed => _placed;

        /// <summary>새로 배치가 확정된 가구 (구매 직후 보장 규칙에 사용).</summary>
        public event Action<Furniture> FurniturePlaced;

        // 씬에 미리 놓인 가구는 Furniture.OnEnable/Start에서 스스로 등록한다.
        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }

        public void Register(Furniture f)
        {
            if (!f || _placed.Contains(f)) return;
            _placed.Add(f);
        }

        public void Unregister(Furniture f) => _placed.Remove(f);

        /// <summary>가구 오브젝트를 만든다. 배치 확정 알림은 NotifyPlaced로 따로 보낸다.</summary>
        public Furniture Spawn(FurnitureData data, Vector2 position, Transform parent = null)
        {
            var go = new GameObject(data.displayName);
            if (parent) go.transform.SetParent(parent);
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = data.sprite;
            go.SetActive(false);
            var f = go.AddComponent<Furniture>();
            f.data = data;
            go.SetActive(true);
            Register(f);
            return f;
        }

        public void NotifyPlaced(Furniture f) => FurniturePlaced?.Invoke(f);

        /// <summary>코드에서 바로 배치 (꾸미기 모드 밖). 배치 직후 보장 규칙이 적용된다.</summary>
        public Furniture Place(FurnitureData data, Vector2 position)
        {
            var f = Spawn(data, position);
            NotifyPlaced(f);
            return f;
        }

        public void Remove(Furniture f)
        {
            if (!f) return;
            Unregister(f);
            Destroy(f.gameObject);
        }
    }
}
