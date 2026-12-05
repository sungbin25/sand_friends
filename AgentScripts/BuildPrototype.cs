// Phase 1 prototype builder: data assets (GameBalance, 3 characters, 15 behaviors, 5 furniture),
// placeholder room/furniture art, and the Home scene. Safe to re-run: it updates assets in place.
// Run: unity command script run --file AgentScripts/BuildPrototype.cs --entry BuildPrototype.All
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SandFriends;
using SandFriends.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildPrototype
{
    const string Root = "Assets/_Project";
    const string ArtChars = Root + "/Art/Characters";
    const string ArtPh = Root + "/Art/Placeholder";
    const string DataDir = Root + "/Data";
    const string ScenePath = Root + "/Scenes/Home.unity";

    public static string All()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty) return "ABORT: the open scene has unsaved changes: " + active.path;

        foreach (var d in new[] { ArtPh, DataDir + "/Characters", DataDir + "/Behaviors", DataDir + "/Furniture", Root + "/Scenes" })
            Directory.CreateDirectory(d);

        MakePlaceholderArt();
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
        FurnitureData Fur(string id, string name, int price, MoodTag mood, string sprite, Vector2[] pts, int[] facing, bool front, params string[] beh)
        {
            var f = LoadOrCreate<FurnitureData>($"{DataDir}/Furniture/{id}.asset");
            f.id = id; f.displayName = name; f.tier = FurnitureTier.Common; f.price = price; f.mood = mood;
            f.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPh}/{sprite}.png");
            f.usePoints = pts; f.useFacing = facing; f.userInFront = front;
            f.advertisements = beh.Select(k => B[k]).ToArray();
            EditorUtility.SetDirty(f);
            return f;
        }
        var cushion = Fur("cushion", "쿠션", 120, MoodTag.Cozy, "ph_cushion",
            new[] { new Vector2(0f, -0.02f) }, new[] { 0 }, true, "U005", "M006", "D003");
        var plate = Fur("snack_plate", "간식 접시", 180, MoodTag.Cozy, "ph_snack_plate",
            new[] { new Vector2(-0.6f, 0.06f), new Vector2(0.6f, 0.06f) }, new[] { 1, -1 }, false, "U008", "M007", "D007");
        var ball = Fur("ball", "공", 240, MoodTag.Lively, "ph_ball",
            new[] { new Vector2(-0.5f, 0.02f) }, new[] { 1 }, true, "M004");
        var shelf = Fur("bookshelf", "책장", 420, MoodTag.Cozy, "ph_bookshelf",
            new[] { new Vector2(0f, -0.3f) }, new[] { 0 }, true, "U003", "D009");
        var plant = Fur("plant", "화분", 160, MoodTag.Garden, "ph_plant",
            new[] { new Vector2(-0.65f, -0.05f) }, new[] { 1 }, true, "U010", "M010", "D010");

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

        AssetDatabase.SaveAssets();

        // ---- scene ----
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 6.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.96f, 0.91f, 0.84f);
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
        bgr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPh}/ph_room.png");
        bgr.sortingOrder = -10000;

        var sys = new GameObject("GameSystems");
        sys.AddComponent<GameClock>().balance = balance;
        sys.AddComponent<FurnitureManager>();
        sys.AddComponent<BehaviorScheduler>().balance = balance;
        var room = sys.AddComponent<RoomArea>();
        room.walkable = new Rect(-3.0f, -4.6f, 6.0f, 4.6f);
        sys.AddComponent<DebugOverlay>();

        var furnRoot = new GameObject("Furniture").transform;
        void Place(FurnitureData d, Vector2 p)
        {
            var go = new GameObject(d.displayName);
            go.transform.SetParent(furnRoot);
            go.transform.position = p;
            go.AddComponent<SpriteRenderer>().sprite = d.sprite;
            go.AddComponent<Furniture>().data = d;
        }
        Place(shelf, new Vector2(-2.2f, 0.4f));
        Place(plant, new Vector2(2.5f, 0.35f));
        Place(cushion, new Vector2(-1.4f, -2.3f));
        Place(plate, new Vector2(1.3f, -1.3f));
        Place(ball, new Vector2(0.4f, -3.5f));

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
            var mc = go.AddComponent<SpriteMotionController>();
            mc.visual = vis.transform; mc.spriteRenderer = sr; mc.baseScale = 0.85f;
            vis.transform.localScale = new Vector3(0.85f, 0.85f, 1f);
            var cc = go.AddComponent<CharacterController2D>();
            cc.config = cfg; cc.motion = mc;
        }
        Spawn(umong, new Vector2(-0.6f, -0.9f));
        Spawn(mongzi, new Vector2(1.6f, -2.9f));
        Spawn(dam, new Vector2(-1.9f, -3.9f));

        EditorSceneManager.SaveScene(scene, ScenePath);

        // Home 씬을 빌드 첫 씬으로
        var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 960;

        return $"OK: {B.Count} behaviors, 5 furniture, 3 characters, scene {ScenePath}";
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a) return a;
        a = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    // ================= placeholder art =================
    // 정식 아트가 오기 전까지 쓰는 단색 도형. 파일명 ph_* 로 구분한다.

    static readonly Color32 Line = new Color32(0x5a, 0x3e, 0x2e, 255);

    class Canvas
    {
        public int w, h; public Color32[] px;
        public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color32[w * h]; }
        public void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
        public void Rect(float x0, float y0, float x1, float y1, Color32 c)
        {
            for (int y = Mathf.Max(0, (int)y0); y < Mathf.Min(h, (int)y1); y++)
                for (int x = Mathf.Max(0, (int)x0); x < Mathf.Min(w, (int)x1); x++) px[y * w + x] = c;
        }
        public void Ellipse(float cx, float cy, float rx, float ry, Color32 c)
        {
            for (int y = Mathf.Max(0, (int)(cy - ry - 1)); y < Mathf.Min(h, (int)(cy + ry + 2)); y++)
                for (int x = Mathf.Max(0, (int)(cx - rx - 1)); x < Mathf.Min(w, (int)(cx + rx + 2)); x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) px[y * w + x] = c;
                }
        }
        public void OutlinedEllipse(float cx, float cy, float rx, float ry, Color32 fill, int t = 4)
        { Ellipse(cx, cy, rx, ry, Line); Ellipse(cx, cy, rx - t, ry - t, fill); }
        public void OutlinedRect(float x0, float y0, float x1, float y1, Color32 fill, int t = 4)
        { Rect(x0, y0, x1, y1, Line); Rect(x0 + t, y0 + t, x1 - t, y1 - t, fill); }
    }

    static Color32 Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    static void MakePlaceholderArt()
    {
        // 방 배경 1080x1920, PPU 150 → 7.2 x 12.8 유닛 (카메라 Ortho 6.4와 일치). 바닥선은 월드 y = 0.6
        var room = new Canvas(1080, 1920);
        int floorLine = Mathf.RoundToInt((0.6f + 6.4f) * 150f);
        for (int y = 0; y < 1920; y++)
            for (int x = 0; x < 1080; x++)
            {
                Color32 c;
                if (y >= floorLine)
                {
                    bool stripe = (x / 60) % 2 == 0;
                    c = stripe ? Hex("#F6E7DA") : Hex("#F1DDCD");
                }
                else
                {
                    int plank = (floorLine - y) / 70;
                    c = plank % 2 == 0 ? Hex("#E2BE95") : Hex("#D9B288");
                    if ((floorLine - y) % 70 < 3) c = Hex("#C49C74");
                }
                room.px[y * 1080 + x] = c;
            }
        room.Rect(0, floorLine - 4, 1080, floorLine + 26, Hex("#C9A27E"));      // 걸레받이
        room.OutlinedRect(620, floorLine + 330, 900, floorLine + 640, Hex("#CFE6F2"), 8); // 창문
        room.Rect(756, floorLine + 334, 764, floorLine + 636, Line);
        room.Rect(624, floorLine + 481, 896, floorLine + 489, Line);
        Save(room, "ph_room", 150f, new Vector2(0.5f, 0.5f));

        // 쿠션 1.1 x 0.55 유닛
        var cu = new Canvas(220, 110);
        cu.OutlinedEllipse(110, 50, 106, 46, Hex("#F4A9B8"));
        cu.Ellipse(110, 60, 70, 22, Hex("#F8C3CE"));
        Save(cu, "ph_cushion", 200f, new Vector2(0.5f, 0.05f));

        // 간식 접시 0.8 x 0.4
        var pl = new Canvas(160, 80);
        pl.OutlinedEllipse(80, 26, 76, 22, Hex("#FFFFFF"));
        pl.OutlinedEllipse(56, 42, 20, 16, Hex("#C68B59"), 3);
        pl.OutlinedEllipse(96, 44, 20, 16, Hex("#D9A066"), 3);
        pl.OutlinedEllipse(78, 56, 18, 14, Hex("#B97A48"), 3);
        Save(pl, "ph_snack_plate", 200f, new Vector2(0.5f, 0.05f));

        // 공 0.5
        var ba = new Canvas(100, 100);
        ba.OutlinedEllipse(50, 50, 48, 48, Hex("#F26B6B"));
        ba.Rect(6, 44, 94, 56, Hex("#FFF4E0"));
        ba.OutlinedEllipse(50, 50, 12, 12, Hex("#FFF4E0"), 3);
        Save(ba, "ph_ball", 200f, new Vector2(0.5f, 0.02f));

        // 책장 1.3 x 2.0
        var sh = new Canvas(260, 400);
        sh.OutlinedRect(0, 0, 260, 400, Hex("#B98A62"), 6);
        Color32[] books = { Hex("#E57373"), Hex("#64B5F6"), Hex("#81C784"), Hex("#FFD54F"), Hex("#BA68C8"), Hex("#4DB6AC") };
        int bi = 0;
        for (int s = 0; s < 3; s++)
        {
            int y0 = 14 + s * 128;
            sh.Rect(6, y0 - 8, 254, y0, Line);
            int x = 18;
            while (x < 230)
            {
                int bw = 18 + (bi * 7) % 14, bh = 80 + (bi * 13) % 30;
                sh.OutlinedRect(x, y0, x + bw, y0 + bh, books[bi % books.Length], 3);
                x += bw + 3; bi++;
            }
        }
        Save(sh, "ph_bookshelf", 200f, new Vector2(0.5f, 0.0f));

        // 화분 0.7 x 1.2
        var pt = new Canvas(140, 240);
        for (int y = 0; y < 90; y++)
        {
            float half = 34 + y * 0.18f;
            pt.Rect(70 - half - 4, y, 70 + half + 4, y + 1, Line);
            if (y > 3) pt.Rect(70 - half, y, 70 + half, y + 1, Hex("#D9825B"));
        }
        pt.OutlinedRect(22, 82, 118, 100, Hex("#E39672"), 4);
        pt.OutlinedEllipse(70, 160, 46, 52, Hex("#7CB86F"));
        pt.OutlinedEllipse(42, 140, 26, 30, Hex("#8CC97E"));
        pt.OutlinedEllipse(100, 146, 26, 30, Hex("#6EAA62"));
        pt.OutlinedEllipse(70, 205, 24, 26, Hex("#93D085"));
        Save(pt, "ph_plant", 200f, new Vector2(0.5f, 0.0f));
    }

    static void Save(Canvas c, string name, float ppu, Vector2 pivot)
    {
        string path = $"{ArtPh}/{name}.png";
        var t = new Texture2D(c.w, c.h, TextureFormat.RGBA32, false);
        t.SetPixels32(c.px); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 2048;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
    }
}
