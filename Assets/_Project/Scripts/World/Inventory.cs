using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>보관 중인(방에 놓지 않은) 가구. Phase 3에서 상점 구매가 여기로 들어온다.</summary>
    public class Inventory : MonoBehaviour
    {
        public static Inventory I { get; private set; }

        [Serializable]
        public struct Entry
        {
            public FurnitureData data;
            public int count;
        }

        [Tooltip("시작 시 보관함 (프로토타입 테스트용)")]
        public List<Entry> startingItems = new List<Entry>();

        readonly List<Entry> _items = new List<Entry>();
        public IReadOnlyList<Entry> Items => _items;

        public event Action Changed;

        void Awake()
        {
            I = this;
            foreach (var e in startingItems) Add(e.data, e.count, false);
        }

        void OnDestroy() { if (I == this) I = null; }

        public int Count(FurnitureData d)
        {
            foreach (var e in _items) if (e.data == d) return e.count;
            return 0;
        }

        public void Add(FurnitureData d, int n = 1, bool notify = true)
        {
            if (!d || n <= 0) return;
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].data == d)
                {
                    var e = _items[i]; e.count += n; _items[i] = e;
                    if (notify) Changed?.Invoke();
                    return;
                }
            _items.Add(new Entry { data = d, count = n });
            if (notify) Changed?.Invoke();
        }

        public bool Take(FurnitureData d)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].data == d)
                {
                    var e = _items[i]; e.count--;
                    if (e.count <= 0) _items.RemoveAt(i); else _items[i] = e;
                    Changed?.Invoke();
                    return true;
                }
            return false;
        }

        /// <summary>꾸미기 취소용 스냅샷.</summary>
        public List<Entry> Snapshot() => new List<Entry>(_items);

        public void Restore(List<Entry> snapshot)
        {
            _items.Clear();
            _items.AddRange(snapshot);
            Changed?.Invoke();
        }
    }
}
