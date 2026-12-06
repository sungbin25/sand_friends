// '오늘의 부탁' 초상화: 지금 캐릭터 그림에서 얼굴 부분을 잘라 동그란 액자(바탕색 + 진초록 테두리)에 넣는다.
// Run: unity command script run --file AgentScripts/MakePortraits.cs --entry MakePortraits.All
// 원본: Art/Characters/<이름>/<포즈>.png  → 결과: UI/Icons/portrait_<id>.png (512x512)
using System.IO;
using UnityEditor;
using UnityEngine;

public static class MakePortraits
{
    const int Size = 512;
    const float Ring = 20f;                                 // 테두리 두께 (px)
    static readonly Color RingColor = new Color32(0x2C, 0x3A, 0x2B, 0xFF);

    // id, 원본, 얼굴 정사각형(원본 픽셀, 위-왼쪽 기준: 가운데 x, 가운데 y, 한 변), 바탕색
    static readonly (string id, string src, float cx, float cy, float side, Color bg)[] Items =
    {
        ("umong",  "Assets/_Project/Art/Characters/Umong/umong_worry.png",  205f, 110f, 310f, new Color32(0xCB, 0xE5, 0xCD, 0xFF)),
        ("mongzi", "Assets/_Project/Art/Characters/Mongzi/mongzi_wink.png", 128f, 122f, 300f, new Color32(0xF8, 0xAE, 0xC2, 0xFF)),
        ("dam",    "Assets/_Project/Art/Characters/Dam/dam_stand.png",      160f, 118f, 320f, new Color32(0xF8, 0xEE, 0xDF, 0xFF)),
    };

    public static string All()
    {
        var log = new System.Text.StringBuilder();
        foreach (var it in Items)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(it.src));
            int w = src.width, h = src.height;
            var outTex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var px = new Color[Size * Size];
            float c = Size * 0.5f, rOut = Size * 0.5f - 2f, rIn = rOut - Ring;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                    // 액자 안: 바탕 위에 캐릭터
                    // 출력 (x, y)는 아래-왼쪽 기준 → 원본 위-왼쪽 기준 좌표로
                    float sx = it.cx + ((x + 0.5f) / Size - 0.5f) * it.side;
                    float syTop = it.cy + (0.5f - (y + 0.5f) / Size) * it.side;
                    Color ch = Color.clear;
                    if (sx >= 0 && sx < w && syTop >= 0 && syTop < h)
                        ch = src.GetPixelBilinear(sx / w, 1f - syTop / h);
                    Color inner = Color.Lerp(it.bg, new Color(ch.r, ch.g, ch.b, 1f), ch.a);
                    float tIn = Mathf.Clamp01(rIn + 0.5f - d);          // 1 = 테두리 안쪽
                    Color col = Color.Lerp(RingColor, inner, tIn);
                    col.a = Mathf.Clamp01(rOut + 0.5f - d);             // 바깥 가장자리 부드럽게
                    px[y * Size + x] = col;
                }
            outTex.SetPixels(px);
            string dst = $"Assets/_Project/UI/Icons/portrait_{it.id}.png";
            File.WriteAllBytes(dst, outTex.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(outTex);
            log.AppendLine($"{it.id}: {Path.GetFileName(it.src)} {w}x{h} → {dst}");
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return log.ToString();
    }
}
