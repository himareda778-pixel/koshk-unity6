// First-open scene setup for the kiosk project.
//
// The repo has no hand-written .unity file, because a scene is a YAML blob of script GUIDs and a
// wrong GUID is exactly what makes a project fail to open. Instead this builds the scene inside the
// real editor with the editor's own API, once, on the first open: a camera on the player's view, the
// kiosk object with its three runtime components wired together, and a sun matching the offline
// frames. If the scene already exists it does nothing, so it is safe on every open.
//
// Without this, a fresh clone opens on an empty untitled scene and the player sees nothing.

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class KioskSceneSetup
{
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Kiosk.unity";
    const string DoneKey = "koshk.scene.v1";

    static KioskSceneSetup()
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

        // The scene is committed in the repo, so a first open must land in it rather than on an
        // empty untitled scene that looks like nothing loaded. Open it if it is there, build it if
        // it is not, and make sure the build list points at it either way.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            EnsureInBuildSettings();
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Debug.Log("[koshk] opened " + ScenePath + " — press Play.");
            }
            return;
        }
        Build();
    }

    /// <summary>The scene has to be in the build list or a build ships with no scene at all.</summary>
    static void EnsureInBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
            if (scenes[i].path == ScenePath) return;
        var list = new EditorBuildSettingsScene[scenes.Length + 1];
        list[0] = new EditorBuildSettingsScene(ScenePath, true);
        for (int i = 0; i < scenes.Length; i++) list[i + 1] = scenes[i];
        EditorBuildSettings.scenes = list;
        Debug.Log("[koshk] added " + ScenePath + " to the build settings.");
    }

    /// <summary>Rebuilds the demo scene by hand, from the Koshk menu, if it was deleted.</summary>
    [MenuItem("Koshk/Create Demo Scene")]
    static void Build()
    {
        if (!AssetDatabase.IsValidFolder(SceneDir)) AssetDatabase.CreateFolder("Assets", "Scenes");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        // the player's view, the same numbers the reference frame was rendered with
        cam.transform.position = new Vector3(-0.30f, 1.80f, 0.26f);
        cam.transform.LookAt(new Vector3(-0.55f, 0.62f, -2.10f));
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 150f;
        camGo.AddComponent<AudioListener>();

        var kiosk = new GameObject("Kiosk");
        var runtime = kiosk.AddComponent<Koshk.Runtime.KioskRuntime>();
        runtime.View = cam;
        var hud = kiosk.AddComponent<Koshk.Runtime.KioskHud>();
        hud.Runtime = runtime;
        kiosk.AddComponent<Koshk.Runtime.KioskQualityControl>();
        // the adapter the fryer press arrives through: without it the scene draws and cannot be played
        kiosk.AddComponent<Koshk.Runtime.KioskPointerSurface>();

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.80f);
        sun.intensity = 3f;
        sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.42f, -0.72f, 0.55f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureInBuildSettings();
        AssetDatabase.Refresh();
        Debug.Log("[koshk] demo scene created at " + ScenePath + " — press Play.");
    }
}
