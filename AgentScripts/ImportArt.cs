using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 새 그림 가져오기: 투명 여백을 잘라 프로젝트에 넣고 크기·피벗을 맞춘다.
/// Poses: 이벤트 포즈 16장 (캐릭터마다 '이야기하기'를 서 있는 키에 맞추고, 같은 캐릭터의 다른 새 포즈도 같은 배율 → 앉은 포즈는 그만큼 낮다). 피벗은 발.
/// WallLights: 벽 조명 6종 (키 0.85유닛). 피벗은 아래 가운데.
/// </summary>
public static class ImportArt
{
    const string Src = @"C:\Users\pc\Downloads\모래알 친구들";

    struct Crop { public Texture2D tex; public int w, h, bottomPad; }

    static Crop CropFile(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(file));
        var px = t.GetPixels32();
        int w = t.width, h = t.height, x0 = w, x1 = -1, y0 = h, y1 = -1;
        bool opaqueBg = px[0].a > 200;   // 흰 배경이면 흰색을 투명으로
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = px[y * w + x];
                if (opaqueBg && Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 245) { px[y * w + x] = new Color32(255, 255, 255, 0); continue; }
                if (c.a > 25) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            }
        const int pad = 4;
        int bx0 = Mathf.Max(0, x0 - pad), by0 = Mathf.Max(0, y0 - pad), bx1 = Mathf.Min(w - 1, x1 + pad), by1 = Mathf.Min(h - 1, y1 + pad);
        int cw = bx1 - bx0 + 1, ch = by1 - by0 + 1;
        var full = new Texture2D(w, h, TextureFormat.RGBA32, false); full.SetPixels32(px); full.Apply();
        var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
        o.SetPixels(full.GetPixels(bx0, by0, cw, ch)); o.Apply();
        return new Crop { tex = o, w = cw, h = ch, bottomPad = y0 - by0 };
    }

    static void Write(Crop c, string path, float ppu, Vector2 pivot, string settingsFrom)
    {
        File.WriteAllBytes(path, c.tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var refImp = AssetImporter.GetAtPath(settingsFrom) as TextureImporter;
        if (refImp) EditorUtility.CopySerialized(refImp, imp);   // 같은 압축·필터 설정
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.alphaIsTransparency = true;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.Tight;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
    }

    public static string Poses()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var (srcFolder, srcPrefix, folder, id, poses) in new[] {
            ("Umung", "Umung", "Umong", "umong", new[] { "talk", "clap", "look_out", "switch", "surprise" }),
            ("Mongji", "Mongji", "Mongzi", "mongzi", new[] { "talk", "dance", "lean_sleep", "look_out", "yawn", "switch" }),
            ("Dam", "Dam", "Dam", "dam", new[] { "talk", "comfort", "look_out", "stretch", "switch" }) })
        {
            string standPath = $"Assets/_Project/Art/Characters/{folder}/{(id == "mongzi" ? "mongzi_wink" : id + "_stand")}.png";   // 게임의 서기 포즈 (몽지는 윙크)
            var stand = AssetDatabase.LoadAssetAtPath<Sprite>(standPath);
            float standH = stand ? stand.bounds.size.y : 1.8f;
            float ppu = 0f;
            foreach (var pose in poses)   // 첫째(talk)로 배율을 정한다
            {
                var c = CropFile(Path.Combine(Src, srcFolder, $"{srcPrefix}_{pose}.png"));
                if (ppu <= 0f) ppu = c.h / standH;
                string path = $"Assets/_Project/Art/Characters/{folder}/{id}_{pose}.png";
                Write(c, path, ppu, new Vector2(0.5f, (float)c.bottomPad / c.h), standPath);
                sb.AppendLine($"{id}_{pose}: {c.w}x{c.h} ppu={ppu:F1} h={c.h / ppu:F2} (stand {standH:F2})");
            }
        }
        AssetDatabase.Refresh();
        return sb.ToString();
    }

    public static string WallLights()
    {
        var sb = new System.Text.StringBuilder();
        const float height = 0.85f;
        foreach (var (file, id) in new[] {
            ("Flower_Wall_Light", "wall_light_flower"), ("Leaf_Wall_Light", "wall_light_leaf"), ("Jam_Jar_Wall_Light", "wall_light_jam"),
            ("Teacup_Wall_Light", "wall_light_teacup"), ("Moon_Star_Wall_Light", "wall_light_moon"), ("Shell_Wall_Light", "wall_light_shell") })
        {
            var c = CropFile(Path.Combine(Src, file + ".png"));
            float ppu = c.h / height;
            string path = $"Assets/_Project/Art/Furniture/Wall/{id}.png";
            Write(c, path, ppu, new Vector2(0.5f, (float)c.bottomPad / c.h), "Assets/_Project/Art/Furniture/Wall/frame_flower.png");
            sb.AppendLine($"{id}: {c.w}x{c.h} ppu={ppu:F1} w={c.w / ppu:F2}");
        }
        AssetDatabase.Refresh();
        return sb.ToString();
    }
}
