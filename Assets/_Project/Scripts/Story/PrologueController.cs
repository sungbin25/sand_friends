using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SandFriends.UI;

namespace SandFriends
{
    /// <summary>
    /// 첫 실행 프롤로그 「우리 방 첫날」 (약 12초).
    /// 세 친구가 빈방에 하나씩 들어와 처음으로 "우리 집"이라고 부르고, 나란히 선 순간이 앨범 R1로 찍힌다.
    /// 타이틀에서 시작했고 프롤로그 기록이 없는 저장(새 게임)에서만 재생한다.
    /// 끝까지 보거나 건너뛰면 완료와 R1 해금을 함께 저장하고, 도중에 끄면 아무것도 남지 않아 다음에 처음부터 재생한다.
    /// </summary>
    public class PrologueController : MonoBehaviour
    {
        public static PrologueController I { get; private set; }
        /// <summary>재생 중 (친구 터치·생산·저장·앨범 판정이 쉰다).</summary>
        public static bool Active { get; private set; }
        /// <summary>타이틀의 '시작하기'로 들어왔음 (Home에서 한 번 읽고 지운다).</summary>
        public static bool FromTitle;

        public HomeFxController fx;
        public HomeUIController ui;
        [Tooltip("찍히는 앨범 일러스트")]
        public string albumId = "R1";
        [Tooltip("세 친구가 마지막에 서는 줄의 높이 (월드 y)")]
        public float lineY = -2.3f;
        [Tooltip("친구 사이 간격 (월드)")]
        public float spacing = 1.45f;

        /// <summary>연출 시점 (초): 시작부터 경과.</summary>
        public float Elapsed { get; private set; }
        public bool Skipped { get; private set; }

        /// <summary>효과음 연결 지점: "door", "step", "hop", "land", "shutter", "paper".</summary>
        public static event Action<string> Sound;
        public static event Action Started;
        /// <summary>끝남 (건너뛰었으면 true).</summary>
        public static event Action<bool> Finished;

        public const string GreetHint = "친구를 톡 눌러 인사해 보세요";

        CharacterController2D _umong, _mongzi, _dam;
        readonly List<SpriteRenderer> _hidden = new List<SpriteRenderer>();
        Coroutine _run;
        float _offscreenX, _doorX;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) { I = null; Active = false; }
        }

        void Start()
        {
            bool fromTitle = FromTitle;
            FromTitle = false;
            var save = SaveSystem.I;
            if (fromTitle && save && !save.PrologueDone)
            {
                ClearRoomForNewGame();   // 첫 시작(프롤로그 전): 가구·벽 장식·먼지 없는 빈방에서
                Play();
            }
        }

        /// <summary>새 게임: 가구를 하나도 갖지 않은 채 빈방에서 시작한다 (방·보관함 모두 비움, 먼지도 없음). 가구는 상점에서 산다.</summary>
        public static void ClearRoomForNewGame()
        {
            foreach (var f in FindObjectsByType<Furniture>(FindObjectsInactive.Include))
            {
                if (!f) continue;
                f.gameObject.SetActive(false);
                Destroy(f.gameObject);
            }
            if (Inventory.I) Inventory.I.Restore(new List<Inventory.Entry>());
            if (DustManager.I) DustManager.I.ClearAll();
        }

        // ---------- 공개 ----------

        /// <summary>처음부터 재생 (타이틀 진입·디버그·테스트).</summary>
        public void Play()
        {
            if (Active) return;
            _umong = Find("Umong"); _mongzi = Find("Mongzi"); _dam = Find("Dam");
            if (!_umong || !_mongzi || !_dam) return;
            Active = true;
            Skipped = false;
            Elapsed = 0f;
            // 친구끼리 장면이 진행 중이면 먼저 멈춘다 (그 장면이 끝나며 친구들을 풀어 주면 등장 연출이 깨진다)
            if (FriendInteractions.I) FriendInteractions.I.Cancel();
            var cam = Camera.main;
            // 카메라는 LateUpdate에서 화면비에 맞춰지므로, 첫 프레임 전이면 지금 바로 맞춰 실제 왼쪽 끝을 구한다
            var rig = cam ? cam.GetComponent<CameraRig>() : null;
            if (rig) rig.Snap();
            float left = cam ? cam.ViewportToWorldPoint(new Vector3(0f, 0.5f, 0f)).x : -3.6f;
            float half = 1.2f;
            foreach (var c in new[] { _umong, _mongzi, _dam })
            {
                c.BeginScripted();
                Pose(c, "walk", MotionType.Breathe);   // 가장 넓은 걷기 포즈 폭으로
                half = Mathf.Max(half, c.motion.spriteRenderer.bounds.extents.x);
            }
            _offscreenX = left - half - 0.3f;   // 귀 끝까지 화면 밖
            _doorX = left + 0.6f;               // 우몽이 잠깐 멈추는 문가
            foreach (var c in new[] { _umong, _mongzi, _dam })
            {
                c.transform.position = new Vector3(_offscreenX, lineY - 0.4f, c.transform.position.z);
                Pose(c, "stand", MotionType.Breathe);
                c.motion.SetFacing(1);
            }
            HideRoom();
            if (ui) ui.SetPrologueMode(true);
            Started?.Invoke();
            _run = StartCoroutine(Run());
        }

        /// <summary>건너뛰기: 마지막 장면으로 바로 가서 완료·R1 해금을 저장한다.</summary>
        public void Skip()
        {
            if (!Active) return;
            if (_run != null) StopCoroutine(_run);
            _run = null;
            Skipped = true;
            Place(_umong, FinalPos(-1)); Place(_mongzi, FinalPos(0)); Place(_dam, FinalPos(1));
            foreach (var c in new[] { _umong, _mongzi, _dam }) { c.motion.SetFacing(1); Pose(c, "stand", MotionType.Breathe); }
            ShowRoom(0f);
            if (AlbumSystem.I) AlbumSystem.I.Unlock(albumId, false);   // NEW 표시만, 찰칵 연출 없이
            Finish(true);
        }

        // ---------- 타임라인 ----------

        IEnumerator Run()
        {
            // 0–2초: 빈방, 화면 밖 왼쪽에서 문소리와 발소리
            yield return Until(0.6f); Sound?.Invoke("door");
            yield return Until(1.3f); Sound?.Invoke("step");
            yield return Until(1.7f); Sound?.Invoke("step");

            // 2–5초: 몽지가 통통 뛰어 들어와 가운데 착지, 고개를 문 쪽으로
            yield return Until(2.0f);
            yield return Move(_mongzi, new Vector2(-1.3f, lineY - 0.1f), 0.75f, "walk", MotionType.Bounce, ease: false);
            Sound?.Invoke("hop");
            yield return Move(_mongzi, FinalPos(0), 0.5f, "jump", MotionType.None, hop: 0.9f, ease: false);
            Sound?.Invoke("land");
            Pose(_mongzi, "excited", MotionType.None);
            _mongzi.motion.Squish(0.45f);
            yield return Until(3.4f);
            _mongzi.motion.SetFacing(-1);   // 문 쪽을 돌아본다
            Pose(_mongzi, "excited", MotionType.Bounce);
            Say(_mongzi, "나 먼저 들어왔다!", 2.2f);

            // 5–8초: 우몽이 문가에서 잠깐 멈췄다가 들어와 방을 올려다본다
            yield return Until(5.0f);
            yield return Move(_umong, new Vector2(_doorX, lineY - 0.3f), 0.8f, "walk", MotionType.Bounce);
            Pose(_umong, "nervous", MotionType.Breathe);
            yield return Until(6.3f);
            yield return Move(_umong, FinalPos(-1), 0.9f, "walk", MotionType.Bounce);
            Pose(_umong, "worry", MotionType.Sway);   // 올려다볼 때 귀가 한 박자 늦게 흔들린다
            _umong.motion.Pop();
            Say(_umong, "여기가… 우리 방이야?", 2.2f);

            // 8–10초: 담이 마지막으로 들어와 옆에 서고, 대답하면 몽지가 잦아든다
            yield return Until(8.0f);
            yield return Move(_dam, FinalPos(1) + new Vector2(0f, -0.35f), 1.15f, "walk", MotionType.Breathe, ease: false);
            yield return Move(_dam, FinalPos(1), 0.25f, "walk", MotionType.Breathe);
            _dam.motion.SetFacing(-1);   // 둘 쪽을 보며
            Pose(_dam, "greet", MotionType.Breathe);
            Say(_dam, "응. 이제 우리 집이야.", 2.2f);
            yield return Until(9.9f);
            Pose(_mongzi, "happy", MotionType.Breathe);
            _mongzi.motion.SetFacing(1);

            // 10–12초: 나란히 멈춘 순간 찰칵 → R1이 앨범 버튼으로
            yield return Until(10.3f);
            Pose(_umong, "shy", MotionType.None);
            Pose(_mongzi, "happy", MotionType.None);
            Pose(_dam, "greet", MotionType.None);
            _dam.motion.SetFacing(1);
            if (ui) ui.SetPrologueMode(false);   // 앨범 버튼이 보여야 사진이 날아갈 곳이 있다
            yield return Until(10.8f);
            Sound?.Invoke("shutter");
            if (AlbumSystem.I) AlbumSystem.I.CaptureNow(albumId);
            yield return Until(12.4f);
            Sound?.Invoke("paper");   // 사진이 앨범에 닿을 때
            ShowRoom(0.6f);
            Finish(false);
        }

        void Finish(bool skipped)
        {
            if (ui) ui.SetPrologueMode(false);
            float[] waits = { 1.5f, 2.5f, 3.5f };
            int i = 0;
            foreach (var c in new[] { _umong, _mongzi, _dam }) if (c) c.EndScripted(waits[i++]);
            Active = false;
            var save = SaveSystem.I;
            if (save) { save.PrologueDone = true; save.Save(); }
            Finished?.Invoke(skipped);
            StartCoroutine(GreetHintLater(skipped ? 0.6f : 1.2f));
        }

        IEnumerator GreetHintLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ui) ui.ShowToast(GreetHint, 3.5f);
        }

        IEnumerator Until(float t)
        {
            while (Elapsed < t) yield return null;
        }

        void Update()
        {
            if (Active) Elapsed += Time.deltaTime;
        }

        // ---------- 도우미 ----------

        Vector2 FinalPos(int slot) => new Vector2(slot * spacing, lineY + (slot == 0 ? -0.05f : 0f));

        static CharacterController2D Find(string id)
        {
            foreach (var c in CharacterController2D.All) if (c && c.config && c.config.id == id) return c;
            return null;
        }

        static void Pose(CharacterController2D c, string key, MotionType m)
        {
            var cfg = c.config;
            var pose = cfg.HasPose(key) ? cfg.GetPose(key) : cfg.GetPose("stand");
            if (pose) c.motion.SetPose(pose, false);
            c.motion.SetMotion(m);
        }

        static void Place(CharacterController2D c, Vector2 p) => c.transform.position = new Vector3(p.x, p.y, c.transform.position.z);

        void Say(CharacterController2D c, string line, float seconds)
        {
            if (fx) fx.ShowBubble(c, line, seconds);
        }

        /// <summary>걸어서(또는 한 번 뛰어서) 옮긴다. 방향에 맞춰 돌아본다.</summary>
        IEnumerator Move(CharacterController2D c, Vector2 to, float seconds, string pose, MotionType m, float hop = 0f, bool ease = true)
        {
            Vector2 from = c.transform.position;
            c.motion.SetFacing(to.x >= from.x ? 1 : -1);
            Pose(c, pose, m);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / seconds);
                float u = ease ? Mathf.SmoothStep(0f, 1f, k) : k;
                Vector2 p = Vector2.Lerp(from, to, u);
                if (hop > 0f) p.y += Mathf.Sin(k * Mathf.PI) * hop;
                Place(c, p);
                if (pose == "walk" && Mathf.Repeat(t, 0.32f) < Time.deltaTime) Sound?.Invoke("step");
                yield return null;
            }
            Place(c, to);
        }

        // 빈방: 가구를 잠시 감췄다가 끝날 때 서서히 보인다 (배치·저장 기록은 그대로)
        void HideRoom()
        {
            _hidden.Clear();
            var fm = FurnitureManager.I;
            if (!fm) return;
            foreach (var f in fm.Placed)
            {
                if (!f) continue;
                foreach (var r in f.GetComponentsInChildren<SpriteRenderer>())
                    if (r.enabled) { r.enabled = false; _hidden.Add(r); }
            }
        }

        void ShowRoom(float fade)
        {
            foreach (var r in _hidden) if (r) r.enabled = true;
            if (fade > 0f) StartCoroutine(FadeIn(new List<SpriteRenderer>(_hidden), fade));
            _hidden.Clear();
        }

        static IEnumerator FadeIn(List<SpriteRenderer> list, float seconds)
        {
            var baseA = new List<float>();
            foreach (var r in list) baseA.Add(r ? r.color.a : 1f);
            for (float t = 0f; t <= seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                for (int i = 0; i < list.Count; i++)
                    if (list[i]) { var c = list[i].color; c.a = baseA[i] * k; list[i].color = c; }
                yield return null;
            }
            for (int i = 0; i < list.Count; i++)
                if (list[i]) { var c = list[i].color; c.a = baseA[i]; list[i].color = c; }
        }
    }
}
