using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>잡혔을 때 포즈 3장: 투명 여백을 잘라 캐릭터 폴더에 넣고, 서 있는 키에 맞춰 크기를 맞춘다. 피벗은 위 가운데(손에 매달림).</summary>
public static class ImportHeld
{
    public static string All()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var (src, folder, id, stand) in new[] {
            ("dam", "Dam", "dam_held", "dam_stand"),
            ("mongzi", "Mongzi", "mongzi_held", "mongzi_stand"),
            ("umong", "Umong", "umong_held", "umong_stand") })
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes($"Temp/HeldSrc/{src}.png"));
            var px = t.GetPixels32();
            int w = t.width, h = t.height, x0 = w, x1 = -1, y0 = h, y1 = -1;
            bool opaqueBg = px[0].a > 200;   // 흰 배경이면 흰색을 투명으로
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[y * w + x];
                    if (opaqueBg)
                    {
                        int minC = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        if (minC > 245) { px[y * w + x] = new Color32(255, 255, 255, 0); continue; }
                    }
                    if (c.a > 25) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                }
            const int pad = 4;
            x0 = Mathf.Max(0, x0 - pad); y0 = Mathf.Max(0, y0 - pad); x1 = Mathf.Min(w - 1, x1 + pad); y1 = Mathf.Min(h - 1, y1 + pad);
            int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
            var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            var full = new Texture2D(w, h, TextureFormat.RGBA32, false); full.SetPixels32(px); full.Apply();
            o.SetPixels(full.GetPixels(x0, y0, cw, ch)); o.Apply();
            string path = $"Assets/_Project/Art/Characters/{folder}/{id}.png";
            File.WriteAllBytes(path, o.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            // 서 있는 포즈 키의 1.08배 (다리가 늘어져서 조금 길다)
            var standSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/Characters/{folder}/{stand}.png");
            float standH = standSprite ? standSprite.bounds.size.y : 1.8f;
            float ppu = ch / (standH * 1.08f);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var standImp = standSprite ? (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(standSprite)) : null;
            if (standImp) EditorUtility.CopySerialized(standImp, imp);   // 같은 압축·필터 설정
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.alphaIsTransparency = true;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = new Vector2(0.5f, 0.97f);   // 머리 위를 집는다
            s.spriteMeshType = SpriteMeshType.Tight;
            imp.SetTextureSettings(s);
            imp.SaveAndReimport();
            sb.AppendLine($"{id}: bg={(opaqueBg ? "white" : "alpha")} crop {cw}x{ch} ppu={ppu:F1} standH={standH:F2}");
        }
        return sb.ToString();
    }
}
