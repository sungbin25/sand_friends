// 가구·벽 장식·UI 아틀라스를 개별 PNG 스프라이트로 자르고, 벽지·바닥 타일과 방 배경을 가져온다.
// 원본은 ArtSource/Sheets (ASCII 이름 사본). 다시 돌려도 같은 결과로 덮어쓴다.
// Run: unity command script run --file AgentScripts/SliceAtlases.cs --entry SliceAtlases.All --timeout 600
//
// 자르는 방식: 알파 > 128 픽셀을 4-연결로 묶고, 면적이 MinArea 이상인 덩어리만 남긴다(배경의 반투명 잡티 제거).
// 각 덩어리는 중심이 들어간 격자 칸에 배정한다. 칸 안의 덩어리를 모두 합친 영역을 잘라내며,
// 남긴 덩어리에서 3px 이내 픽셀만 복사해 외곽 안티에일리어싱은 살리고 잡티는 지운다.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class SliceAtlases
{
    const string Src = "ArtSource/Sheets";
    const string Furn = "Assets/_Project/Art/Furniture";
    const string Wall = "Assets/_Project/Art/Furniture/Wall";
    const string Env = "Assets/_Project/Art/Environment";
    const string Icons = "Assets/_Project/UI/Icons";
    const int MinArea = 150;
    const int Pad = 6;

    enum Kind { Furniture, UI }

    struct Job
    {
        public string file, dir; public int cols, rows; public Kind kind; public string[] names;
        public Job(string f, string d, int c, int r, Kind k, params string[] n) { file = f; dir = d; cols = c; rows = r; kind = k; names = n; }
    }

    // 벽 장식은 시트 전체에 같은 배율 (260px = 1유닛, 1칸 = 0.5유닛)
    const float FurniturePPU = 260f;

    // 바닥 가구는 실제 크기감에 맞춰 가구마다 그림 폭(유닛)을 정한다. 가로세로 비율은 원본 그대로.
    // 기준: 친구 키 ≈ 1.4~1.7유닛, 방 폭 7.2유닛. 대형(침대·소파·책장) > 중형(탁자·가전) > 소형(방석·공·화분)
    static readonly Dictionary<string, float> WorldWidth = new Dictionary<string, float>
    {
        // 대형
        { "bed", 2.0f }, { "sofa", 2.2f }, { "bookshelf", 1.6f }, { "piano", 2.0f }, { "dining_table", 2.0f },
        { "desk", 1.8f }, { "bench", 1.8f }, { "cabinet", 1.6f }, { "rug_oval", 2.2f },
        // 중형
        { "fridge", 1.15f }, { "sink", 1.35f }, { "stove", 1.25f }, { "rocking_chair", 1.3f }, { "tea_table", 1.35f },
        { "low_table", 1.45f }, { "chest", 1.2f }, { "mirror", 1.0f }, { "record_player", 1.0f },
        // 소형
        { "floor_lamp", 0.8f }, { "plant_stand", 0.85f }, { "flower_pot", 0.8f }, { "cushion_round", 0.9f },
        { "snack_table", 0.95f }, { "ball", 0.55f },
    };

    static readonly Job[] Jobs =
    {
        new Job("furn_atlas_a.png", Furn, 4, 3, Kind.Furniture,
            "sofa", "cushion_round", "bed", "bookshelf", "tea_table", "snack_table", "record_player", "ball",
            "flower_pot", "bench", "chest", "cabinet"),
        new Job("furn_atlas_b.png", Furn, 4, 3, Kind.Furniture,
            "floor_lamp", "rug_oval", "low_table", "rocking_chair", "fridge", "sink", "stove", "dining_table",
            "piano", "mirror", "desk", "plant_stand"),
        new Job("furn_wall_decor.png", Wall, 4, 3, Kind.Furniture,
            "window_square", "window_arch", "curtain", "wall_clock", "frame_flower", "frame_landscape", "garland", "macrame",
            "shelf_books", "shelf_plant", "wall_lamp", "hook_rack"),
        new Job("ui_menu.png", Icons, 4, 4, Kind.UI,
            "btn_pill_mint", "btn_pill_cream", "btn_pill_pink", "btn_pill_gray",
            "ic_close", "ic_back", "ic_add", "ic_confirm",
            "ic_shop", "ic_decorate", "ic_album", "ic_friends",
            "ic_settings", "ic_home", "ic_bag", "ic_lock"),
        new Job("ui_deco_album_dialog.png", Icons, 4, 4, Kind.UI,
            "ic_move", "ic_rotate", "ic_flip", "ic_store",
            "ic_undo", "btn_deco_ok", "btn_deco_cancel", "sel_frame",
            "frame_polaroid", "card_note", "ribbon_title", "ic_next",
            "bubble_speech", "bubble_thought", "panel_dialog", "nameplate"),
        new Job("ui_currency_affection.png", Icons, 4, 4, Kind.UI,
            "cur_sand", "cur_sand_pile", "cur_sand_bag", "cur_star",
            "heart_empty", "heart_half", "heart_full", "heart_up",
            "gauge_bg", "gauge_mid", "gauge_fill", "badge_level",
            "portrait_umong", "portrait_mongzi", "portrait_dam", "gift_box"),
        new Job("ui_status_reward_settings.png", Icons, 4, 4, Kind.UI,
            "emo_happy", "emo_sad", "emo_angry", "act_sleep",
            "act_music", "act_tea", "act_read", "act_walk",
            "reward_chest", "ic_clock", "ic_calendar", "fx_sparkle",
            "ic_sound_on", "ic_sound_off", "toggle_on", "slider"),
        new Job("ui_badges.png", Icons, 3, 1, Kind.UI, "badge_umong", "badge_mongzi", "badge_dam"),
    };

    public static string All()
    {
        foreach (var d in new[] { Furn, Wall, Env, Icons }) Directory.CreateDirectory(d);
        var log = new StringBuilder();
        var written = new List<(string path, Kind kind, string name, int w, int h)>();

        foreach (var job in Jobs)
        {
            var tex = Load(job.file);
            int W = tex.width, H = tex.height;
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);

            // 4-연결 라벨링 (알파 > 128)
            var label = new int[W * H];
            var areas = new List<int> { 0 };
            var boxes = new List<RectInt> { default };
            var stack = new Stack<int>();
            for (int i = 0; i < px.Length; i++)
            {
                if (label[i] != 0 || px[i].a <= 128) continue;
                int id = areas.Count, area = 0, x0 = W, y0 = H, x1 = -1, y1 = -1;
                label[i] = id; stack.Push(i);
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); area++;
                    int x = p % W, y = p / W;
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    if (x > 0) Visit(p - 1); if (x < W - 1) Visit(p + 1);
                    if (y > 0) Visit(p - W); if (y < H - 1) Visit(p + W);
                }
                areas.Add(area); boxes.Add(new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
                void Visit(int q) { if (label[q] == 0 && px[q].a > 128) { label[q] = id; stack.Push(q); } }
            }

            // 칸 배정 (텍스처는 아래→위 좌표. 칸 번호는 위 왼쪽부터 읽는 순서)
            float cw = (float)W / job.cols, ch = (float)H / job.rows;
            var cellOf = new int[areas.Count];
            var cellComps = new List<int>[job.cols * job.rows];
            for (int c = 0; c < cellComps.Length; c++) cellComps[c] = new List<int>();
            for (int id = 1; id < areas.Count; id++)
            {
                cellOf[id] = -1;
                if (areas[id] < MinArea) continue;
                var b = boxes[id];
                int col = Mathf.Clamp((int)(b.center.x / cw), 0, job.cols - 1);
                int rowFromTop = Mathf.Clamp(job.rows - 1 - (int)(b.center.y / ch), 0, job.rows - 1);
                int cell = rowFromTop * job.cols + col;
                cellOf[id] = cell; cellComps[cell].Add(id);
            }

            int dropped = 0; for (int id = 1; id < areas.Count; id++) if (areas[id] < MinArea) dropped++;
            log.AppendLine($"{job.file}: {areas.Count - 1} blobs, {dropped} specks dropped");
            for (int cell = 0; cell < job.names.Length; cell++)
            {
                var comps = cellComps[cell];
                if (comps.Count == 0) { log.AppendLine($"  !! {job.file} cell {cell} ({job.names[cell]}) empty"); continue; }
                int bx0 = W, by0 = H, bx1 = -1, by1 = -1;
                foreach (var id in comps)
                {
                    var b = boxes[id];
                    bx0 = Mathf.Min(bx0, b.xMin); by0 = Mathf.Min(by0, b.yMin);
                    bx1 = Mathf.Max(bx1, b.xMax - 1); by1 = Mathf.Max(by1, b.yMax - 1);
                }
                bx0 = Mathf.Max(0, bx0 - Pad); by0 = Mathf.Max(0, by0 - Pad);
                bx1 = Mathf.Min(W - 1, bx1 + Pad); by1 = Mathf.Min(H - 1, by1 + Pad);
                int ow = bx1 - bx0 + 1, oh = by1 - by0 + 1;
                var outPx = new Color32[ow * oh];
                const int R = 3;
                for (int y = 0; y < oh; y++)
                    for (int x = 0; x < ow; x++)
                    {
                        int sx = bx0 + x, sy = by0 + y;
                        var c = px[sy * W + sx];
                        if (c.a == 0) continue;
                        bool keep = false;
                        for (int dy = -R; dy <= R && !keep; dy++)
                            for (int dx = -R; dx <= R; dx++)
                            {
                                int qx = sx + dx, qy = sy + dy;
                                if (qx < 0 || qy < 0 || qx >= W || qy >= H) continue;
                                int l = label[qy * W + qx];
                                if (l != 0 && cellOf[l] == cell) { keep = true; break; }
                            }
                        if (keep) outPx[y * ow + x] = c;
                    }
                var o = new Texture2D(ow, oh, TextureFormat.RGBA32, false);
                o.SetPixels32(outPx); o.Apply();
                string path = $"{job.dir}/{job.names[cell]}.png";
                File.WriteAllBytes(path, o.EncodeToPNG());
                Object.DestroyImmediate(o);
                written.Add((path, job.kind, job.names[cell], ow, oh));
                log.AppendLine($"  {job.names[cell]}: {ow}x{oh} ({comps.Count} parts)");
            }
        }

        // 벽지·바닥 타일 (불투명). 각 정사각형 안쪽을 잘라 반복 타일로 쓴다
        var tiles = new List<string>();
        tiles.AddRange(CropTiles("env_wallpapers.png", "wall", new[] { "cream", "mint_dot", "pink_stripe", "yellow_flower", "blue_check", "lilac_star" },
            new[] { 43, 541, 1038 }, new[] { 42, 532 }, 452, 12));
        tiles.AddRange(CropTiles("env_floors.png", "floor", new[] { "wood_light", "wood_pink", "wood_dark", "tile_pink", "tile_mint", "tatami" },
            new[] { 38, 539, 1040 }, new[] { 38, 535 }, 458, 12));

        // 방 배경 941x1672 → 7.2 x 12.8 유닛 (카메라 Ortho 6.4)
        string room = $"{Env}/room_cream.png";
        File.Copy(Path.Combine(Src, "env_room_cream.png"), room, true);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var w in written)
            {
                if (w.kind == Kind.Furniture)
                {
                    var pivot = new Vector2(0.5f, (float)Pad / w.h);   // 모두 아래 가운데 (점유 칸의 아래 가장자리)
                    float ppu = WorldWidth.TryGetValue(w.name, out var ww) ? (w.w - 2 * Pad) / ww : FurniturePPU;
                    Import(w.path, ppu, pivot, true);
                }
                else Import(w.path, 100f, new Vector2(0.5f, 0.5f), true);
            }
            foreach (var t in tiles) Import(t, 200f, new Vector2(0.5f, 0.5f), false, TextureWrapMode.Repeat);
            Import(room, 941f / 7.2f, new Vector2(0.5f, 0.5f), false);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return log.ToString() + $"tiles: {tiles.Count}, room: {room}";
    }

    static List<string> CropTiles(string file, string prefix, string[] names, int[] xs, int[] ysFromTop, int size, int inset)
    {
        var tex = Load(file);
        var res = new List<string>();
        int n = 0;
        foreach (var yt in ysFromTop)
            foreach (var x in xs)
            {
                int s = size - inset * 2;
                int y = tex.height - (yt + inset) - s;   // 아래→위 좌표로
                var o = new Texture2D(s, s, TextureFormat.RGBA32, false);
                o.SetPixels(tex.GetPixels(x + inset, y, s, s)); o.Apply();
                string path = $"{Env}/{prefix}_{names[n++]}.png";
                File.WriteAllBytes(path, o.EncodeToPNG());
                Object.DestroyImmediate(o);
                res.Add(path);
            }
        Object.DestroyImmediate(tex);
        return res;
    }

    static Texture2D Load(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(Path.Combine(Src, file)));
        return t;
    }

    static void Import(string path, float ppu, Vector2 pivot, bool mips, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.mipmapEnabled = mips;
        imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        imp.mipMapsPreserveCoverage = mips;
        imp.alphaTestReferenceValue = 0.5f;
        imp.alphaIsTransparency = true;
        imp.filterMode = FilterMode.Trilinear;
        imp.wrapMode = wrap;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.maxTextureSize = 2048;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = wrap == TextureWrapMode.Repeat ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
    }
}
