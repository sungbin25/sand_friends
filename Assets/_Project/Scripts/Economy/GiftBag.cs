using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>산 선물을 담아 두는 가방. 친구에게 주면 하나씩 줄어든다.</summary>
    public class GiftBag : MonoBehaviour
    {
        public static GiftBag I { get; private set; }

        [Serializable]
        public struct Entry { public GiftData gift; public int count; }

        public List<Entry> startingItems = new List<Entry>();
        public event Action Changed;

        readonly List<Entry> _items = new List<Entry>();
        public IReadOnlyList<Entry> Items => _items;

        void Awake()
        {
            I = this;
            foreach (var e in startingItems) if (e.gift && e.count > 0) Add(e.gift, e.count, false);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        public int Count(GiftData g)
        {
            foreach (var e in _items) if (e.gift == g) return e.count;
            return 0;
        }

        public int Total
        {
            get { int n = 0; foreach (var e in _items) n += e.count; return n; }
        }

        public void Add(GiftData g, int n = 1, bool notify = true)
        {
            if (!g || n <= 0) return;
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].gift == g) { _items[i] = new Entry { gift = g, count = _items[i].count + n }; if (notify) Changed?.Invoke(); return; }
            _items.Add(new Entry { gift = g, count = n });
            if (notify) Changed?.Invoke();
        }

        /// <summary>저장 데이터 복원용: 가방을 통째로 바꾼다.</summary>
        public void Restore(List<Entry> items)
        {
            _items.Clear();
            foreach (var e in items) if (e.gift && e.count > 0) _items.Add(e);
            Changed?.Invoke();
        }

        public bool Take(GiftData g)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].gift != g) continue;
                int left = _items[i].count - 1;
                if (left > 0) _items[i] = new Entry { gift = g, count = left }; else _items.RemoveAt(i);
                Changed?.Invoke();
                return true;
            }
            return false;
        }
    }
}
