using System;
using UnityEngine;

namespace SandFriends
{
    public enum AlbumChapter { Umong, Mongzi, Dam, Together, Room }

    public enum AlbumGrade { Daily, Special, Precious }

    public enum AlbumCondition
    {
        FirstRun,            // 처음 들어왔을 때
        BehaviorDiscovered,  // characterId의 행동 param을 처음 함
        AffectionStage,      // characterId의 호감도가 value단계 이상
        SpamReaction,        // characterId를 연속으로 눌러 삐침·숨기 반응이 처음 나옴
        SharedFurniture,     // 가구 param의 자리 value개를 친구들이 동시에 사용
        BoughtAndPlaced,     // 상점에서 산 가구를 방에 놓음
        NightBehavior,       // characterId가 행동 param을 저녁·밤에 하는 중 (value 1이면 스탠드 불빛도 켜져 있어야)
        BehaviorCount,       // characterId가 행동 param을 value번 마침
        TogetherBehaviors,   // param의 행동들(쉼표로 구분)을 친구들이 동시에 하는 중
        FullRoom,            // 가구 value개 이상 놓인 방에서 친구 모두가 무언가를 하는 중
    }

    [Serializable]
    public class AlbumEntry
    {
        [Tooltip("U1, M2, T1 …")]
        public string id;
        public AlbumChapter chapter;
        public string title;
        public Sprite image;
        [TextArea] public string scene;
        [Tooltip("메모 카드: 그 친구 말투로 쓴 한 줄")]
        public string note;
        [Tooltip("잠겨 있을 때 보이는 힌트")]
        public string hint;
        public AlbumGrade grade;

        [Header("해금 조건")]
        public AlbumCondition condition;
        public string characterId;
        public string param;
        public int value;

        [Tooltip("숨은 모래알 위치 (그림 왼쪽 위가 0,0 · 오른쪽 아래가 1,1)")]
        public Vector2 grain;
    }

    /// <summary>앨범 일러스트 목록과 보상.</summary>
    [CreateAssetMenu(menuName = "Sand Friends/Album", fileName = "Album")]
    public class AlbumData : ScriptableObject
    {
        public AlbumEntry[] entries = Array.Empty<AlbumEntry>();

        [Header("보상 (모래알)")]
        public int rewardDaily = 30;
        public int rewardSpecial = 80;
        public int rewardPrecious = 150;
        public int grainReward = 10;
        [Tooltip("숨은 모래알을 누른 것으로 치는 반지름 (그림 한 변 대비)")]
        public float grainHitRadius = 0.075f;

        [Tooltip("처음부터 가진 가구 (산 가구 판정에서 뺀다)")]
        public string[] starterFurniture = Array.Empty<string>();

        public int Reward(AlbumGrade g) => g switch
        {
            AlbumGrade.Special => rewardSpecial,
            AlbumGrade.Precious => rewardPrecious,
            _ => rewardDaily,
        };

        public static string GradeName(AlbumGrade g) => g switch
        {
            AlbumGrade.Special => "특별",
            AlbumGrade.Precious => "소중한",
            _ => "일상",
        };

        public static string ChapterName(AlbumChapter c) => c switch
        {
            AlbumChapter.Umong => "우몽",
            AlbumChapter.Mongzi => "몽지",
            AlbumChapter.Dam => "담",
            AlbumChapter.Together => "함께",
            _ => "방과 시간",
        };

        public AlbumEntry Find(string id)
        {
            foreach (var e in entries) if (e != null && e.id == id) return e;
            return null;
        }
    }
}
