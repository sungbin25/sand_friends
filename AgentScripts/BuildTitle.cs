// 타이틀 씬 빌더: 타이틀 아트 임포트 + Title.unity 생성 + 빌드 씬 순서 (Title → Home).
// Run: unity command script run --file AgentScripts/BuildTitle.cs --entry BuildTitle.All
using System.Linq;
using SandFriends.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

public static class BuildTitle
{
    const string Art = "Assets/_Project/Art/Title";
    const string ScenePath = "Assets/_Project/Scenes/Title.unity";
    const string HomePath = "Assets/_Project/Scenes/Home.unity";

    public static string All()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty) return "ABORT: the open scene has unsaved changes: " + active.path;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var n in new[] { "title_bg", "title_logo", "title_umong", "title_mongzi", "title_dam" })
                Import($"{Art}/{n}.png", n != "title_bg");
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/{n}.png");

        var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/PanelSettings.asset");
        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Title/Title.uxml");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 6.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0xFC, 0xE8, 0xB8, 0xFF);
        camGo.transform.position = new Vector3(0, 0, -10);
        var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpCamType != null) camGo.AddComponent(urpCamType);

        var uiGo = new GameObject("TitleUI");
        var pr = uiGo.AddComponent<PanelRenderer>();
        pr.panelSettings = ps;
        pr.visualTreeAsset = uxml;
        var tc = uiGo.AddComponent<TitleController>();
        tc.nextScene = "Home";
        tc.background = S("title_bg");
        tc.umong = S("title_umong");
        tc.mongzi = S("title_mongzi");
        tc.dam = S("title_dam");
        tc.logo = S("title_logo");

        // Panel Settings 참조가 비어 저장되는 경우가 있어 저장 직전에 다시 넣는다
        var so = new SerializedObject(pr);
        so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
        so.FindProperty("sourceAsset").objectReferenceValue = uxml;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(pr);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        var rest = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != HomePath).ToList();
        rest.Insert(0, new EditorBuildSettingsScene(HomePath, true));
        rest.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = rest.ToArray();
        return $"OK: {ScenePath}; build order: {string.Join(", ", rest.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)))}";
    }

    /// <summary>
    /// All() 직후 별도 호출로 실행한다: 같은 호출 안에서 넣은 PanelRenderer 참조(Panel Settings, UXML)가
    /// 비어서 저장되는 경우가 있어, 씬이 열린 상태에서 다시 넣고 저장한다.
    /// Run: unity command script run --file AgentScripts/BuildTitle.cs --entry BuildTitle.FixRefs
    /// </summary>
    public static string FixRefs()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var pr = Object.FindAnyObjectByType<PanelRenderer>();
        var so = new SerializedObject(pr);
        so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/PanelSettings.asset");
        so.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Title/Title.uxml");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(pr);
        EditorSceneManager.MarkSceneDirty(scene);
        return EditorSceneManager.SaveScene(scene) ? "OK: refs saved" : "FAILED to save";
    }

    static void Import(string path, bool alpha)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 100f;
        imp.mipmapEnabled = true;
        imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        imp.mipMapsPreserveCoverage = alpha;
        imp.alphaIsTransparency = alpha;
        imp.filterMode = FilterMode.Trilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
    }
}
