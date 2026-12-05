using System;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 모래알 지갑 (유일한 소비 재화). 하트·별은 성장 표시용이라 여기 두지 않는다.
    /// 잃는 일이 없는 방치 원칙: 접속하지 않아도 줄지 않는다. 저장은 저장 시스템이 생기면 연결한다.
    /// </summary>
    public class Wallet : MonoBehaviour
    {
        public static Wallet I { get; private set; }

        public GameBalance balance;

        public int Sand { get; private set; }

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

        /// <summary>저장 데이터 복원용.</summary>
        public void SetSand(int value)
        {
            int delta = value - Sand;
            Sand = Mathf.Max(0, value);
            Changed?.Invoke(delta, "load");
        }
    }
}
