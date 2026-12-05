// Prototype builder: data assets (GameBalance, 3 characters, 25 behaviors, 24 furniture) and the Home scene.
// Furniture/room/UI art comes from AgentScripts/SliceAtlases.cs (run it first). Safe to re-run: it updates assets in place.
// Run: unity command script run --file AgentScripts/BuildPrototype.cs --entry BuildPrototype.All
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SandFriends;
using SandFriends.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

public static class BuildPrototype
{
    const string Root = "Assets/_Project";
    const string ArtChars = Root + "/Art/Characters";
    const string ArtFurn = Root + "/Art/Furniture";
    const string ArtEnv = Root + "/Art/Environment";
    const string Icons = Root + "/UI/Icons";
    const string DataDir = Root + "/Data";
    const string ScenePath = Root + "/Scenes/Home.unity";

    public static string All()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty) return "ABORT: the open scene has unsaved changes: " + active.path;

        foreach (var d in new[] { DataDir + "/Characters", DataDir + "/Behaviors", DataDir + "/Furniture", Root + "/Scenes" })
            Directory.CreateDirectory(d);

        var balance = LoadOrCreate<GameBalance>($"{DataDir}/GameBalance.asset");
        balance.dustMax = 10;   // 방 점수 개편: 최대 10개 (에셋에 저장된 예전 값 8을 덮어쓴다)
        // 가구 세트 추가 뒤 방 점수 균형 (에셋에 저장된 예전 값을 덮어쓴다. 근거는 GameBalance 주석)
        balance.roomGradeThresholds = new[] { 40, 100, 170, 260 };
        balance.themeFurnitureScoreMultiplier = 1f;
        balance.furnitureSetCounts = new[] { 3, 5 };
        balance.furnitureSetBonus = new[] { 20, 50 };
        balance.furnitureSetMatchBonus = 15;
        EditorUtility.SetDirty(balance);

        // ---- behaviors ----
        var B = new Dictionary<string, BehaviorData>();
        void Beh(string id, string name, string chr, BehaviorCategory cat, NeedType need, float restore,
                 float dMin, float dMax, string pose, MotionType motion, Emotion emo = Emotion.Calm, float emoChance = 0f)
        {
            var b = LoadOrCreate<BehaviorData>($"{DataDir}/Behaviors/{id}_{chr}.asset");
            b.id = id; b.displayName = name; b.characterId = chr; b.category = cat; b.need = need; b.needRestore = restore;
            b.durationRange = new Vector2(dMin, dMax); b.cooldownSeconds = 180f; b.poseKey = pose; b.motion = motion;
            b.completeEmotion = emo; b.completeEmotionChance = emoChance;
            EditorUtility.SetDirty(b);
            B[id] = b;
        }
        // 우몽
        Beh("U003", "독서",      "Umong",  BehaviorCategory.HobbyQuiet,  NeedType.Play,     25, 15, 25, "read",     MotionType.Tilt);
        Beh("U005", "쿠션 안기", "Umong",  BehaviorCategory.Rest,        NeedType.Rest,     40, 15, 30, "cushion",  MotionType.Sway, Emotion.Joy, 0.2f);
        Beh("U008", "간식 먹기", "Umong",  BehaviorCategory.Eat,         NeedType.Fullness, 35,  8, 14, "snack",    MotionType.Bounce, Emotion.Joy, 0.3f);
        Beh("U010", "물 주기",   "Umong",  BehaviorCategory.HobbyQuiet,  NeedType.Play,     20,  8, 14, "water",    MotionType.Tilt);
        Beh("U016", "명상",      "Umong",  BehaviorCategory.Rest,        NeedType.Rest,     20, 12, 20, "meditate", MotionType.SlowBreathe);
        // 몽지
        Beh("M004", "공놀이",     "Mongzi", BehaviorCategory.HobbyActive, NeedType.Play,     30, 10, 18, "ball",  MotionType.Squash, Emotion.Joy, 0.5f);
        Beh("M006", "낮잠",       "Mongzi", BehaviorCategory.Rest,        NeedType.Rest,     40, 15, 25, "sleep", MotionType.SlowBreathe);
        Beh("M007", "간식 먹기",  "Mongzi", BehaviorCategory.Eat,         NeedType.Fullness, 35,  6, 12, "snack", MotionType.Bounce, Emotion.Joy, 0.4f);
        Beh("M010", "물 주기",    "Mongzi", BehaviorCategory.HobbyQuiet,  NeedType.Play,     20,  6, 10, "water", MotionType.Tilt);
        Beh("M013", "신나게 점프", "Mongzi", BehaviorCategory.HobbyActive, NeedType.Play,     15,  5,  9, "jump",  MotionType.Squash, Emotion.Joy, 0.3f);
        // 담
        Beh("D003", "앉아서 휴식", "Dam", BehaviorCategory.Rest,       NeedType.Rest,     40, 15, 25, "sit",   MotionType.Breathe);
        Beh("D005", "노래 부르기", "Dam", BehaviorCategory.Music,      NeedType.Play,     20, 10, 18, "sing",  MotionType.Rhythm, Emotion.Joy, 0.3f);
        Beh("D007", "간식 먹기",   "Dam", BehaviorCategory.Eat,        NeedType.Fullness, 35,  8, 14, "snack", MotionType.Bounce);
        Beh("D009", "먼지 털기",   "Dam", BehaviorCategory.Clean,      NeedType.Play,     10,  8, 14, "dust",  MotionType.Sway);
        Beh("D010", "식물 관리",   "Dam", BehaviorCategory.HobbyQuiet, NeedType.Play,     20, 10, 16, "water", MotionType.Tilt);
        // 추가 가구용 (기획서 행동 표)
        Beh("U004", "낮잠",       "Umong",  BehaviorCategory.Rest,        NeedType.Rest,     45, 18, 30, "sleep", MotionType.SlowBreathe);
        Beh("U006", "인형 안기",  "Umong",  BehaviorCategory.Rest,        NeedType.Rest,     30, 12, 20, "doll",  MotionType.Squash, Emotion.Joy, 0.2f);
        Beh("U007", "차 마시기",  "Umong",  BehaviorCategory.Eat,         NeedType.Fullness, 20, 10, 16, "tea",   MotionType.Bounce, Emotion.Calm, 0f);
        Beh("M005", "춤추기",     "Mongzi", BehaviorCategory.HobbyActive, NeedType.Play,     25,  8, 14, "happy", MotionType.Rhythm, Emotion.Joy, 0.4f);
        Beh("M008", "차 마시기",  "Mongzi", BehaviorCategory.Eat,         NeedType.Fullness, 20,  6, 10, "tea",   MotionType.Tilt);
        Beh("M009", "청소",       "Mongzi", BehaviorCategory.Clean,       NeedType.Play,     10,  6, 10, "sweep", MotionType.Sway);
        Beh("M012", "꽃 관찰",    "Mongzi", BehaviorCategory.HobbyQuiet,  NeedType.Play,     15,  6, 10, "flower", MotionType.Tilt);
        Beh("D004", "수면",       "Dam",    BehaviorCategory.Rest,        NeedType.Rest,     45, 18, 30, "sleep", MotionType.SlowBreathe);
        Beh("D006", "음악 감상",  "Dam",    BehaviorCategory.Music,       NeedType.Play,     20, 12, 20, "listen", MotionType.Tilt, Emotion.Joy, 0.2f);
        Beh("D008", "차 마시기",  "Dam",    BehaviorCategory.Eat,         NeedType.Fullness, 20, 10, 16, "tea",   MotionType.Breathe);
        Beh("U009", "청소",       "Umong",  BehaviorCategory.Clean,       NeedType.Play,     10,  8, 14, "sweep", MotionType.Sway);

        // ---- furniture ----
        // 사용 지점은 칸 가운데에 오도록 잡는다 (칸 = 0.5유닛, 피벗 = 점유 칸의 아래 가운데)
        FurnitureData Fur(string id, string name, int price, MoodTag mood, string sprite, Vector2Int footprint,
                          Vector2[] pts, int[] facing, bool front, params string[] beh)
        {
            var f = LoadOrCreate<FurnitureData>($"{DataDir}/Furniture/{id}.asset");
            f.id = id; f.displayName = name; f.tier = FurnitureTier.Common; f.price = price; f.starPrice = 0; f.mood = mood; f.set = null;
            f.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFurn}/{sprite}.png");
            if (!f.sprite) Debug.LogWarning($"[BuildPrototype] missing furniture sprite {sprite}");
            f.footprint = footprint;
            f.usePoints = pts; f.useFacing = facing; f.userInFront = front;
            f.advertisements = beh.Select(k => B[k]).ToArray();
            EditorUtility.SetDirty(f);
            return f;
        }
        var cushion = Fur("cushion", "쿠션", 120, MoodTag.Cozy, "cushion_round", new Vector2Int(2, 1),
            new[] { new Vector2(0f, 0.2f) }, new[] { 0 }, true, "U005", "M006", "D003");           // 쿠션 위에 앉는다
        cushion.flatOnFloor = true;   // 방석은 바닥에 깔림: 친구가 앞뒤 어디에 있든 친구 아래
        var plate = Fur("snack_plate", "간식 접시", 180, MoodTag.Cozy, "snack_table", new Vector2Int(2, 1),
            new[] { new Vector2(-0.75f, 0.25f), new Vector2(0.75f, 0.25f) }, new[] { 1, -1 }, false, "U008", "M007", "D007");
        var ball = Fur("ball", "공", 240, MoodTag.Lively, "ball", new Vector2Int(1, 1),
            new[] { new Vector2(-0.5f, 0.25f) }, new[] { 1 }, true, "M004");
        var shelf = Fur("bookshelf", "책장", 420, MoodTag.Cozy, "bookshelf", new Vector2Int(3, 1),
            new[] { new Vector2(0f, -0.25f) }, new[] { 0 }, true, "U003", "D009");                 // 책장 앞 칸
        var plant = Fur("plant", "화분", 160, MoodTag.Garden, "flower_pot", new Vector2Int(2, 1),
            new[] { new Vector2(-0.75f, 0.25f) }, new[] { 1 }, true, "U010", "M010", "D010");

        // ---- 나머지 가구 (상점·보관함용). 폭 ≈ 스프라이트 폭을 칸(0.5)으로 반올림, 깊이 1칸 (큰 가구는 2칸) ----
        // 사용 지점: 앉는 가구 = 가구 위(친구 앞), 탁자 = 양옆 칸, 벽 쪽 가구 = 앞 칸
        Vector2[] P(params float[] xy) { var r = new Vector2[xy.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]); return r; }
        Vector2Int F(int w, int d) => new Vector2Int(w, d);
        // 칸 수 = 그림 폭(SliceAtlases.WorldWidth)을 칸(0.5)으로 반올림. 탁자 옆자리 x = ±(폭/2 + 0.25)
        var extra = new List<FurnitureData>
        {
            Fur("sofa", "소파", 520, MoodTag.Cozy, "sofa", F(4, 2), P(-0.45f, 0.35f, 0.45f, 0.35f), new[] { 0, 0 }, true, "D003", "U006", "M006"),
            Fur("bed", "침대", 600, MoodTag.Cozy, "bed", F(4, 2), P(0f, 0.45f), new[] { 0 }, true, "U004", "M006", "D004"),
            Fur("rocking_chair", "흔들의자", 380, MoodTag.Cozy, "rocking_chair", F(3, 1), P(0f, 0.3f), new[] { 0 }, true, "D003", "U006"),
            Fur("bench", "벤치", 280, MoodTag.Garden, "bench", F(4, 1), P(-0.45f, 0.3f, 0.45f, 0.3f), new[] { 0, 0 }, true, "D003", "M006"),
            Fur("tea_table", "찻상", 300, MoodTag.Cozy, "tea_table", F(3, 2), P(-1f, 0.25f, 1f, 0.25f), new[] { 1, -1 }, false, "U007", "M008", "D008"),
            Fur("low_table", "좌식 테이블", 260, MoodTag.Cozy, "low_table", F(3, 2), P(-1f, 0.25f, 1f, 0.25f), new[] { 1, -1 }, false, "U008", "M007", "D007"),
            Fur("dining_table", "식탁", 480, MoodTag.Cozy, "dining_table", F(4, 2), P(-1.25f, 0.25f, 1.25f, 0.25f), new[] { 1, -1 }, false, "U008", "M007", "D007", "U007", "M008", "D008"),
            Fur("fridge", "냉장고", 500, MoodTag.Lively, "fridge", F(2, 1), P(0f, -0.25f), new[] { 0 }, true, "U008", "M007", "D007"),
            Fur("sink", "싱크대", 420, MoodTag.Lively, "sink", F(3, 1), P(0f, -0.25f), new[] { 0 }, true, "M009", "D009"),
            Fur("stove", "스토브", 450, MoodTag.Cozy, "stove", F(3, 1), P(0f, -0.25f), new[] { 0 }, true, "U007", "D008"),
            Fur("record_player", "레코드 플레이어", 450, MoodTag.Music, "record_player", F(2, 1), P(-0.75f, 0.25f, 0.75f, 0.25f), new[] { 1, -1 }, true, "D006", "D005", "M005"),
            Fur("piano", "피아노", 800, MoodTag.Music, "piano", F(4, 2), P(0f, -0.25f), new[] { 0 }, true, "D005", "M005"),
            Fur("desk", "책상", 380, MoodTag.Cozy, "desk", F(4, 2), P(0f, -0.25f), new[] { 0 }, true, "U003"),
            Fur("cabinet", "장식장", 340, MoodTag.Cozy, "cabinet", F(3, 1), P(0f, -0.25f), new[] { 0 }, true, "D009", "M009"),
            Fur("chest", "수납함", 200, MoodTag.Cozy, "chest", F(2, 1), P(0f, -0.25f), new[] { 0 }, true, "D009"),
            Fur("plant_stand", "화분대", 200, MoodTag.Garden, "plant_stand", F(2, 1), P(-0.75f, 0.25f), new[] { 1 }, true, "U010", "M012", "D010"),
            Fur("mirror", "거울", 260, MoodTag.Lively, "mirror", F(2, 1), P(0f, -0.25f), new[] { 0 }, true),
            Fur("floor_lamp", "스탠드 조명", 220, MoodTag.Cozy, "floor_lamp", F(2, 1), P(0f, -0.25f), new[] { 0 }, true),
            Fur("rug_oval", "타원 러그", 240, MoodTag.Cozy, "rug_oval", F(4, 3), P(0f, 0.75f), new[] { 0 }, true),
        };
        extra.First(f => f.id == "rug_oval").flatOnFloor = true;   // 러그도 바닥에 깔림
        // 고급 가구: 별로 산다 (출석 도장·오늘의 부탁으로 일주일에 10개 남짓)
        foreach (var (pid, stars) in new[] { ("piano", 6), ("rocking_chair", 3), ("mirror", 2) })
        {
            var pf = extra.First(f => f.id == pid);
            pf.tier = FurnitureTier.Premium; pf.starPrice = stars; EditorUtility.SetDirty(pf);
        }
        // 앉거나 눕는 가구: 언제나 친구 아래에 그린다
        foreach (var f in extra) f.belowCharacters = f.id is "sofa" or "bed" or "rocking_chair" or "bench";
        foreach (var f in extra) EditorUtility.SetDirty(f);

        // ---- 가구 세트 (테마) 6종: 세트마다 가구 5개 + 어울리는 벽지·바닥 ----
        // 그림은 ImportThemeSets가 Art/Furniture/Themes/에 자른다. 칸 수 = 그림 폭(ImportThemeSets.Furniture)을 칸(0.5)으로 반올림
        Directory.CreateDirectory(DataDir + "/Sets");
        var sets = new List<FurnitureSetData>();
        var themed = new List<FurnitureData>();
        FurnitureData Th(string id, string name, int price, Vector2Int footprint, Vector2[] pts, int[] facing, bool front, params string[] beh)
        {
            var f = Fur(id, name, price, MoodTag.None, "Themes/" + id, footprint, pts, facing, front, beh);
            f.tier = FurnitureTier.Theme;
            themed.Add(f);
            return f;
        }
        void Set(string id, string name, string desc, MoodTag mood, string hex, params FurnitureData[] pieces)
        {
            var st = LoadOrCreate<FurnitureSetData>($"{DataDir}/Sets/{id}.asset");
            st.id = id; st.displayName = name; st.description = desc; st.mood = mood;
            ColorUtility.TryParseHtmlString(hex, out st.color);
            st.pieces = pieces; st.wallId = "wall_" + id; st.floorId = "floor_" + id;
            foreach (var f in pieces) { f.set = st; f.mood = mood; EditorUtility.SetDirty(f); }
            EditorUtility.SetDirty(st);
            sets.Add(st);
        }
        // 자주 쓰는 사용 지점: 앉는 2인 가구 / 1인 의자 / 벽 쪽 앞 칸 / 바닥 깔개 / 탁자 양옆 / 작은 가구 양옆
        Vector2[] seat2 = P(-0.45f, 0.35f, 0.45f, 0.35f), seat1 = P(0f, 0.3f), front1 = P(0f, -0.25f), rugPt = P(0f, 0.75f);
        Vector2[] side3 = P(-1f, 0.25f, 1f, 0.25f), side4 = P(-1.25f, 0.25f, 1.25f, 0.25f), side2 = P(-0.75f, 0.25f, 0.75f, 0.25f);
        int[] lr = { 1, -1 }, zero = { 0 }, zero2 = { 0, 0 };

        Set("cottage", "꽃무늬 첫집", "크림빛 잔꽃무늬와 꿀빛 마루. 처음 꾸미는 방처럼 포근해요.", MoodTag.Cozy, "#FFE3E6",
            Th("cottage_sofa", "꽃무늬 2인 소파", 560, F(4, 2), seat2, zero2, true, "D003", "U006", "M006"),
            Th("cottage_rocking_chair", "꽃 흔들의자", 400, F(2, 1), seat1, zero, true, "D003", "U006"),
            Th("cottage_rug", "꽃 러그", 260, F(4, 3), rugPt, zero, true),
            Th("cottage_table", "둥근 꽃 탁자", 320, F(3, 2), side3, lr, false, "U007", "M008", "D008"),
            Th("cottage_lamp", "프릴 스탠드", 230, F(2, 1), front1, zero, true));
        Set("nook", "초록빛 책방", "세이지색 잎사귀 벽과 헤링본 마루. 조용히 책 읽기 좋은 구석이에요.", MoodTag.Cozy, "#DDEFD8",
            Th("nook_bookshelf", "낮은 책장", 440, F(3, 1), front1, zero, true, "U003", "D009"),
            Th("nook_reading_chair", "독서의자", 420, F(3, 1), seat1, zero, true, "U003", "D003", "U006"),
            Th("nook_leaf_lamp", "잎사귀 스탠드", 240, F(2, 1), front1, zero, true),
            Th("nook_book_stack", "책 더미", 160, F(2, 1), P(-0.75f, 0.25f), new[] { 1 }, true, "U003"),
            Th("nook_side_table", "동그란 곁탁자", 200, F(2, 1), side2, lr, false, "U008", "M007", "D007"));
        Set("jam", "잼 향기 부엌", "열매 깅엄 벽과 버터색 타일. 달콤한 냄새가 솔솔 나요.", MoodTag.Lively, "#FFE9C7",
            Th("jam_fridge", "둥근 냉장고", 520, F(2, 1), front1, zero, true, "U008", "M007", "D007"),
            Th("jam_sink", "민트 싱크대", 440, F(3, 1), front1, zero, true, "M009", "D009", "U009"),
            Th("jam_oven", "작은 오븐", 460, F(3, 1), front1, zero, true, "U007", "D008", "M008"),
            Th("jam_table", "깅엄 식탁", 500, F(4, 2), side4, lr, false, "U008", "M007", "D007", "U007", "M008", "D008"),
            Th("jam_shelf", "잼 선반", 280, F(3, 1), front1, zero, true, "M007", "U008"));
        Set("tearoom", "살구빛 티룸", "살구색 레이스와 복숭아빛 마루. 따뜻한 차 한 잔이 어울려요.", MoodTag.Cozy, "#FFE0CF",
            Th("tea_low_table", "낮은 찻상", 320, F(3, 2), side3, lr, false, "U007", "M008", "D008"),
            Th("tea_cushion", "방석", 140, F(2, 1), P(0f, 0.2f), zero, true, "U005", "M006", "D003"),
            Th("tea_service", "찻잔 세트", 260, F(2, 1), side2, lr, false, "U007", "M008", "D008"),
            Th("tea_cabinet", "찻잔 장식장", 360, F(3, 1), front1, zero, true, "D009", "M009"),
            Th("tea_rug", "레이스 러그", 260, F(4, 3), rugPt, zero, true));
        Set("starlit", "별밤 연주실", "라일락 별무늬와 보랏빛 마루. 밤마다 작은 음악회가 열려요.", MoodTag.Music, "#E6DDF5",
            Th("star_piano", "별빛 피아노", 820, F(4, 2), front1, zero, true, "D005", "M005"),
            Th("star_record_player", "보랏빛 레코드 플레이어", 460, F(2, 1), side2, lr, true, "D006", "D005", "M005"),
            Th("star_moon_lamp", "달 스탠드", 240, F(2, 1), front1, zero, true),
            Th("star_tambourine", "탬버린 받침", 300, F(2, 1), side2, lr, true, "M005", "D005"),
            Th("star_rug", "별 러그", 260, F(4, 3), rugPt, zero, true));
        Set("seaside", "모래알 바닷방", "하늘색 물결 벽과 유목 마루. 파도 소리가 들릴 것 같아요.", MoodTag.Garden, "#D8EEF5",
            Th("sea_bench", "물결 벤치", 340, F(4, 1), P(-0.45f, 0.3f, 0.45f, 0.3f), zero2, true, "D003", "M006"),
            Th("sea_shell_table", "조개 테이블", 320, F(3, 2), side3, lr, false, "U008", "M007", "D007"),
            Th("sea_lighthouse", "등대 조명", 260, F(2, 1), front1, zero, true),
            Th("sea_bottle_shelf", "유리병 선반", 280, F(3, 1), front1, zero, true, "D009", "M012"),
            Th("sea_rug", "물결 러그", 260, F(4, 3), rugPt, zero, true));
        foreach (var f in themed)
        {
            f.flatOnFloor = f.id is "cottage_rug" or "tea_rug" or "star_rug" or "sea_rug" or "tea_cushion";
            f.belowCharacters = f.id is "cottage_sofa" or "cottage_rocking_chair" or "nook_reading_chair" or "sea_bench";
            EditorUtility.SetDirty(f);
        }
        extra.AddRange(themed);

        // ---- characters ----
        CharacterConfig Chr(string id, string name, string hex, float walk, float tempo,
                            (BehaviorCategory, float)[] w, float[] decay, (string key, string file)[] poses, string[] greet, params string[] free)
        {
            var c = LoadOrCreate<CharacterConfig>($"{DataDir}/Characters/{id}.asset");
            c.id = id; c.displayName = name; ColorUtility.TryParseHtmlString(hex, out c.themeColor);
            c.walkSpeed = walk; c.motionTempo = tempo; c.startingNeed = 70f;
            c.weights = w.Select(x => new CategoryWeight { category = x.Item1, weight = x.Item2 }).ToArray();
            c.needDecayMultipliers = Enumerable.Range(0, 4).Select(i => new NeedValue { need = (NeedType)i, value = decay[i] }).ToArray();
            c.poses = poses.Select(p =>
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtChars}/{id}/{p.file}.png");
                if (!s) Debug.LogWarning($"[BuildPrototype] missing pose sprite {id}/{p.file}");
                return new PoseEntry { key = p.key, sprite = s };
            }).ToArray();
            c.greetings = greet;
            c.freeBehaviors = free.Select(k => B[k]).ToArray();
            EditorUtility.SetDirty(c);
            return c;
        }
        var R = BehaviorCategory.Rest; var Q = BehaviorCategory.HobbyQuiet; var A = BehaviorCategory.HobbyActive;
        var M = BehaviorCategory.Music; var E = BehaviorCategory.Eat; var C = BehaviorCategory.Clean; var S = BehaviorCategory.Social;

        var umong = Chr("Umong", "우몽", "#7FA77A", 0.9f, 0.85f,
            new[] { (R, 1.6f), (Q, 1.7f), (A, 0.5f), (M, 0.9f), (E, 1.0f), (C, 1.2f), (S, 0.9f) },
            new[] { 1.0f, 0.8f, 0.6f, 0.9f },
            new[] { ("stand","umong_stand"), ("walk","umong_walk_b"), ("sit","umong_sit"), ("sleep","umong_sleep_b"),
                    ("happy","umong_happy"), ("read","umong_read"), ("cushion","umong_cushion"), ("snack","umong_snack"),
                    ("water","umong_water_b"), ("meditate","umong_meditate"), ("worry","umong_worry"), ("sulk","umong_sulk"),
                    ("angry","umong_sulk"), ("shy","umong_embarrassed"), ("cry","umong_cry"), ("gift","umong_gift_shy"),
                    ("tea","umong_tea_b"), ("hide_book","umong_hide_book"), ("flower","umong_flower"), ("doll","umong_doll_sit"),
                    // 같은 키 = 변형 (행동마다 하나를 고름)
                    ("sit","umong_sit_b"), ("sleep","umong_sleep"), ("tea","umong_tea"), ("water","umong_water"), ("cry","umong_cry_b"),
                    ("doll","umong_teddy"), ("gift","umong_gift"), ("sweep","umong_sweep"), ("sweep","umong_sweep_b"),
                    // 호감도 반응
                    ("excited","umong_excited"), ("cheer","umong_cheer"), ("nervous","umong_nervous"), ("held","umong_held") },
            new[] { "음… 따뜻해", "…조용하다", "음… 폭신해" }, "U016", "U009");

        var mongzi = Chr("Mongzi", "몽지", "#E0607E", 1.4f, 1.3f,
            new[] { (R, 0.6f), (Q, 0.5f), (A, 1.8f), (M, 1.2f), (E, 1.4f), (C, 0.7f), (S, 1.2f) },
            new[] { 1.3f, 1.4f, 1.5f, 1.2f },
            new[] { ("stand","mongzi_wink"), ("walk","mongzi_walk"), ("sit","mongzi_sit"), ("sleep","mongzi_sleep"),
                    ("happy","mongzi_laugh"), ("angry","mongzi_angry"), ("worry","mongzi_worry"), ("jump","mongzi_jump"),
                    ("snack","mongzi_cookie"), ("tea","mongzi_tea"), ("sweep","mongzi_sweep"), ("water","mongzi_water"),
                    ("gift","mongzi_gift"), ("ball","mongzi_ball"), ("greet","mongzi_greet"), ("doll","mongzi_doll"),
                    ("shy","mongzi_flustered"), ("sulk","mongzi_sulk"), ("stomp","mongzi_stomp"), ("flower","mongzi_flower"),
                    ("sit","mongzi_sit_b"), ("sit","mongzi_sit_c"), ("snack","mongzi_snack"), ("tea","mongzi_tea_b"), ("water","mongzi_water_b"),
                    ("sweep","mongzi_sweep_b"), ("angry","mongzi_angry_b"), ("gift","mongzi_gift_b"),
                    ("excited","mongzi_excited"), ("big_laugh","mongzi_big_laugh"), ("giggle","mongzi_giggle"), ("grumpy","mongzi_grumpy"), ("held","mongzi_held") },
            new[] { "이거 내 거!", "놀자 놀자!", "배고파!" }, "M013");

        var dam = Chr("Dam", "담", "#5B9BE0", 1.05f, 1.0f,
            new[] { (R, 1.4f), (Q, 1.0f), (A, 0.8f), (M, 1.8f), (E, 1.2f), (C, 1.1f), (S, 1.6f) },
            new[] { 1.0f, 0.9f, 1.0f, 1.3f },
            new[] { ("stand","dam_stand"), ("walk","dam_walk"), ("sit","dam_sit"), ("sleep","dam_sleep"),
                    ("happy","dam_happy"), ("sad","dam_sad"), ("worry","dam_worry"), ("snack","dam_snack"),
                    ("tea","dam_tea"), ("dust","dam_dust"), ("water","dam_water"), ("gift","dam_gift"),
                    ("listen","dam_listen"), ("greet","dam_greet"), ("sing","dam_sing"), ("surprise","dam_surprise"),
                    ("sulk","dam_sad"), ("angry","dam_worry"),
                    ("walk2","dam_walk_b"), ("sit","dam_sit_b"), ("sleep","dam_sleep_b"), ("sing","dam_music_wave"), ("sing","dam_tambourine"),
                    ("excited","dam_excited"), ("proud","dam_proud"), ("calm","dam_calm"), ("held","dam_held") },
            new[] { "같이 먹을래~", "괜찮아~", "반가워~" }, "D005");

        // 선호 시간대·소개 (선호 시간대는 보완서에 없는 제안값)
        umong.preferredPeriod = TimeOfDay.Evening;  umong.personality = "차분하고 포근해요. 책과 쿠션, 식물을 좋아해요.";
        mongzi.preferredPeriod = TimeOfDay.Day;     mongzi.personality = "활발하고 장난기 많아요. 공놀이와 간식이 최고!";
        dam.preferredPeriod = TimeOfDay.Night;      dam.personality = "느긋하고 다정한 중재자. 음악과 함께 쉬는 걸 좋아해요.";
        // 터치 반응 (보완서 '터치와 관찰 상호작용'): 탭 인사 U017 / M018 / D012, 연속 탭은 캐릭터마다 다르게
        umong.greetPose = "happy";  umong.petPose = "shy";    umong.sleepLine = "음냐…";
        umong.spamTaps = 3; umong.spamPose = "hide_book"; umong.spamLine = "…부, 부끄러워"; umong.spamEmotion = Emotion.Shy; umong.spamEmotionMinutes = 1f;
        mongzi.greetPose = "greet"; mongzi.petPose = "happy"; mongzi.sleepLine = "쿨… 쿨…";
        mongzi.spamTaps = 3; mongzi.spamPose = "sulk"; mongzi.spamLine = "흥! 그만 눌러!"; mongzi.spamEmotion = Emotion.Sulky; mongzi.spamEmotionMinutes = 1.5f;   // M016 삐쳐서 앉기
        dam.greetPose = "greet";    dam.petPose = "happy";    dam.sleepLine = "…zzz";
        dam.spamTaps = 0;   // 담은 매번 같은 인사

        // 호감도 단계별 반응 (기획 초안 대사). index 0 = 1단계 낯가림 … 4 = 5단계 소중한 친구
        StageReaction SR(string gp, string pp, string[] g, string[] pl) => new StageReaction { greetPose = gp, petPose = pp, greetLines = g, petLines = pl };
        umong.stageReactions = new[]
        {
            SR("nervous", "shy",   new[] { "…아, 안녕.", "(꾸벅)" },                  new[] { "…!" }),
            SR("happy",   "shy",   new[] { "또 왔구나.", "음… 반가워." },             new[] { "…간지러워." }),
            SR("happy",   "shy",   new[] { "오늘은 뭐 읽을까.", "와 줘서 좋아." },     new[] { "음… 좋아." }),
            SR("excited", "happy", new[] { "기다리고 있었어.", "조용히 같이 있자." },  new[] { "…조금만 더." }),
            SR("cheer",   "cheer", new[] { "너랑 있으면 포근해.", "…늘 고마워." },     new[] { "…조금만 더.", "포근해…" }),
        };
        umong.friendlySpamPose = "shy"; umong.friendlySpamLine = "…부끄럽지만, 괜찮아";
        umong.sleepTalkLines = new[] { "…책… 다 읽었어…", "…음냐… 포근해…" };
        umong.petLimitLine = "오늘은 충분해.";
        umong.stageUpPose = "gift"; umong.stageUpLines = new[] { "…너랑은 편해.", "이거… 너 줄게." };

        mongzi.stageReactions = new[]
        {
            SR("grumpy",    "giggle",    new[] { "누구야?", "흥, 뭐야!" },                    new[] { "간지러워!" }),
            SR("greet",     "giggle",    new[] { "또 왔어? 놀자!", "헤헤, 안녕!" },            new[] { "히히, 간지러워!" }),
            SR("greet",     "happy",     new[] { "공놀이 할래?", "나 오늘 점프 열 번 했다!" }, new[] { "헤헤, 좋아!" }),
            SR("excited",   "big_laugh", new[] { "늦었잖아! 기다렸다고!", "너 오면 신나!" },   new[] { "헤헤, 최고!" }),
            SR("big_laugh", "big_laugh", new[] { "너는 내 최고 친구야!", "내 간식 반 줄게!" }, new[] { "헤헤, 최고!", "더 해 줘!" }),
        };
        mongzi.friendlySpamPose = "jump"; mongzi.friendlySpamLine = "장난치는 거지? 나도!";
        mongzi.sleepTalkLines = new[] { "…같이 놀자… 쿨…", "…간식… 내 거…" };
        mongzi.petLimitLine = "또? 내일 또 해 줘!";
        mongzi.stageUpPose = "gift"; mongzi.stageUpLines = new[] { "이거 너 줄게! 특별히!", "우리 이제 더 친한 거다!" };

        dam.stageReactions = new[]
        {
            SR("calm",    "happy",   new[] { "반가워~", "처음 보는 얼굴이네~" },               new[] { "에헤헤~" }),
            SR("greet",   "happy",   new[] { "천천히 쉬다 가~", "같이 먹을래~" },             new[] { "에헤헤~ 좋다~" }),
            SR("greet",   "happy",   new[] { "오늘 하루 어땠어~?", "노래 하나 들려줄까~" },    new[] { "기분 좋다~" }),
            SR("excited", "excited", new[] { "네가 오면 다들 좋아해~", "몽지가 너 기다렸어~" }, new[] { "기분 좋다~" }),
            SR("proud",   "excited", new[] { "오래오래 함께하자~", "넌 우리 가족이야~" },       new[] { "기분 좋다~", "고마워~" }),
        };
        dam.sleepTalkLines = new[] { "…랄라… 음냐…", "…다들… 잘 자~…" };
        dam.petLimitLine = "오늘은 고마웠어~";
        dam.stageUpPose = "proud"; dam.stageUpLines = new[] { "우리 더 친해졌네~", "앞으로도 잘 부탁해~" };

        // ---------- 방 취향 · 먼지 반응 ----------
        FurnitureData FD(string id) => new[] { cushion, plate, ball, shelf, plant }.Concat(extra).First(f => f.id == id);
        umong.favoriteMoods = new[] { MoodTag.Cozy };
        umong.favoriteFurniture = new[] { FD("bookshelf"), FD("desk"), FD("tea_table") };
        umong.dustSensitivity = 1.5f; umong.cleansDust = true;
        umong.dustLines2 = new[] { "…여기 먼지 있어.", "청소하고 싶다…", "(먼지를 빤히 본다)" };
        umong.dustLines3 = new[] { "…숨쉬기 답답해.", "같이 치워 줄래…?", "책에 먼지 앉겠다…" };
        umong.dustClearedLines = new[] { "…고마워. 상쾌해.", "반짝반짝하다." };
        umong.dustReactPose = "worry"; umong.dustReactMotion = MotionType.Shake; umong.dustInterruptChance = 0.3f; umong.dustClearedPose = "cheer";

        mongzi.favoriteMoods = new[] { MoodTag.Lively };
        mongzi.favoriteFurniture = new[] { FD("ball"), FD("fridge"), FD("mirror") };
        mongzi.dustSensitivity = 0.5f; mongzi.cleansDust = false;
        mongzi.dustLines2 = new[] { "먼지 공이다! 굴려 볼까?", "데굴데굴~", "먼지랑 술래잡기 해야지!" };
        mongzi.dustLines3 = new[] { "먼지 친구가 너무 많아졌어…", "이건 좀 많다!", "에잇, 발에 자꾸 걸려!" };
        mongzi.dustClearedLines = new[] { "에이, 먼지 공 없어졌네! 헤헤 깨끗하다!", "우와, 바닥이 반짝반짝!" };
        mongzi.dustReactPose = "grumpy"; mongzi.dustReactMotion = MotionType.Bounce; mongzi.dustInterruptChance = 0f; mongzi.dustClearedPose = "big_laugh";

        dam.favoriteMoods = new[] { MoodTag.Music, MoodTag.Garden };
        dam.favoriteFurniture = new[] { FD("record_player"), FD("piano"), FD("plant_stand") };
        dam.dustSensitivity = 1f; dam.cleansDust = false;
        dam.dustLines2 = new[] { "에, 에취~!", "코가 간질간질해~", "먼지가 춤을 추네~" };
        dam.dustLines3 = new[] { "에취! 에취~! 어지러워~", "청소… 해 줄 수 있어~?", "노래하다가 재채기 나오겠어~" };
        dam.dustClearedLines = new[] { "와~ 공기가 맑아졌어~", "고마워~ 이제 노래 부를 수 있겠다~" };
        dam.dustReactPose = "surprise"; dam.dustReactMotion = MotionType.Shake; dam.dustInterruptChance = 0.6f; dam.dustClearedPose = "happy";

        // ---------- 잡기: 꾹 누른 채 끌면 번쩍 들림 ----------
        umong.grabLines = new[] { "어, 어어…?!", "히익… 높아…", "내, 내려 줘…" };
        umong.grabLinesClose = new[] { "…너라면, 괜찮아.", "조금 높지만… 재밌다." };
        umong.dangleLines = new[] { "…무서워…", "책… 떨어뜨릴 것 같아…", "바닥이… 멀어…" };
        umong.dropLines = new[] { "휴우…", "…다리가 후들거려.", "땅이다… 다행이야." };
        umong.landPose = "nervous"; umong.landMotion = MotionType.Shake;
        umong.grabEmotion = Emotion.Embarrassed; umong.grabEmotionMinutes = 1f;

        mongzi.grabLines = new[] { "우와아! 높다!", "더 높이! 더 높이!", "슝~ 난다!" };
        mongzi.grabLinesClose = new[] { "역시 너밖에 없어!", "우리 같이 날자!" };
        mongzi.dangleLines = new[] { "빙글빙글 돌려 줘!", "헤헤, 하늘을 나는 기분!", "저기까지 날아가자!" };
        mongzi.dropLines = new[] { "또 해 줘!", "착지 성공!", "한 번 더! 한 번 더!" };
        mongzi.landPose = "excited"; mongzi.landMotion = MotionType.Squash;
        mongzi.grabEmotion = Emotion.Joy; mongzi.grabEmotionMinutes = 1f;

        dam.grabLines = new[] { "어머, 나 무거운데~", "이러면 곤란해~", "음… 둥실둥실하네~" };
        dam.grabLinesClose = new[] { "너한테 안기니 포근하다~", "오늘은 특별히 봐줄게~" };
        dam.dangleLines = new[] { "천천히 내려 줘~", "흔들흔들~ 어지러워~", "다들 보고 있잖아~" };
        dam.dropLines = new[] { "고마워~ 살살 내려 줘서~", "휴~ 땅이 좋아~", "이제 좀 쉬어야겠다~" };
        dam.landPose = "calm"; dam.landMotion = MotionType.Breathe;
        dam.grabEmotion = Emotion.Calm;

        // ---------- 선물 ----------
        if (!AssetDatabase.IsValidFolder($"{DataDir}/Gifts")) AssetDatabase.CreateFolder(DataDir, "Gifts");
        GiftData Gift(string id, string name, int price, string iconPath, string desc)
        {
            var g = LoadOrCreate<GiftData>($"{DataDir}/Gifts/{id}.asset");
            g.id = id; g.displayName = name; g.price = price; g.description = desc;
            g.icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (!g.icon) Debug.LogWarning($"[BuildPrototype] missing gift icon {iconPath}");
            EditorUtility.SetDirty(g);
            return g;
        }
        var gCookie = Gift("cookie", "쿠키 한 접시", 40, $"{ArtFurn}/snack_table.png", "갓 구운 버터 쿠키");
        var gFlower = Gift("flower", "들꽃 화분", 50, $"{ArtFurn}/flower_pot.png", "작고 향긋한 꽃");
        var gTea = Gift("herb_tea", "허브차", 60, $"{Icons}/act_tea.png", "따끈한 캐모마일");
        var gBook = Gift("storybook", "그림책", 80, $"{Icons}/act_read.png", "포근한 동화 한 권");
        var gBall = Gift("new_ball", "새 공", 90, $"{ArtFurn}/ball.png", "통통 튀는 말랑 공");
        var gRecord = Gift("record", "레코드판", 120, $"{Icons}/act_music.png", "흥얼거리기 좋은 노래");
        var gStar = Gift("star_candy", "별사탕", 150, $"{Icons}/cur_star.png", "모두가 반기는 반짝 사탕");
        var giftList = new[] { gCookie, gFlower, gTea, gBook, gBall, gRecord, gStar };

        GiftTaste T(GiftData g, GiftLevel l) => new GiftTaste { gift = g, level = l };
        GiftReaction GR(string pose, MotionType m, params string[] lines) => new GiftReaction { pose = pose, motion = m, lines = lines };

        umong.giftTastes = new[] { T(gBook, GiftLevel.Loved), T(gTea, GiftLevel.Loved), T(gFlower, GiftLevel.Liked), T(gStar, GiftLevel.Loved) };
        umong.giftReceivePose = "gift";
        umong.giftReactions = new[]
        {
            GR("shy",   MotionType.Breathe, "아, 고마워…", "(꾸벅) 잘 쓸게."),
            GR("happy", MotionType.Bounce,  "고마워. 소중히 할게.", "음… 기뻐."),
            GR("cheer", MotionType.Squash,  "…이거, 정말 좋아해!", "어떻게 알았어…? 고마워."),
        };
        umong.giftLimitLine = "오늘은 벌써 받았는걸… 그래도 고마워.";

        mongzi.giftTastes = new[] { T(gCookie, GiftLevel.Loved), T(gBall, GiftLevel.Loved), T(gRecord, GiftLevel.Liked), T(gStar, GiftLevel.Loved) };
        mongzi.giftReceivePose = "gift";
        mongzi.giftReactions = new[]
        {
            GR("giggle",    MotionType.Breathe, "음… 고마워!", "이게 뭐야? 신기하다!"),
            GR("happy",     MotionType.Bounce,  "오, 좋은데? 고마워!", "헤헤, 받아 줄게!"),
            GR("big_laugh", MotionType.Squash,  "우와아! 이거 내 최애야!", "진짜? 나 주는 거지? 최고!"),
        };
        mongzi.giftLimitLine = "또 줘? 헤헤, 내일 또 줘!";

        dam.giftTastes = new[] { T(gRecord, GiftLevel.Loved), T(gFlower, GiftLevel.Loved), T(gTea, GiftLevel.Liked), T(gCookie, GiftLevel.Liked), T(gStar, GiftLevel.Loved) };
        dam.giftReceivePose = "greet";
        dam.giftReactions = new[]
        {
            GR("calm",    MotionType.Breathe, "고마워~ 마음만으로도 좋아~", "어머, 선물이네~"),
            GR("happy",   MotionType.Bounce,  "정말 고마워~ 잘 쓸게~", "마음이 따뜻해진다~"),
            GR("excited", MotionType.Squash,  "어머, 내가 제일 좋아하는 거야~", "고마워~ 오늘 하루가 반짝반짝해~"),
        };
        dam.giftLimitLine = "오늘은 충분히 받았어~ 고마워~";
        foreach (var c in new[] { umong, mongzi, dam }) EditorUtility.SetDirty(c);

        AssetDatabase.SaveAssets();
        var panelSettings = MakePanelSettings();

        // ---- scene ----
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 6.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0xF9, 0xEA, 0xDB, 0xFF);   // 방 배경 벽색: 길쭉한 화면에서 위쪽 여백이 벽처럼 이어진다
        camGo.AddComponent<CameraRig>();
        camGo.transform.position = new Vector3(0, 0, -10);
        var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpCamType != null) camGo.AddComponent(urpCamType);

        var lightType = System.Type.GetType("UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime");
        if (lightType != null)
        {
            var lgo = new GameObject("Global Light 2D");
            var l = lgo.AddComponent(lightType);
            var so = new SerializedObject(l);
            var lt = so.FindProperty("m_LightType"); if (lt != null) lt.intValue = 4; // Global
            var li = so.FindProperty("m_Intensity"); if (li != null) li.floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var bg = new GameObject("Room_Background");
        var bgr = bg.AddComponent<SpriteRenderer>();
        bgr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtEnv}/room_cream.png");   // 바닥선 월드 y ≈ 0.6
        bgr.sortingOrder = -10000;

        // 벽지·바닥: 0번은 배경 그림 그대로, 나머지는 타일로 덮는다
        var themeGo = new GameObject("Room_Theme");
        var theme = themeGo.AddComponent<RoomTheme>();
        SpriteRenderer Layer(string n, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(themeGo.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            r.enabled = false;
            return r;
        }
        theme.wallRenderer = Layer("Wall", -9990);
        theme.floorRenderer = Layer("Floor", -9990);
        Sprite Env(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtEnv}/{n}.png");
        RoomTheme.Option Opt(string id, string name, bool baseOption = false) =>
            new RoomTheme.Option { id = id, displayName = name, tile = baseOption ? null : Env(id), preview = Env(id) };
        theme.walls = new[]
        {
            Opt("wall_cream", "크림", true),
            Opt("wall_pink_stripe", "분홍 줄무늬"),
            Opt("wall_mint_dot", "민트 물방울"),
            Opt("wall_blue_check", "하늘 체크"),
            Opt("wall_lilac_star", "라일락 별"),
            Opt("wall_yellow_flower", "노랑 꽃"),
            // 가구 세트 벽지 (세트 순서)
            Opt("wall_cottage", "크림색 잔꽃무늬"),
            Opt("wall_nook", "세이지색 잎사귀 줄무늬"),
            Opt("wall_jam", "열매 장식 깅엄 체크"),
            Opt("wall_tearoom", "살구색 레이스 무늬"),
            Opt("wall_starlit", "라일락색 별무늬"),
            Opt("wall_seaside", "하늘색 물결과 조개무늬"),
        };
        theme.floors = new[]
        {
            Opt("floor_wood_light", "밝은 나무", true),
            Opt("floor_wood_dark", "짙은 나무"),
            Opt("floor_wood_pink", "분홍 나무"),
            Opt("floor_tatami", "다다미"),
            Opt("floor_tile_mint", "민트 타일"),
            Opt("floor_tile_pink", "분홍 타일"),
            // 가구 세트 바닥 (세트 순서)
            Opt("floor_cottage", "꿀빛 오크 마루"),
            Opt("floor_nook", "월넛 헤링본 마루"),
            Opt("floor_jam", "버터색 체크 타일"),
            Opt("floor_tearoom", "옅은 복숭아빛 마루"),
            Opt("floor_starlit", "보랏빛 목재 마루"),
            Opt("floor_seaside", "모래색 유목 마루"),
        };
        foreach (var o in theme.walls.Concat(theme.floors))
            if (!o.preview) throw new System.Exception("missing tile " + o.id);
        foreach (var st in sets)
            if (!theme.walls.Any(o => o.id == st.wallId) || !theme.floors.Any(o => o.id == st.floorId))
                throw new System.Exception("set room tiles missing for " + st.id);

        // 벽 장식 (상호작용 없음). 피벗 = 아래 가운데
        var wall = new GameObject("Wall_Decor").transform;
        void Decor(string name, float x, float y, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(wall);
            go.transform.position = new Vector3(x, y, 0f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFurn}/Wall/{name}.png");
            r.sortingOrder = -9000 + order;
            if (!r.sprite) Debug.LogWarning($"[BuildPrototype] missing wall sprite {name}");
        }
        Decor("window_arch", 1.5f, 1.7f, 0);
        // 벽 장식(커튼·액자·시계·가랜드)은 두지 않는다: 첫날 방은 창문만 있는 빈방 (앨범 R1과 같은 모습)

        var sys = new GameObject("GameSystems");
        sys.AddComponent<GameClock>().balance = balance;
        sys.AddComponent<FurnitureManager>();
        sys.AddComponent<BehaviorScheduler>().balance = balance;
        var grid = sys.AddComponent<RoomGrid>();
        grid.origin = new Vector2(-3.25f, -4.5f); grid.cellSize = 0.5f; grid.cols = 13; grid.rows = 10;
        var inv = sys.AddComponent<Inventory>();
        inv.startingItems = new List<Inventory.Entry>   // 꾸미기·보장 규칙 테스트용: 둘은 보관함에서 시작
        {
            new Inventory.Entry { data = plate, count = 1 },
            new Inventory.Entry { data = ball, count = 1 },
        };
        // 상점이 생기기 전까지는 나머지 가구를 하나씩 보관함에 넣어 꾸미기에서 써 볼 수 있게 한다
        // 나머지 가구는 상점에서 모래알로 산다
        sys.AddComponent<Wallet>().balance = balance;
        sys.AddComponent<SandProducer>().balance = balance;
        sys.AddComponent<CharacterTouch>().balance = balance;
        sys.AddComponent<AffectionSystem>().balance = balance;
        var bag = sys.AddComponent<GiftBag>();
        bag.startingItems = new List<GiftBag.Entry> { new GiftBag.Entry { gift = gFlower, count = 1 } };   // 처음 한 번 건네 보도록
        sys.AddComponent<GiftSystem>().balance = balance;
        var roomScore = sys.AddComponent<RoomScore>();
        roomScore.balance = balance;
        roomScore.sets = sets.ToArray();
        sys.AddComponent<OfflineReward>().balance = balance;
        sys.AddComponent<AlbumSystem>().data = BuildAlbum();
        sys.AddComponent<DailySystem>();   // 출석 도장·오늘의 부탁
        var save = sys.AddComponent<SaveSystem>();
        save.giftCatalog = giftList;

        // 굴러다니는 먼지: 그림 너비(약 400px)가 월드 0.7 정도
        string[] dustNames = { "dust_loose", "dust_tangle", "dust_swirl" };
        foreach (var n in dustNames)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath($"{Root}/Art/Props/{n}.png");
            if (imp.textureType != TextureImporterType.Sprite || Mathf.Abs(imp.spritePixelsPerUnit - 570f) > 0.1f)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 570f;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.SaveAndReimport();
            }
        }
        var dustGo = new GameObject("Dust");
        var dustMgr = dustGo.AddComponent<DustManager>();
        dustMgr.balance = balance;
        dustMgr.sprites = dustNames.Select(n => AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/Props/{n}.png")).ToArray();
        sys.AddComponent<DebugOverlay>();

        var furnRoot = new GameObject("Furniture").transform;

        var deco = new GameObject("DecorateMode");
        var dm = deco.AddComponent<DecorateMode>();
        dm.furnitureRoot = furnRoot;
        var ovGo = new GameObject("GridOverlay");
        ovGo.transform.SetParent(deco.transform);
        dm.overlay = ovGo.AddComponent<GridOverlay>();

        // 칸 좌표 (ox, oy) = 점유 칸 묶음의 왼쪽 아래 칸
        Vector2 Cell(int ox, int oy, int w) => grid.origin + new Vector2(ox * grid.cellSize + w * grid.cellSize * 0.5f, oy * grid.cellSize);
        void Place(FurnitureData d, int ox, int oy)
        {
            var go = new GameObject(d.displayName);
            go.transform.SetParent(furnRoot);
            go.transform.position = Cell(ox, oy, d.footprint.x);
            var fr = go.AddComponent<SpriteRenderer>();
            fr.sprite = d.sprite;
            fr.sortingOrder = SortOrder.ForFurniture(d, go.transform.position.y);   // 에디터(플레이 전)에서도 앞뒤가 맞게
            go.AddComponent<Furniture>().data = d;
        }
        Place(shelf, 1, 9);     // 벽 앞 맨 뒷줄
        Place(plant, 10, 9);
        Place(cushion, 3, 4);

        // ---- UI (UI Toolkit) ----
        var uiGo = new GameObject("HomeUI");
        var pr = uiGo.AddComponent<PanelRenderer>();
        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root + "/UI/Home/Home.uxml");
        pr.panelSettings = panelSettings;
        pr.visualTreeAsset = uxml;
        var prSo = new SerializedObject(pr);
        prSo.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
        prSo.FindProperty("sourceAsset").objectReferenceValue = uxml;
        prSo.ApplyModifiedPropertiesWithoutUndo();
        var ui = uiGo.AddComponent<SandFriends.UI.HomeUIController>();
        ui.catalog = new[] { cushion, plate, ball, shelf, plant }.Concat(extra).ToArray();
        save.furnitureCatalog = ui.catalog;
        Sprite Icon(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Icons}/{n}.png");
        ui.shopIcon = Icon("ic_shop");
        ui.decorateIcon = Icon("ic_decorate");
        ui.albumIcon = Icon("ic_album");
        ui.friendsIcon = Icon("ic_friends");
        ui.sandIcon = Icon("cur_sand");
        ui.gifts = giftList;
        ui.giftIcon = Icon("gift_box");
        var fx = uiGo.AddComponent<SandFriends.UI.HomeFxController>();
        fx.sandIcon = Icon("cur_sand");
        fx.heartIcon = Icon("heart_full");
        fx.emoHappy = Icon("emo_happy"); fx.emoAngry = Icon("emo_angry"); fx.emoSad = Icon("emo_sad");
        fx.thoughtBubble = Icon("bubble_thought");
        fx.actSleep = Icon("act_sleep"); fx.actTea = Icon("act_tea"); fx.actRead = Icon("act_read"); fx.actMusic = Icon("act_music"); fx.actWalk = Icon("act_walk");
        fx.sparkleIcon = Icon("fx_sparkle"); fx.heartUpIcon = Icon("heart_up");
        fx.giftBoxIcon = Icon("gift_box");
        fx.dustIcon = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/Props/dust_tangle.png");
        var prologue = sys.AddComponent<PrologueController>();   // 첫날 프롤로그 (타이틀에서 새 게임으로 들어올 때)
        prologue.fx = fx; prologue.ui = ui;

        var charRoot = new GameObject("Friends").transform;
        void Spawn(CharacterConfig cfg, Vector2 p)
        {
            var go = new GameObject(cfg.id);
            go.transform.SetParent(charRoot);
            go.transform.position = p;
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = cfg.GetPose("stand");
            sr.sortingOrder = SortOrder.FromY(p.y);
            var mc = go.AddComponent<SpriteMotionController>();
            mc.visual = vis.transform; mc.spriteRenderer = sr; mc.baseScale = 0.85f;
            vis.transform.localScale = new Vector3(0.85f, 0.85f, 1f);
            var cc = go.AddComponent<CharacterController2D>();
            cc.config = cfg; cc.motion = mc;
        }
        Spawn(umong, new Vector2(-0.5f, -1.0f));
        Spawn(mongzi, new Vector2(1.5f, -3.0f));
        Spawn(dam, new Vector2(-1.75f, -3.75f));

        // PanelRenderer가 만들어진 직후 넣은 Panel Settings 참조가 비는 경우가 있어 저장 직전에 다시 넣는다
        var prSo2 = new SerializedObject(pr);
        prSo2.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
        prSo2.ApplyModifiedProperties();
        EditorUtility.SetDirty(pr);
        EditorSceneManager.MarkSceneDirty(scene);

        EditorSceneManager.SaveScene(scene, ScenePath);

        // Home 씬을 빌드 첫 씬으로
        var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        int titleAt = list.FindIndex(s => s.path.EndsWith("/Title.unity"));   // 타이틀이 있으면 그 다음
        list.Insert(titleAt + 1, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 960;

        return $"OK: {B.Count} behaviors, {5 + extra.Count} furniture, 3 characters, scene {ScenePath}";
    }

    // ---------- 추억 앨범 ----------
    const string ArtAlbum = Root + "/Art/Album";

    static AlbumData BuildAlbum()
    {
        var album = LoadOrCreate<AlbumData>($"{DataDir}/Album.asset");
        Sprite Img(string file)
        {
            string path = $"{ArtAlbum}/{file}.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) { Debug.LogWarning("앨범 그림 없음: " + path); return null; }
            bool dirty = imp.textureType != TextureImporterType.Sprite || imp.maxTextureSize != 1024 || imp.mipmapEnabled
                         || imp.spriteImportMode != SpriteImportMode.Single;
            if (dirty)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = false;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        AlbumEntry E(string id, AlbumChapter ch, string title, string file, string scene, string note, string hint,
                     AlbumGrade grade, AlbumCondition cond, string who, string param, int value, float gx, float gy)
            => new AlbumEntry
            {
                id = id, chapter = ch, title = title, image = Img(file), scene = scene, note = note, hint = hint, grade = grade,
                condition = cond, characterId = who, param = param, value = value, grain = new Vector2(gx, gy),
            };

        album.entries = new[]
        {
            E("U1", AlbumChapter.Umong, "책 속 오후", "Album_U1_Book_Afternoon",
              "오후 햇살 아래 책장에 귀를 걸치고 책을 읽는 우몽", "…이 책, 세 번째 읽는 거야. 그래도 좋아.", "책장 근처가 조용해요…",
              AlbumGrade.Daily, AlbumCondition.BehaviorDiscovered, "Umong", "U003", 0, 0.926f, 0.912f),
            E("U2", AlbumChapter.Umong, "꾸벅, 안녕", "Album_U2_Shy_Greeting",
              "책을 품에 꼭 안고 수줍게 인사하는 우몽", "…안, 안녕. 오늘도 와 줬구나.", "자꾸 인사해 주면…",
              AlbumGrade.Special, AlbumCondition.AffectionStage, "Umong", null, 2, 0.933f, 0.782f),
            E("M1", AlbumChapter.Mongzi, "공 하나면 충분해", "Album_M1_Ball_Play",
              "리본 달린 공 위로 폴짝 뛰어오른 몽지", "봤어? 봤어? 나 엄청 높이 뛰었지!", "공이 굴러다니면…",
              AlbumGrade.Daily, AlbumCondition.BehaviorDiscovered, "Mongzi", "M004", 0, 0.137f, 0.866f),
            E("M2", AlbumChapter.Mongzi, "흥!", "Album_M2_Sulking",
              "팔짱을 끼고 볼을 부풀린 몽지", "흥! …그래도 조금만 더 놀아 주면 봐줄게.", "너무 자꾸 건드리면?",
              AlbumGrade.Daily, AlbumCondition.SpamReaction, "Mongzi", null, 0, 0.105f, 0.622f),
            E("D1", AlbumChapter.Dam, "랄라, 탬버린", "Album_D1_Tambourine",
              "한쪽 발을 들고 탬버린을 두드리는 담", "랄라~ 같이 불러 줄래~?", "담이 흥얼거릴 때가 있어요",
              AlbumGrade.Daily, AlbumCondition.BehaviorDiscovered, "Dam", "D005", 0, 0.769f, 0.817f),
            E("D2", AlbumChapter.Dam, "반가워~", "Album_D2_Warm_Welcome",
              "현관에서 두 팔을 벌려 맞이하는 담", "어서 와~ 기다리고 있었어~", "자꾸 인사해 주면…",
              AlbumGrade.Special, AlbumCondition.AffectionStage, "Dam", null, 2, 0.912f, 0.838f),
            E("T1", AlbumChapter.Together, "소파는 둘이 앉아야", "Album_T1_Sofa_For_Two",
              "꾸벅꾸벅 조는 우몽의 어깨에 몽지가 기대는 순간", "쉿, 우몽이 깨면 안 돼. …나도 졸려. (몽지)", "소파는 혼자 쓰기 넓어요",
              AlbumGrade.Special, AlbumCondition.SharedFurniture, null, "sofa", 2, 0.806f, 0.630f),
            E("T2", AlbumChapter.Together, "티타임", "Album_T2_Tea_Time",
              "살구빛 저녁, 찻상을 마주 보고 차를 마시는 우몽과 담", "차는 둘이 마셔야 더 따뜻해~ (담)", "찻상에는 자리가 둘이에요",
              AlbumGrade.Special, AlbumCondition.SharedFurniture, null, "tea_table", 2, 0.704f, 0.808f),
            E("R1", AlbumChapter.Room, "우리 방 첫날", "Album_R1_First_Day",
              "아직 가구가 없는 새 방에 나란히 선 세 친구", "여기가 우리 방이야! 뭐부터 놓을까? (몽지)", "",
              AlbumGrade.Daily, AlbumCondition.FirstRun, null, null, 0, 0.500f, 0.926f),
            E("R2", AlbumChapter.Room, "새 가구 왔다!", "Album_R2_New_Furniture",
              "상자에서 꺼낸 흔들의자를 둘러보는 세 친구", "우와, 흔들흔들한다! 내가 먼저 앉아 볼래! (몽지)", "상점에서 무언가를 사면",
              AlbumGrade.Special, AlbumCondition.BoughtAndPlaced, null, null, 0, 0.190f, 0.894f),
        };
        album.starterFurniture = new[] { "cushion", "snack_plate", "ball", "bookshelf", "plant" };
        EditorUtility.SetDirty(album);
        return album;
    }

    static PanelSettings MakePanelSettings()
    {
        string tssPath = Root + "/UI/Theme.tss";
        if (!File.Exists(tssPath))
        {
            File.WriteAllText(tssPath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(tssPath, ImportAssetOptions.ForceSynchronousImport);
        }
        var ps = LoadOrCreate<PanelSettings>(Root + "/UI/PanelSettings.asset");
        ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tssPath);
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1080, 1920);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0f;   // 세로형: 폭 기준. 길쭉한 기기는 세로 공간이 늘어난다
        EditorUtility.SetDirty(ps);
        AssetDatabase.SaveAssets();
        return ps;
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a) return a;
        a = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }
}
