using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandFriends
{
    /// <summary>
    /// 모래알 생산 (보완서 '생산 공식'): 분당 생산 = Σ 친구별 4 × 행복도 배율.
    /// 생산량은 친구마다 쌓아 두었다가, 행동을 마칠 때 '톡' 튀어나오게 해서 생산이 눈에 보이게 한다.
    /// 오래 행동을 마치지 않으면 일정 시간마다 튀어나온다. 지갑에는 튀어나오는 순간 바로 들어간다.
    /// </summary>
    public class SandProducer : MonoBehaviour
    {
        public static SandProducer I { get; private set; }

        public GameBalance balance;

        /// <summary>(누가, 얼마나, 발견 보상인지). 연출이 구독한다.</summary>
        public static event Action<CharacterController2D, int, bool> Popped;

        class Pending { public float amount; public float sincePop; }
        readonly Dictionary<CharacterController2D, Pending> _pending = new Dictionary<CharacterController2D, Pending>();

        void Awake() => I = this;

        void OnEnable()
        {
            CharacterController2D.BehaviorCompleted += OnCompleted;
            CharacterController2D.BehaviorDiscovered += OnDiscovered;
        }

        void OnDisable()
        {
            CharacterController2D.BehaviorCompleted -= OnCompleted;
            CharacterController2D.BehaviorDiscovered -= OnDiscovered;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>지금 분당 생산량 (친구 화면·디버그 표시용).</summary>
        public float PerMinute
        {
            get
            {
                if (!balance) return 0f;
                float sum = 0f;
                foreach (var c in CharacterController2D.All) sum += Rate(c);
                return sum;
            }
        }

        /// <summary>친구 1명의 분당 생산 = 기본 × 행복도 배율 × 방 등급 배율 × (1 + 반짝반짝 버프).</summary>
        public float Rate(CharacterController2D c) =>
            balance.sandPerCharacterPerMinute * balance.ProductionMultiplier(CharacterState.Band(c.Happiness, balance)) * RoomFactor;

        public static float RoomFactor =>
            (RoomScore.I ? RoomScore.I.ProductionMultiplier : 1f) * (1f + DustManager.SparkleProductionBonus);

        /// <summary>아직 튀어나오지 않은 양 (테스트용).</summary>
        public float PendingFor(CharacterController2D c) => _pending.TryGetValue(c, out var p) ? p.amount : 0f;

        void Update()
        {
            if (!balance || PrologueController.Active) return;   // 첫날 프롤로그 동안은 쉰다
            float dt = Time.deltaTime;
            foreach (var c in CharacterController2D.All)
            {
                var p = Get(c);
                p.amount += Rate(c) * dt / 60f;
                p.sincePop += dt;
                // 행동 중이 아니면 가끔 튀어나오게 (산책·대기만 하는 친구도 생산이 보이게)
                if (p.sincePop >= balance.idlePopSeconds && c.CurrentPhase != CharacterController2D.Phase.Interacting)
                    Pop(c, p);
            }
        }

        Pending Get(CharacterController2D c)
        {
            if (!_pending.TryGetValue(c, out var p)) _pending[c] = p = new Pending();
            return p;
        }

        void OnCompleted(CharacterController2D c, BehaviorData b) => Pop(c, Get(c));

        void Pop(CharacterController2D c, Pending p)
        {
            int whole = Mathf.FloorToInt(p.amount);
            if (whole < 1) return;
            p.amount -= whole;
            p.sincePop = 0f;
            if (Wallet.I) Wallet.I.Add(whole, "produce");
            Popped?.Invoke(c, whole, false);
        }

        void OnDiscovered(CharacterController2D c, BehaviorData b)
        {
            if (!balance || balance.discoveryReward <= 0) return;
            if (Wallet.I) Wallet.I.Add(balance.discoveryReward, "discover");
            Popped?.Invoke(c, balance.discoveryReward, true);
        }
    }
}
