// 효과음 가져오기 설정: Resources/SFX의 WAV 75개.
// 짧은 소리는 메모리에 풀어 두고(ADPCM, 지연 없음), 8초짜리 record_loop만 Vorbis로 압축해 재생하며 푼다.
// Run: unity command script run --file AgentScripts/ImportSfx.cs --entry ImportSfx.All
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ImportSfx
{
    const string Dir = "Assets/_Project/Resources/SFX";

    public static string All()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var paths = Directory.GetFiles(Dir, "*.wav").Select(p => p.Replace('\\', '/')).ToArray();
        int n = 0;
        foreach (var p in paths)
        {
            var imp = (AudioImporter)AssetImporter.GetAtPath(p);
            if (imp == null) continue;
            bool loop = Path.GetFileNameWithoutExtension(p).EndsWith("_loop");
            imp.forceToMono = true;
            imp.loadInBackground = false;
            var s = imp.defaultSampleSettings;
            s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = 0.7f;
            s.preloadAudioData = true;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
            n++;
        }
        var clips = Resources.LoadAll<AudioClip>("SFX");
        return $"imported={n} loaded={clips.Length} total={clips.Sum(c => c.length):0.0}s";
    }
}
