using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>방에 놓인 가구 목록과 배치 이벤트.</summary>
    public class FurnitureManager : MonoBehaviour
    {
        public static FurnitureManager I { get; private set; }

        readonly List<Furniture> _placed = new List<Furniture>();
        public IReadOnlyList<Furniture> Placed => _placed;

        /// <summary>새로 배치된 가구 (구매 직후 보장 규칙에 사용).</summary>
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

        /// <summary>가구를 새로 배치한다. 배치 직후 가장 좋아하는 친구가 30초 안에 사용한다.</summary>
        public Furniture Place(FurnitureData data, Vector2 position)
        {
            var go = new GameObject(data.displayName);
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = data.sprite;
            go.SetActive(false);
            var f = go.AddComponent<Furniture>();
            f.data = data;
            go.SetActive(true);
            Register(f);
            FurniturePlaced?.Invoke(f);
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
