// Prototype builder: data assets (GameBalance, 3 characters, 15 behaviors, 5 furniture) and the Home scene.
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

        // ---- furniture ----
        // 사용 지점은 칸 가운데에 오도록 잡는다 (칸 = 0.5유닛, 피벗 = 점유 칸의 아래 가운데)
        FurnitureData Fur(string id, string name, int price, MoodTag mood, string sprite, Vector2Int footprint,
                          Vector2[] pts, int[] facing, bool front, params string[] beh)
        {
            var f = LoadOrCreate<FurnitureData>($"{DataDir}/Furniture/{id}.asset");
            f.id = id; f.displayName = name; f.tier = FurnitureTier.Common; f.price = price; f.mood = mood;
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
        var ball = Fur("ball", "공", 240, MoodTag.Lively, "ball", new Vector2Int(2, 1),
            new[] { new Vector2(-0.75f, 0.25f) }, new[] { 1 }, true, "M004");
        var shelf = Fur("bookshelf", "책장", 420, MoodTag.Cozy, "bookshelf", new Vector2Int(3, 1),
            new[] { new Vector2(0f, -0.25f) }, new[] { 0 }, true, "U003", "D009");                 // 책장 앞 칸
        var plant = Fur("plant", "화분", 160, MoodTag.Garden, "flower_pot", new Vector2Int(2, 1),
            new[] { new Vector2(-0.75f, 0.25f) }, new[] { 1 }, true, "U010", "M010", "D010");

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
                    ("tea","umong_tea_b"), ("hide_book","umong_hide_book"), ("flower","umong_flower"), ("doll","umong_doll_sit") },
            new[] { "음… 따뜻해", "…조용하다", "음… 폭신해" }, "U016");

        var mongzi = Chr("Mongzi", "몽지", "#E0607E", 1.4f, 1.3f,
            new[] { (R, 0.6f), (Q, 0.5f), (A, 1.8f), (M, 1.2f), (E, 1.4f), (C, 0.7f), (S, 1.2f) },
            new[] { 1.3f, 1.4f, 1.5f, 1.2f },
            new[] { ("stand","mongzi_wink"), ("walk","mongzi_walk"), ("sit","mongzi_sit"), ("sleep","mongzi_sleep"),
                    ("happy","mongzi_laugh"), ("angry","mongzi_angry"), ("worry","mongzi_worry"), ("jump","mongzi_jump"),
                    ("snack","mongzi_cookie"), ("tea","mongzi_tea"), ("sweep","mongzi_sweep"), ("water","mongzi_water"),
                    ("gift","mongzi_gift"), ("ball","mongzi_ball"), ("greet","mongzi_greet"), ("doll","mongzi_doll"),
                    ("shy","mongzi_flustered"), ("sulk","mongzi_sulk"), ("stomp","mongzi_stomp"), ("flower","mongzi_flower") },
            new[] { "이거 내 거!", "놀자 놀자!", "배고파!" }, "M013");

        var dam = Chr("Dam", "담", "#5B9BE0", 1.05f, 1.0f,
            new[] { (R, 1.4f), (Q, 1.0f), (A, 0.8f), (M, 1.8f), (E, 1.2f), (C, 1.1f), (S, 1.6f) },
            new[] { 1.0f, 0.9f, 1.0f, 1.3f },
            new[] { ("stand","dam_stand"), ("walk","dam_walk"), ("sit","dam_sit"), ("sleep","dam_sleep"),
                    ("happy","dam_happy"), ("sad","dam_sad"), ("worry","dam_worry"), ("snack","dam_snack"),
                    ("tea","dam_tea"), ("dust","dam_dust"), ("water","dam_water"), ("gift","dam_gift"),
                    ("listen","dam_listen"), ("greet","dam_greet"), ("sing","dam_sing"), ("surprise","dam_surprise"),
                    ("sulk","dam_sad"), ("angry","dam_worry") },
            new[] { "같이 먹을래~", "괜찮아~", "반가워~" }, "D005");

        // 선호 시간대·소개 (선호 시간대는 보완서에 없는 제안값)
        umong.preferredPeriod = TimeOfDay.Evening;  umong.personality = "차분하고 포근해요. 책과 쿠션, 식물을 좋아해요.";
        mongzi.preferredPeriod = TimeOfDay.Day;     mongzi.personality = "활발하고 장난기 많아요. 공놀이와 간식이 최고!";
        dam.preferredPeriod = TimeOfDay.Night;      dam.personality = "느긋하고 다정한 중재자. 음악과 함께 쉬는 걸 좋아해요.";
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
        Decor("curtain", 1.5f, 1.62f, 1);
        Decor("frame_landscape", -2.0f, 1.75f, 0);
        Decor("wall_clock", -0.25f, 2.3f, 0);
        Decor("garland", 0.0f, 4.0f, 0);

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
        ui.catalog = new[] { cushion, plate, ball, shelf, plant };
        Sprite Icon(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Icons}/{n}.png");
        ui.shopIcon = Icon("ic_shop");
        ui.decorateIcon = Icon("ic_decorate");
        ui.albumIcon = Icon("ic_album");
        ui.friendsIcon = Icon("ic_friends");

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

        return $"OK: {B.Count} behaviors, 5 furniture, 3 characters, scene {ScenePath}";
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
