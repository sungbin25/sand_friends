using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 지갑: 모래알(기본 재화)과 별(출석·오늘의 부탁으로 받는 고급 가구용 재화). 하트는 성장 표시용이라 여기 두지 않는다.
    /// 잃는 일이 없는 방치 원칙: 접속하지 않아도 줄지 않는다. 저장은 저장 시스템이 생기면 연결한다.
    /// </summary>
    public class Wallet : MonoBehaviour
    {
        public static Wallet I { get; private set; }

        public GameBalance balance;

        public int Sand { get; private set; }
        public int Stars { get; private set; }

        /// <summary>별이 바뀜 (바뀐 양, 이유: "daily", "shop:&lt;id&gt;" …).</summary>
        public event Action<int, string> StarsChanged;

        /// <summary>(바뀐 양, 이유: "produce", "discover", "spend" …).</summary>
        public event Action<int, string> Changed;

        void Awake()
        {
            I = this;
            Sand = balance ? balance.startingSand : 0;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        public void Add(int amount, string reason)
        {
            if (amount <= 0) return;
            Sand += amount;
            Changed?.Invoke(amount, reason);
        }

        public bool CanAfford(int amount) => Sand >= amount;

        public bool TrySpend(int amount, string reason = "spend")
        {
            if (amount < 0 || Sand < amount) return false;
            Sand -= amount;
            Changed?.Invoke(-amount, reason);
            return true;
        }

        public void AddStars(int amount, string reason)
        {
            if (amount <= 0) return;
            Stars += amount;
            StarsChanged?.Invoke(amount, reason);
        }

        public bool CanAffordStars(int amount) => Stars >= amount;

        public bool TrySpendStars(int amount, string reason = "spend")
        {
            if (amount < 0 || Stars < amount) return false;
            Stars -= amount;
            StarsChanged?.Invoke(-amount, reason);
            return true;
        }

        /// <summary>저장 데이터 복원용.</summary>
        public void SetStars(int value)
        {
            int delta = value - Stars;
            Stars = Mathf.Max(0, value);
            StarsChanged?.Invoke(delta, "load");
        }

        /// <summary>가구 값 치르기: 별 가격이 있으면 별로, 아니면 모래알로.</summary>
        public bool CanAfford(FurnitureData d) => d && (d.starPrice > 0 ? Stars >= d.starPrice : Sand >= d.price);

        public bool TryBuy(FurnitureData d)
        {
            if (!d) return false;
            return d.starPrice > 0 ? TrySpendStars(d.starPrice, "shop:" + d.id) : TrySpend(d.price, "shop:" + d.id);
        }

        /// <summary>저장 데이터 복원용.</summary>
        public void SetSand(int value)
        {
            int delta = value - Sand;
            Sand = Mathf.Max(0, value);
            Changed?.Invoke(delta, "load");
        }
    }
}
