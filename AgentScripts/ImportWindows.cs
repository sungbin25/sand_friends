// 창문 5종(틀 + 시간대별 유리 너머 풍경 5장)과 시간대 풍경 5장을 가져온다. 원본: ArtSource/Windows/
//  - 창문 그림은 모두 1024x1024 같은 캔버스에 맞춰 그려져 있다. 투명한 테두리는 잘라 내되,
//    피벗을 캔버스 가운데에 두어 틀과 유리가 같은 자리에 그대로 겹치게 한다.
//  - 결과: Art/Environment/Windows/<창문id>_frame.png, <창문id>_glass_<0..4>.png, view_<0..4>.png
// Run: unity command script run --file AgentScripts/ImportWindows.cs --entry ImportWindows.All --timeout 300
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ImportWindows
{
    const string Src = "ArtSource/Windows";
    public const string Out = "Assets/_Project/Art/Environment/Windows";
    const int Pad = 4;
    /// <summary>캔버스 1024px = 2유닛 (기존 창문보다 조금 크게)</summary>
    public const float WindowPPU = 512f;

    /// <summary>(원본 폴더, 창문 id). 첫 번째가 기본 창문.</summary>
    public static readonly (string folder, string id)[] Windows =
    {
        ("WindowLayers", "win_square"),
        ("01_Apricot_Arch", "win_apricot_arch"),
        ("02_Sage_Casement", "win_sage_casement"),
        ("03_Starlit_Gable", "win_starlit_gable"),
        ("04_Blue_Porthole", "win_blue_porthole"),
    };

    static readonly string[] Phases = { "01_Dawn", "02_Morning", "03_Midday", "04_Evening", "05_Night" };

    public static string All()
    {
        Directory.CreateDirectory(Out);
        var log = new StringBuilder();
        var sprites = new List<(string path, Vector2 pivot)>();
        foreach (var (folder, id) in Windows)
        {
            sprites.Add(Crop(Path.Combine(Src, folder, "Window_Frame.png"), $"{Out}/{id}_frame.png", log));
            for (int p = 0; p < Phases.Length; p++)
                sprites.Add(Crop(Path.Combine(Src, folder, Phases[p] + "_WindowLayer.png"), $"{Out}/{id}_glass_{p}.png", log));
        }
        var views = new List<string>();
        for (int p = 0; p < Phases.Length; p++)
        {
            string path = $"{Out}/view_{p}.png";
            File.Copy(Path.Combine(Src, "Views", Phases[p] + ".png"), path, true);
            views.Add(path);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var (path, pivot) in sprites) Import(path, WindowPPU, pivot, 1024);
            foreach (var v in views) Import(v, 100f, new Vector2(0.5f, 0.5f), 256);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return log.ToString() + $"views: {views.Count}";
    }

    /// <summary>알파 경계로 잘라 저장. 피벗 = 원래 캔버스 가운데.</summary>
    static (string, Vector2) Crop(string src, string dst, StringBuilder log)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(src));
        int w = tex.width, h = tex.height;
        var px = tex.GetPixels32();
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 8) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        x0 = Mathf.Max(0, x0 - Pad); y0 = Mathf.Max(0, y0 - Pad); x1 = Mathf.Min(w - 1, x1 + Pad); y1 = Mathf.Min(h - 1, y1 + Pad);
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
        var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
        o.SetPixels(tex.GetPixels(x0, y0, cw, ch));
        o.Apply();
        File.WriteAllBytes(dst, o.EncodeToPNG());
        var pivot = new Vector2((w * 0.5f - x0) / cw, (h * 0.5f - y0) / ch);
        Object.DestroyImmediate(o); Object.DestroyImmediate(tex);
        log.AppendLine($"{Path.GetFileName(dst)}: {cw}x{ch} pivot {pivot.x:0.000},{pivot.y:0.000}");
        return (dst, pivot);
    }

    static void Import(string path, float ppu, Vector2 pivot, int maxSize)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.mipmapEnabled = true;
        imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        imp.alphaIsTransparency = true;
        imp.filterMode = FilterMode.Trilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.maxTextureSize = maxSize;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.Tight;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
    }
}
