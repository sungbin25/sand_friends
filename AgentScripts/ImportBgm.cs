// 배경음 가져오기 설정: Resources/BGM의 곡 (스테레오 유지, 재생하며 풀기, Vorbis).
// Run: unity command script run --file AgentScripts/ImportBgm.cs --entry ImportBgm.All
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ImportBgm
{
    const string Dir = "Assets/_Project/Resources/BGM";

    public static string All()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var paths = Directory.GetFiles(Dir).Where(p => p.EndsWith(".mp3") || p.EndsWith(".wav") || p.EndsWith(".ogg")).Select(p => p.Replace(Path.DirectorySeparatorChar, '/')).ToArray();
        foreach (var p in paths)
        {
            var imp = (AudioImporter)AssetImporter.GetAtPath(p);
            imp.forceToMono = false;
            imp.loadInBackground = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.preloadAudioData = false;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
        return string.Join("\n", paths.Select(p => { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p); return $"{Path.GetFileName(p)} {c.length:0.0}s ch={c.channels} {c.loadType}"; }));
    }
}
