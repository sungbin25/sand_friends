// Phase 0: splits the 4x2 character pose sheets in ArtSource/Sheets into one PNG per pose,
// trimmed to the character, with the sprite pivot set to the centre of the feet.
// Run: unity command script run --file AgentScripts/SliceSprites.cs --entry SliceSprites.All
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class SliceSprites
{
    const string SheetDir = "ArtSource/Sheets";
    const string OutRoot = "Assets/_Project/Art/Characters";
    const int AlphaCut = 24;      // pixels above this count as "solid" for labelling
    const int MinSpeck = 40;      // components smaller than this are dropped
    const int Pad = 4;
    public const float PixelsPerUnit = 200f;

    // sheet file -> (character folder, 8 pose names in reading order: top row L->R, bottom row L->R)
    static readonly (string sheet, string chr, string[] poses)[] Sheets =
    {
        ("umong_daily_a.png",   "Umong",  new[]{"walk","tea","sweep","water","sleep","teddy","gift","nervous"}),
        ("umong_daily_b.png",   "Umong",  new[]{"snack","tea_b","sit","sweep_b","water_b","gift_shy","doll_sit","stand"}),
        ("umong_emotion_a.png", "Umong",  new[]{"worry","happy","cry","embarrassed","walk_b","sit_b","sleep_b","read"}),
        ("umong_mixed_b.png",   "Umong",  new[]{"cushion","cry_b","excited","sulk","flower","cheer","hide_book","meditate"}),
        ("mongzi_emotion_a.png","Mongzi", new[]{"wink","laugh","angry","worry","walk","sit","sleep","jump"}),
        ("mongzi_daily_a.png",  "Mongzi", new[]{"snack","tea","sit_b","sweep","water","gift","ball","greet"}),
        ("mongzi_daily_b.png",  "Mongzi", new[]{"cookie","tea_b","sit_c","sweep_b","water_b","gift_b","doll","flustered"}),
        ("mongzi_emotion_b.png","Mongzi", new[]{"grumpy","excited","angry_b","giggle","stomp","big_laugh","flower","sulk"}),
        ("dam_emotion_a.png",   "Dam",    new[]{"stand","happy","excited","sad","walk","calm","sleep_b","music_wave"}),
        ("dam_daily_a.png",     "Dam",    new[]{"snack","tea","sit","dust","water","gift","listen","greet"}),
        ("dam_mixed_b.png",     "Dam",    new[]{"walk_b","sing","sleep","worry","surprise","proud","sit_b","tambourine"}),
    };

    public static string All()
    {
        var report = new StringBuilder();
        var pivots = new Dictionary<string, Vector2>();
        foreach (var (sheet, chr, poses) in Sheets)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(Path.Combine(SheetDir, sheet)));
            var px = tex.GetPixels32();
            int W = tex.width, H = tex.height;
            Directory.CreateDirectory(Path.Combine(OutRoot, chr));
            for (int i = 0; i < 8; i++)
            {
                int col = i % 4, row = i / 4;           // row 0 = top of the image
                int x0 = Mathf.RoundToInt(col * W / 4f), x1 = Mathf.RoundToInt((col + 1) * W / 4f);
                int yTop = H - Mathf.RoundToInt(row * H / 2f), yBot = H - Mathf.RoundToInt((row + 1) * H / 2f);
                string path = $"{OutRoot}/{chr}/{chr.ToLowerInvariant()}_{poses[i]}.png";
                var (png, pivot, size) = Cut(px, W, x0, yBot, x1 - x0, yTop - yBot);
                File.WriteAllBytes(path, png);
                pivots[path] = pivot;
                report.AppendLine($"{path} {size.x}x{size.y} pivot=({pivot.x:F2},{pivot.y:F2})");
            }
            Object.DestroyImmediate(tex);
        }

        AssetDatabase.Refresh();
        foreach (var kv in pivots)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(kv.Key);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PixelsPerUnit;
            // 화면에서 크게 축소되어 그려지므로 밉맵 + 트라이리니어 + 고품질 압축 (계단 현상·블록 노이즈 방지)
            imp.mipmapEnabled = true;
            imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            imp.mipMapsPreserveCoverage = true;
            imp.alphaTestReferenceValue = 0.5f;
            imp.alphaIsTransparency = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = kv.Value;
            s.spriteMeshType = SpriteMeshType.Tight;
            imp.SetTextureSettings(s);
            imp.SaveAndReimport();
        }
        return report.ToString();
    }

    // Cuts one cell: keeps the largest blob plus any blob that does not touch the cell edge
    // (effects like Zzz, notes, held props), trims, and returns the feet-centre pivot (0..1).
    static (byte[] png, Vector2 pivot, Vector2Int size) Cut(Color32[] src, int W, int cx, int cy, int cw, int ch)
    {
        var label = new int[cw * ch];
        var sizes = new List<int> { 0 };
        var touches = new List<bool> { false };
        var stack = new Stack<int>();
        for (int i = 0; i < label.Length; i++)
        {
            if (label[i] != 0 || src[(cy + i / cw) * W + cx + i % cw].a <= AlphaCut) continue;
            int id = sizes.Count, count = 0; bool edge = false;
            label[i] = id; stack.Push(i);
            while (stack.Count > 0)
            {
                int p = stack.Pop(); count++;
                int x = p % cw, y = p / cw;
                if (x == 0 || y == 0 || x == cw - 1 || y == ch - 1) edge = true;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= cw || ny >= ch) continue;
                    int q = ny * cw + nx;
                    if (label[q] != 0 || src[(cy + ny) * W + cx + nx].a <= AlphaCut) continue;
                    label[q] = id; stack.Push(q);
                }
            }
            sizes.Add(count); touches.Add(edge);
        }
        int main = 1;
        for (int k = 2; k < sizes.Count; k++) if (sizes[k] > sizes[main]) main = k;
        var keep = new bool[sizes.Count];
        for (int k = 1; k < sizes.Count; k++) keep[k] = k == main || (!touches[k] && sizes[k] >= MinSpeck);

        // kept mask dilated by 2px so the soft anti-aliased edge comes along
        var mask = new bool[cw * ch];
        for (int i = 0; i < label.Length; i++)
        {
            if (!keep[label[i]]) continue;
            int x = i % cw, y = i / cw;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < cw && ny < ch) mask[ny * cw + nx] = true;
            }
        }
        int minX = cw, minY = ch, maxX = -1, maxY = -1;
        for (int i = 0; i < mask.Length; i++)
        {
            if (!mask[i] || src[(cy + i / cw) * W + cx + i % cw].a == 0) continue;
            int x = i % cw, y = i / cw;
            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
        }
        // feet: lowest row of the main blob, centred on its pixels in the bottom 8% of its height
        int mMinY = ch, mMaxY = -1;
        for (int i = 0; i < label.Length; i++) if (label[i] == main) { int y = i / cw; mMinY = Mathf.Min(mMinY, y); mMaxY = Mathf.Max(mMaxY, y); }
        int band = mMinY + Mathf.Max(3, Mathf.RoundToInt((mMaxY - mMinY) * 0.08f));
        long sx = 0, n = 0;
        for (int i = 0; i < label.Length; i++) if (label[i] == main && i / cw <= band) { sx += i % cw; n++; }
        float feetX = n > 0 ? sx / (float)n : (minX + maxX) / 2f;

        int ox = minX - Pad, oy = minY - Pad, ow = maxX - minX + 1 + Pad * 2, oh = maxY - minY + 1 + Pad * 2;
        var outPx = new Color32[ow * oh];
        for (int y = 0; y < oh; y++)
        for (int x = 0; x < ow; x++)
        {
            int lx = ox + x, ly = oy + y;
            if (lx < 0 || ly < 0 || lx >= cw || ly >= ch || !mask[ly * cw + lx]) continue;
            outPx[y * ow + x] = src[(cy + ly) * W + cx + lx];
        }
        var t = new Texture2D(ow, oh, TextureFormat.RGBA32, false);
        t.SetPixels32(outPx); t.Apply();
        var png = t.EncodeToPNG();
        Object.DestroyImmediate(t);
        var pivot = new Vector2((feetX - ox) / ow, (mMinY - oy) / (float)oh);
        return (png, pivot, new Vector2Int(ow, oh));
    }
}
