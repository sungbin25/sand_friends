namespace SandFriends
{
    public enum NeedType { Fullness = 0, Rest = 1, Play = 2, Social = 3 }

    /// <summary>행동 카테고리. 성격 가중치(보완서 '캐릭터 심화' 표)의 단위.</summary>
    public enum BehaviorCategory
    {
        Ambient,      // 대기·산책 (가중치 표 밖)
        Rest,         // 휴식 (낮잠·쿠션·명상)
        HobbyQuiet,   // 취미-조용 (독서·식물)
        HobbyActive,  // 취미-활동 (공놀이·춤)
        Music,        // 음악 (감상·노래)
        Eat,          // 식사 (간식·차)
        Clean,        // 청소·관리
        Social,       // 공동 행동
    }

    public enum Emotion { Calm, Joy, Expect, Embarrassed, Worry, Angry, Sulky, Shy, Sleepy }

    public enum HappinessBand { Gloomy, Normal, Excited }

    public enum TimeOfDay { Morning, Day, Evening, Night }

    public enum FurnitureTier { Common, Premium, Special, Theme }

    public enum MoodTag { None, Cozy, Lively, Music, Garden }

    /// <summary>절차적 모션 (기획서 09장).</summary>
    public enum MotionType
    {
        None,
        Breathe,      // 호흡: 2.5~4초 주기, Y 1~3%
        SlowBreathe,  // 매우 느린 호흡 (낮잠·명상)
        Sway,         // 흔들림: 좌우 2~5도, 1.5~3초
        Bounce,       // 바운스: 4~12px, 0.3~0.6초
        Squash,       // 점프 + Squash & Stretch
        Shake,        // 떨림: 좌우 2~4px, 0.15초 반복
        Tilt,         // 기울임 (독서·물 주기)
        Rhythm,       // 리듬 흔들림 (음악·춤)
    }
}
