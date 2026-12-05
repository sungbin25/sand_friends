using System;
using System.Collections;
using UnityEngine;

namespace SandFriends
{
    public struct GiftResult
    {
        public bool ok;
        public string reason;     // 못 줬을 때 안내
        public GiftLevel level;
        public bool counted;      // 오늘 몫 안이라 호감도가 올랐는지
        public int affection;     // 실제로 오른 호감도
        public int hearts;
        public string line;
        public bool firstReveal;  // 이 친구의 이 선물 취향을 처음 알게 됨
    }

    /// <summary>
    /// 선물 주기. 가방에서 하나를 꺼내 친구에게 건네면, 상자가 날아가 닿은 뒤
    /// 친구가 상자를 받아 들고(받는 포즈) 마음에 따라 이어서 반응한다 (포즈·모션·대사·하트).
    /// 하루 첫 선물만 호감도가 오르고, 그 뒤로는 고마워만 한다. 자는 친구에게는 주지 않는다.
    /// </summary>
    public class GiftSystem : MonoBehaviour
    {
        public static GiftSystem I { get; private set; }

        public GameBalance balance;
        [Tooltip("상자가 날아가는 시간 (초). 닿은 뒤 반응이 시작된다")]
        public float travelSeconds = 0.6f;
        public float receiveSeconds = 1.1f;
        public float reactSeconds = 1.8f;

        /// <summary>상자를 건넨 순간 (날아가는 연출).</summary>
        public static event Action<CharacterController2D, GiftData> Sent;
        /// <summary>상자가 닿아 친구가 받은 순간 (말풍선·하트).</summary>
        public static event Action<CharacterController2D, GiftData, GiftResult> Received;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>줄 수 있는지 (못 주면 이유).</summary>
        public string CannotGive(CharacterController2D c, GiftData g)
        {
            if (!c || !g) return "선물을 골라 주세요";
            if (!GiftBag.I || GiftBag.I.Count(g) <= 0) return "가방에 그 선물이 없어요";
            if (c.IsSleeping) return $"{c.config.displayName}{(HasBatchim(c.config.displayName) ? "이" : "가")} 자고 있어요. 깨면 줘요";
            return null;
        }

        /// <summary>선물을 준다. 결과(마음·호감도·대사)는 바로 정해지고, 반응은 상자가 닿은 뒤 나온다.</summary>
        public GiftResult Give(CharacterController2D c, GiftData g)
        {
            string why = CannotGive(c, g);
            if (why != null) return new GiftResult { ok = false, reason = why };

            GiftBag.I.Take(g);
            var cfg = c.config;
            var s = c.State;
            var level = cfg.GetGiftLevel(g);
            int li = (int)level;

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (s.giftDay != today) { s.giftDay = today; s.giftsToday = 0; }
            bool counted = s.giftsToday < (balance ? balance.giftsPerDay : 1);
            s.giftsToday++;

            int aff = 0;
            if (counted && balance)
            {
                c.State.AddNeed(NeedType.Social, At(balance.giftSocial, li));
                if (AffectionSystem.I) aff = AffectionSystem.I.Add(c, At(balance.giftAffection, li), "gift");
            }
            bool reveal = level != GiftLevel.Normal && !s.knownGiftTastes.Contains(g.id);
            if (level != GiftLevel.Normal && reveal) s.knownGiftTastes.Add(g.id);

            var react = cfg.GetGiftReaction(level);
            string line = counted ? Pick(react?.lines) : cfg.giftLimitLine;
            var r = new GiftResult
            {
                ok = true, level = level, counted = counted, affection = aff, firstReveal = reveal,
                hearts = counted && balance ? At(balance.giftHearts, li) : 1,
                line = line,
            };

            Sent?.Invoke(c, g);
            StartCoroutine(Deliver(c, g, r, react));
            return r;
        }

        IEnumerator Deliver(CharacterController2D c, GiftData g, GiftResult r, GiftReaction react)
        {
            yield return new WaitForSecondsRealtime(travelSeconds);
            if (!c) yield break;
            // 1) 상자를 받아 든다
            c.PlayReaction(c.config.giftReceivePose, MotionType.Bounce, receiveSeconds, squish: true);
            Received?.Invoke(c, g, r);
            yield return new WaitForSecondsRealtime(receiveSeconds * 0.9f);
            if (!c) yield break;
            // 2) 마음에 따라 반응한다 (오늘 몫을 넘었으면 차분하게)
            if (r.counted && react != null)
            {
                c.PlayReaction(react.pose, react.motion, reactSeconds, squish: r.level == GiftLevel.Loved);
                if (r.level != GiftLevel.Normal && balance) c.SetEmotion(Emotion.Joy, balance.giftJoyMinutes);
            }
            else c.PlayReaction(null, MotionType.Breathe, 1.0f);
        }

        static int At(int[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : 0;
        static float At(float[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : 0f;

        static string Pick(string[] lines) =>
            lines != null && lines.Length > 0 ? lines[UnityEngine.Random.Range(0, lines.Length)] : null;

        public static bool HasBatchim(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char last = word[word.Length - 1];
            return last >= 0xAC00 && last <= 0xD7A3 && (last - 0xAC00) % 28 != 0;
        }
    }
}
