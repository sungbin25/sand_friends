// 플레이 빌드. 아이콘·앱 id·장면 목록을 맞춘 뒤 빌드한다.
// Run: unity command script run --file AgentScripts/BuildPlayer.cs --entry BuildPlayer.Android --timeout 3600
//      (설정만: --entry BuildPlayer.Configure)
//      웹: --entry BuildPlayer.Web  → Builds/Web/ (index.html, 정적 호스팅에 그대로 올리면 된다)
// 결과: Builds/Android/SandFriends.apk (Builds/는 .gitignore에 있음). 릴리스 키가 있으면 그 키로 서명 (아래 릴리스 서명)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildPlayer
{
    const string Icon = "Assets/_Project/Art/Icon/app_icon.png";
    const string AndroidId = "com.sandfriends.game";
    static readonly string[] Scenes = { "Assets/_Project/Scenes/Title.unity", "Assets/_Project/Scenes/Home.unity" };

    public static string Configure()
    {
        // 앱 아이콘 (1024x1024 원본, 압축 없이)
        var imp = (TextureImporter)AssetImporter.GetAtPath(Icon);
        imp.textureType = TextureImporterType.Default;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.maxTextureSize = 1024;
        imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any);

        // 안드로이드 적응형 아이콘: 배경 = 아이콘 바탕색, 전경 = 아이콘을 안전 영역(가운데 66%)에 맞춰 줄인 것
        var (bg, fg) = AdaptiveLayers(tex);
        var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
        foreach (var i in adaptive) { i.SetTexture(bg, 0); i.SetTexture(fg, 1); }
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, adaptive);

        // 앱 id (한글 제품명은 id로 쓸 수 없어 기본값이 'com.DefaultCompany.'로 비어 있었다)
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidId);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        EditorUserBuildSettings.buildAppBundle = false;   // 바로 설치할 수 있는 APK

        // 장면: 타이틀 → 홈 (빈 SampleScene은 뺀다)
        EditorBuildSettings.scenes = Scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
        AssetDatabase.SaveAssets();
        return $"icon={tex.width}x{tex.height} id={AndroidId} scenes={string.Join(",", Scenes.Select(Path.GetFileNameWithoutExtension))}";
    }

    const string IconBg = "Assets/_Project/Art/Icon/app_icon_bg.png";
    const string IconFg = "Assets/_Project/Art/Icon/app_icon_fg.png";
    const float SafeZone = 0.66f;

    static (Texture2D bg, Texture2D fg) AdaptiveLayers(Texture2D icon)
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        src.LoadImage(File.ReadAllBytes(Icon));
        int n = src.width;
        // 바탕색 = 네 모서리 평균
        Color corner = (src.GetPixel(8, 8) + src.GetPixel(n - 9, 8) + src.GetPixel(8, n - 9) + src.GetPixel(n - 9, n - 9)) / 4f;
        corner.a = 1f;
        var bg = new Texture2D(n, n, TextureFormat.RGBA32, false);
        bg.SetPixels(Enumerable.Repeat(corner, n * n).ToArray());
        var fg = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        float lo = (1f - SafeZone) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = ((x + 0.5f) / n - lo) / SafeZone, v = ((y + 0.5f) / n - lo) / SafeZone;
                px[y * n + x] = u < 0f || u > 1f || v < 0f || v > 1f ? Color.clear : src.GetPixelBilinear(u, v);
            }
        fg.SetPixels(px);
        File.WriteAllBytes(IconBg, bg.EncodeToPNG());
        File.WriteAllBytes(IconFg, fg.EncodeToPNG());
        Object.DestroyImmediate(src); Object.DestroyImmediate(bg); Object.DestroyImmediate(fg);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (var path in new[] { IconBg, IconFg })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
        return (AssetDatabase.LoadAssetAtPath<Texture2D>(IconBg), AssetDatabase.LoadAssetAtPath<Texture2D>(IconFg));
    }

    /// <summary>
    /// 웹 빌드: 세로 화면(540x960 캔버스), Gzip + 압축 풀기 대비(서버에 Content-Encoding 설정이 없어도 열림).
    /// 텍스처는 기본(DXT) 하나: 데스크톱·모바일 브라우저 모두에서 열린다.
    /// </summary>
    public static string Web()
    {
        string cfg = Configure();
        PlayerSettings.defaultWebScreenWidth = 540;
        PlayerSettings.defaultWebScreenHeight = 960;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.WebGL, ScriptingImplementation.IL2CPP);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Builds/Web");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = "Builds/Web",
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None,
        });
        return cfg + "\n" + Summary(report);
    }

    static string Summary(BuildReport report)
    {
        var s = report.summary;
        var errors = report.steps.SelectMany(st => st.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception)
            .Select(m => m.content).Take(10);
        return $"result={s.result} size={s.totalSize / (1024f * 1024f):0.0}MB time={s.totalTime} errors={s.totalErrors} warnings={s.totalWarnings}\n{string.Join("\n", errors)}";
    }

    // ---- 릴리스 서명 ----
    // 키스토어는 프로젝트 밖(%USERPROFILE%\Keystores\sandfriends.keystore)에 두고, 비밀번호는 Windows 사용자 환경 변수
    // SANDFRIENDS_KEYSTORE_PASS에서 읽는다 (프로젝트 파일에는 경로도 비밀번호도 남기지 않는다: 빌드가 끝나면 설정을 되돌림).
    // 키스토어가 없으면 예전처럼 디버그 키로 서명한다. 키스토어가 있는데 비밀번호가 없으면 빌드하지 않는다.
    public const string KeyAlias = "sandfriends";
    public const string PassVar = "SANDFRIENDS_KEYSTORE_PASS";
    public static string KeystorePath => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Keystores", "sandfriends.keystore");

    static string Pass()
    {
        // 에디터를 다시 켜지 않아도 되게, 프로세스 환경에 없으면 사용자 환경 변수(레지스트리)에서 읽는다
        var p = System.Environment.GetEnvironmentVariable(PassVar);
        if (string.IsNullOrEmpty(p)) p = System.Environment.GetEnvironmentVariable(PassVar, System.EnvironmentVariableTarget.User);
        return p;
    }

    public static string Android()
    {
        string cfg = Configure();
        string signing;
        bool release = File.Exists(KeystorePath);
        if (release)
        {
            string pass = Pass();
            if (string.IsNullOrEmpty(pass)) return $"{cfg}\nresult=NotBuilt: 릴리스 키({KeystorePath})는 있는데 비밀번호 환경 변수 {PassVar}가 없습니다";
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = KeystorePath;
            PlayerSettings.Android.keystorePass = pass;
            PlayerSettings.Android.keyaliasName = KeyAlias;
            PlayerSettings.Android.keyaliasPass = pass;   // PKCS12 키스토어는 키 비밀번호 = 저장소 비밀번호
            signing = $"signing=release ({KeyAlias})";
        }
        else
        {
            PlayerSettings.Android.useCustomKeystore = false;
            signing = "signing=debug (릴리스 키 없음)";
        }
        BuildReport report;
        try
        {
            Directory.CreateDirectory("Builds/Android");
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = "Builds/Android/SandFriends.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
        }
        finally
        {
            // 경로·비밀번호를 ProjectSettings에 남기지 않는다
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasName = "";
            PlayerSettings.Android.keyaliasPass = "";
            AssetDatabase.SaveAssets();
        }
        return $"{cfg}\n{signing}\n{Summary(report)}";
    }
}
