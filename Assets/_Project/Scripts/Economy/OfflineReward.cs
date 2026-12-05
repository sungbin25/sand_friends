using System;
using System.Collections;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 꺼져 있던 동안의 모래알 생산. 오래 비울수록 효율이 떨어지고(시간 구간표, 24시간 상한),
    /// 그사이 쌓인 먼지로 방 등급이 내려간 만큼 줄어든다 (1시간 단위로 그때의 먼지 수를 반영).
    /// 들어오면 받기 화면을 띄우고, 받지 않고 꺼도 다음에 이어서 받을 수 있게 저장한다.
    /// </summary>
    public class OfflineReward : MonoBehaviour
    {
        public static OfflineReward I { get; private set; }

        public GameBalance balance;

        public struct Result
        {
            public float awayHours;     // 실제로 비운 시간
            public float countedHours;  // 계산에 넣은 시간 (상한까지)
            public int baseAmount;      // 효율·먼지 감소 전 (상한 시간까지)
            public int timeLoss;        // 오래 비워서 줄어든 양
            public int dustLoss;        // 먼지 때문에 줄어든 양
            public int total;           // 이번에 모은 양
            public int carried;         // 지난번에 받지 않은 양
            public int Claimable => total + carried;
        }

        public Result Last { get; private set; }
        /// <summary>아직 받지 않은 모래알.</summary>
        public int PendingAmount { get; private set; }

        /// <summary>받을 것이 있음 → 받기 화면을 띄운다.</summary>
        public static event Action<Result> Ready;
        /// <summary>받음 (받은 양).</summary>
        public static event Action<int> Claimed;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>저장 시스템이 불러온 뒤 부른다.</summary>
        public void Begin(bool loaded, float awayHours, int savedDust, int carried)
        {
            PendingAmount = Mathf.Max(0, carried);
            var r = new Result { carried = PendingAmount, awayHours = awayHours };
            if (loaded && balance && awayHours * 60f >= balance.offlineMinMinutes)
            {
                r = Calculate(awayHours, savedDust);
                r.carried = PendingAmount;
                PendingAmount += r.total;
            }
            Last = r;
            if (PendingAmount > 0) StartCoroutine(Announce());
        }

        IEnumerator Announce()
        {
            yield return new WaitForSecondsRealtime(1.0f);   // 화면이 밝아진 뒤 (먼지 알림보다 먼저)
            if (PendingAmount > 0) Ready?.Invoke(Last);
        }

        /// <summary>친구들이 '보통' 기분일 때의 시간당 기본 생산 (방 등급·효율 전).</summary>
        public float BasePerHour()
        {
            if (!balance) return 0f;
            int n = CharacterController2D.All.Count;
            return n * balance.sandPerCharacterPerMinute * balance.ProductionMultiplier(HappinessBand.Normal) * 60f * balance.offlineBaseFactor;
        }

        /// <summary>비운 시간과 그때 남아 있던 먼지로 오프라인 보상을 계산한다 (지금 방 배치 기준).</summary>
        public Result Calculate(float awayHours, int savedDust)
        {
            var r = new Result { awayHours = awayHours };
            if (!balance) return r;
            float perHour = BasePerHour();
            float hours = Mathf.Min(Mathf.Max(0f, awayHours), balance.OfflineCapHours);
            r.countedHours = hours;
            var room = RoomScore.I;
            float startMul = room ? room.Compute(savedDust).multiplier : 1f;
            double full = 0, withTime = 0, final = 0;
            for (float t = 0f; t < hours - 1e-4f; t += 1f)
            {
                float dt = Mathf.Min(1f, hours - t);
                float eff = balance.OfflineEfficiency(t);
                int dust = Mathf.Min(balance.dustMax, savedDust + balance.OfflineDustFor(t + dt));   // 이 시간이 끝날 때까지 쌓인 먼지
                float mul = room ? room.Compute(dust).multiplier : 1f;
                full += perHour * startMul * dt;
                withTime += perHour * startMul * eff * dt;
                final += perHour * mul * eff * dt;
            }
            r.baseAmount = Mathf.RoundToInt((float)full);
            int afterTime = Mathf.RoundToInt((float)withTime);
            r.total = Mathf.RoundToInt((float)final);
            r.timeLoss = r.baseAmount - afterTime;
            r.dustLoss = afterTime - r.total;
            return r;
        }

        /// <summary>받기. 받은 양을 돌려준다.</summary>
        public int Claim()
        {
            int amount = PendingAmount;
            if (amount <= 0) return 0;
            PendingAmount = 0;
            if (Wallet.I) Wallet.I.Add(amount, "offline");
            Claimed?.Invoke(amount);
            if (SaveSystem.I) SaveSystem.I.MarkDirty();
            return amount;
        }
    }
}
