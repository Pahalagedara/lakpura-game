using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lakpura.EditorTools
{
    /// <summary>Creates the scene and sets the phone settings the first time the project opens.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        static ProjectSetup() { EditorApplication.delayCall += RunOnce; }

        static void RunOnce()
        {
#if !ENABLE_INPUT_SYSTEM
            UseInputSystem();
#endif
            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(ScenePath)) return;
            Setup();
        }

        /// <summary>The game reads touches through the Input System package only.</summary>
        static void UseInputSystem()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets.Length == 0) return;
            var settings = new SerializedObject(assets[0]);
            var handler = settings.FindProperty("activeInputHandler");
            if (handler == null || handler.intValue == 1) return;
            handler.intValue = 1; // Input System Package (New)
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.LogWarning("Lakpura switched Active Input Handling to the Input System. Restart Unity once to apply it.");
        }

        [MenuItem("Lakpura/Run Project Setup")]
        public static void Setup()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "Lakpura";
            PlayerSettings.companyName = "shaggymangs";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.shaggymangs.lakpura");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.shaggymangs.lakpura");
            // Google Play requires 64-bit, which needs IL2CPP
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            AssetDatabase.SaveAssets();
            Debug.Log("Lakpura is ready. Press Play.");
        }

        [MenuItem("Lakpura/Build Android APK")]
        public static void BuildApk()
        {
            if (!File.Exists(ScenePath)) Setup();
            const string apk = "Build/Lakpura.apk";
            Directory.CreateDirectory("Build");
            // The last APK steps aside, so that a file found afterwards is a new one. Its time can't tell:
            // when nothing has changed, Unity copies the APK it already has, with the old time.
            const string last = "Build/Lakpura.last.apk";
            if (File.Exists(apk)) { File.Delete(last); File.Move(apk, last); }
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, apk, BuildTarget.Android, BuildOptions.None);
            // Unity can report success without having packed the file, such as when the Android module was installed while it was open
            bool made = File.Exists(apk);
            if (made) File.Delete(last); else if (File.Exists(last)) File.Move(last, apk);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded && made)
            {
                Debug.Log("Android build finished: " + Path.GetFullPath(apk));
                EditorUtility.RevealInFinder(apk);
            }
            else Debug.LogError("No APK was made (" + report.summary.result + "). If the Android module was installed a moment ago, close Unity, open it again and retry.");
        }
    }
}
