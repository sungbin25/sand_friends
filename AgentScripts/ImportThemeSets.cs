// 가구 세트(테마) 6종의 그림을 가져온다. 원본은 ArtSource/Themes/<번호_테마>/ (512x512 PNG).
//  - 가구: 알파 경계로 잘라 Art/Furniture/Themes/<id>.png. 피벗 = 아래 가운데, PPU = 그림 폭 ÷ 월드 폭(유닛)
//  - 벽지·바닥: 그대로 Art/Environment/<wall_|floor_><테마>.png (반복 타일)
// 다시 돌려도 같은 결과로 덮어쓴다. 가구 데이터·세트는 BuildPrototype이 만든다.
// Run: unity command script run --file AgentScripts/ImportThemeSets.cs --entry ImportThemeSets.All --timeout 300
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ImportThemeSets
{
    const string Src = "ArtSource/Themes";
    const string Furn = "Assets/_Project/Art/Furniture/Themes";
    const string Env = "Assets/_Project/Art/Environment";
    const int Pad = 6;
    // 벽지·바닥 512px 타일을 2.13유닛으로 (기존 타일 428px ÷ 200과 같은 무늬 크기)
    const float TilePPU = 240f;

    /// <summary>(폴더, 원본 이름, 스프라이트 id, 월드 폭). 폭 기준: 친구 키 ≈ 1.4~1.7, 방 폭 7.2 (SliceAtlases.WorldWidth와 같은 눈금).</summary>
    public static readonly (string folder, string file, string id, float width)[] Furniture =
    {
        ("01_Cottage", "Two_Seat_Sofa", "cottage_sofa", 2.2f),
        ("01_Cottage", "Rocking_Chair", "cottage_rocking_chair", 1.2f),
        ("01_Cottage", "Flower_Rug", "cottage_rug", 2.2f),
        ("01_Cottage", "Round_Table", "cottage_table", 1.5f),
        ("01_Cottage", "Frill_Lamp", "cottage_lamp", 0.85f),

        ("02_Book_Nook", "Low_Bookshelf", "nook_bookshelf", 1.45f),
        ("02_Book_Nook", "Reading_Chair", "nook_reading_chair", 1.3f),
        ("02_Book_Nook", "Leaf_Lamp", "nook_leaf_lamp", 1.0f),
        ("02_Book_Nook", "Book_Stack", "nook_book_stack", 0.8f),
        ("02_Book_Nook", "Side_Table", "nook_side_table", 0.8f),

        ("03_Jam_Kitchen", "Rounded_Fridge", "jam_fridge", 1.1f),
        ("03_Jam_Kitchen", "Sink_Unit", "jam_sink", 1.35f),
        ("03_Jam_Kitchen", "Small_Oven", "jam_oven", 1.25f),
        ("03_Jam_Kitchen", "Dining_Table", "jam_table", 2.0f),
        ("03_Jam_Kitchen", "Jam_Shelf", "jam_shelf", 1.5f),

        ("04_Apricot_Tearoom", "Low_Tea_Table", "tea_low_table", 1.5f),
        ("04_Apricot_Tearoom", "Floor_Cushion", "tea_cushion", 0.95f),
        ("04_Apricot_Tearoom", "Tea_Service", "tea_service", 1.0f),
        ("04_Apricot_Tearoom", "Tea_Cabinet", "tea_cabinet", 1.3f),
        ("04_Apricot_Tearoom", "Lace_Rug", "tea_rug", 2.2f),

        ("05_Starlit_Music", "Upright_Piano", "star_piano", 1.9f),
        ("05_Starlit_Music", "Record_Player", "star_record_player", 1.0f),
        ("05_Starlit_Music", "Moon_Floor_Lamp", "star_moon_lamp", 0.65f),
        ("05_Starlit_Music", "Tambourine_Stand", "star_tambourine", 0.95f),
        ("05_Starlit_Music", "Round_Star_Rug", "star_rug", 2.1f),

        ("06_Seaside", "Wave_Back_Bench", "sea_bench", 1.9f),
        ("06_Seaside", "Shell_Table", "sea_shell_table", 1.5f),
        ("06_Seaside", "Lighthouse_Lamp", "sea_lighthouse", 0.8f),
        ("06_Seaside", "Bottle_Shelf", "sea_bottle_shelf", 1.5f),
        ("06_Seaside", "Ripple_Rug", "sea_rug", 2.2f),
    };

    /// <summary>(폴더, 테마 id). 벽지 = wall_&lt;id&gt;, 바닥 = floor_&lt;id&gt;.</summary>
    public static readonly (string folder, string id)[] Rooms =
    {
        ("01_Cottage", "cottage"), ("02_Book_Nook", "nook"), ("03_Jam_Kitchen", "jam"),
        ("04_Apricot_Tearoom", "tearoom"), ("05_Starlit_Music", "starlit"), ("06_Seaside", "seaside"),
    };

    public static string All()
    {
        Directory.CreateDirectory(Furn);
        var log = new StringBuilder();
        var furn = new List<(string path, float ppu, Vector2 pivot)>();
        foreach (var (folder, file, id, width) in Furniture)
        {
            var tex = Load(Path.Combine(Src, folder, file + ".png"));
            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 20) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            // 아래쪽은 알파 경계 그대로 (피벗을 바닥선에), 나머지는 Pad만큼 여유
            int bx0 = Mathf.Max(0, x0 - Pad), bx1 = Mathf.Min(w - 1, x1 + Pad);
            int by0 = Mathf.Max(0, y0 - Pad), by1 = Mathf.Min(h - 1, y1 + Pad);
            int cw = bx1 - bx0 + 1, ch = by1 - by0 + 1;
            var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            o.SetPixels32(Crop(px, w, bx0, by0, cw, ch));
            o.Apply();
            string path = $"{Furn}/{id}.png";
            File.WriteAllBytes(path, o.EncodeToPNG());
            Object.DestroyImmediate(o); Object.DestroyImmediate(tex);
            float ppu = (x1 - x0 + 1) / width;
            var pivot = new Vector2(((x0 + x1 + 1) * 0.5f - bx0) / cw, (float)(y0 - by0) / ch);
            furn.Add((path, ppu, pivot));
            log.AppendLine($"{id}: {cw}x{ch} ppu {ppu:0.0} → {width:0.00}x{(y1 - y0 + 1) / ppu:0.00}u");
        }

        var tiles = new List<string>();
        foreach (var (folder, id) in Rooms)
        {
            foreach (var (srcName, prefix) in new[] { ("Wallpaper", "wall"), ("Floor", "floor") })
            {
                string path = $"{Env}/{prefix}_{id}.png";
                File.Copy(Path.Combine(Src, folder, srcName + ".png"), path, true);
                tiles.Add(path);
            }
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var f in furn) Import(f.path, f.ppu, f.pivot, true, TextureWrapMode.Clamp);
            foreach (var t in tiles) Import(t, TilePPU, new Vector2(0.5f, 0.5f), false, TextureWrapMode.Repeat);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return log.ToString() + $"tiles: {tiles.Count}";
    }

    static Color32[] Crop(Color32[] px, int w, int x0, int y0, int cw, int ch)
    {
        var r = new Color32[cw * ch];
        for (int y = 0; y < ch; y++)
            for (int x = 0; x < cw; x++)
                r[y * cw + x] = px[(y0 + y) * w + x0 + x];
        return r;
    }

    static Texture2D Load(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(file));
        return t;
    }

    static void Import(string path, float ppu, Vector2 pivot, bool mips, TextureWrapMode wrap)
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
