using System;
using System.Collections.Generic;

namespace SandFriends
{
    /// <summary>
    /// 저장 파일 한 개에 담기는 내용 (JSON). 에셋은 id로만 가리킨다.
    /// 시각 값(감정 끝, 쿨다운, 쓰다듬기 기록 등)은 게임 초 기준이라 gameSeconds를 같이 남긴다.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;   // 2: 프롤로그 기록 (1이면 프롤로그 이전 저장 → 이미 본 것으로 친다)

        public int version = CurrentVersion;
        public long savedUtcTicks;      // 마지막 저장 시각 (UTC) → 비운 시간 계산
        public double gameSeconds;      // 그때의 게임 시계

        public int sand;
        public int stars;
        public List<IdCount> inventory = new List<IdCount>();
        public List<IdCount> gifts = new List<IdCount>();

        public List<PlacedFurniture> furniture = new List<PlacedFurniture>();
        public string wall;
        public string floor;
        public string window;

        public int dust;
        public double sparkleUntil;     // 반짝반짝 버프 끝 (게임 초)
        public int pendingOffline;      // 받지 않고 꺼 버린 오프라인 보상
        public List<CharacterSave> characters = new List<CharacterSave>();
        public AlbumSave album = new AlbumSave();
        public bool prologueDone;       // 첫날 프롤로그를 끝까지 보거나 건너뜀
        public DailySave daily = new DailySave();
        public List<BondSave> bonds = new List<BondSave>();   // 친구 사이 친밀도
    }

    [Serializable]
    public class BondSave
    {
        public string pair;             // FriendBonds.Key ("Dam|Mongzi")
        public int value;
        public string day;              // 하루 상한을 센 날짜
        public int today;
    }

    [Serializable]
    public class DailySave
    {
        public int stampCount;          // 지금 도장판에 찍은 수 (0..7)
        public int lastStampDay = -1;   // 마지막으로 도장을 찍은 날 (DailySystem.DayNumber)
        public int cards;               // 다 채운 도장판 수
        public int requestDay = -1;     // 아래 부탁이 만들어진 날
        public List<DailyRequestSave> requests = new List<DailyRequestSave>();
        public bool bonusClaimed;       // 세 부탁을 다 들어준 보너스를 받음
        public int autoOpenDay = -1;    // 오늘 화면을 저절로 띄운 날
    }

    [Serializable]
    public class DailyRequestSave
    {
        public int kind;                // DailySystem.Kind
        public string characterId;
        public string param;            // 행동 id 등
        public int need;
        public int progress;
        public bool claimed;
    }

    [Serializable]
    public class AlbumSave
    {
        public List<AlbumRecordSave> unlocked = new List<AlbumRecordSave>();
        public List<string> bought = new List<string>();   // 상점에서 산 적 있는 가구 id
        public List<AlbumCountSave> counts = new List<AlbumCountSave>();   // 횟수 조건: "친구:행동" → 마친 횟수
    }

    [Serializable]
    public class AlbumCountSave
    {
        public string key;
        public int n;
    }

    [Serializable]
    public class AlbumRecordSave
    {
        public string id;
        public long utcTicks;   // 찍힌 시각 (UTC)
        public bool seen;       // 앨범에서 확인함 (NEW 표시)
        public bool grain;      // 숨은 모래알을 찾음
    }

    [Serializable]
    public class IdCount
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class PlacedFurniture
    {
        public string id;
        public string instanceId;
        public float x, y;
        public bool flipped;
    }

    [Serializable]
    public class CharacterSave
    {
        public string id;
        public bool hasPosition;
        public float x, y;
        public CharacterState state;
        // CharacterState의 사전·집합은 JsonUtility가 못 다루어 목록으로 풀어 둔다
        public List<string> discovered = new List<string>();
        public List<string> cooldownIds = new List<string>();
        public List<double> cooldownUntil = new List<double>();
        public List<string> furnitureUseIds = new List<string>();
        public List<int> furnitureUseCounts = new List<int>();
    }
}
