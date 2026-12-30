// First-open setup for the kiosk project.
//
// The project ships without a hand-written render pipeline asset on purpose: a
// .asset file is a YAML blob full of package script GUIDs, and a wrong GUID is
// exactly the kind of thing that makes a project fail to open. Instead this
// runs once inside the real editor, builds the URP asset with the package's own
// API, and assigns it where Unity actually looks.
//
// What it does, once, the first time the project is opened:
//   1. creates Assets/Settings/KioskURP.asset + KioskURP-Renderer.asset
//   2. assigns it as GraphicsSettings.defaultRenderPipeline and on every
//      quality level
//   3. sets the input handling to the Input Manager (legacy), explicitly
//   4. sets the colour space to Linear
//
// If the assets already exist it does nothing, so it is safe on every open.

using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
static class KioskProjectSetup
{
    const string SettingsDir = "Assets/Settings";
    const string PipelinePath = SettingsDir + "/KioskURP.asset";
    const string RendererPath = SettingsDir + "/KioskURP-Renderer.asset";
    const string DoneKey = "koshk.setup.v1";

    static KioskProjectSetup()
    {
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Run;
            return;
        }
        if (SessionState.GetBool(DoneKey, false)) return;
        SessionState.SetBool(DoneKey, true);

        bool changed = false;
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (asset == null)
        {
            if (!AssetDatabase.IsValidFolder(SettingsDir))
                AssetDatabase.CreateFolder("Assets", "Settings");
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
            asset = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(asset, PipelinePath);
            changed = true;
            Debug.Log("[koshk] created " + PipelinePath);
        }

        if (GraphicsSettings.defaultRenderPipeline != asset)
        {
            GraphicsSettings.defaultRenderPipeline = asset;
            changed = true;
        }

        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            if (QualitySettings.renderPipeline != asset)
            {
                QualitySettings.renderPipeline = asset;
                changed = true;
            }
        }
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);

        if (PlayerSettings.colorSpace != ColorSpace.Linear)
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            changed = true;
        }

        if (SetInputHandlingLegacy()) changed = true;

        if (changed)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[koshk] project set up: URP assigned, linear colour, Input Manager");
        }
    }

    // activeInputHandler: 0 = Input Manager (old), 1 = Input System (new), 2 = both.
    static bool SetInputHandlingLegacy()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (assets == null || assets.Length == 0) return false;
        var so = new SerializedObject(assets[0]);
        var prop = so.FindProperty("activeInputHandler");
        if (prop == null) prop = so.FindProperty("m_ActiveInputHandler");
        if (prop == null || prop.intValue == 0) return false;
        prop.intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }
}
