using System;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Floret.EditorTools
{
    /// <summary>
    /// One-shot project configuration for the Quest 3 build. Run from the command line:
    ///   Unity -batchmode -nographics -quit -projectPath . -executeMethod Floret.EditorTools.FloretProjectSetup.AddPackages
    ///   Unity -batchmode -nographics -quit -projectPath . -executeMethod Floret.EditorTools.FloretProjectSetup.Configure
    /// </summary>
    public static class FloretProjectSetup
    {
        public const string PackageName = "com.chokedbroccoli.floret";

        public static void AddPackages()
        {
            Add("com.unity.xr.openxr");
        }

        public static void AddTestFramework()
        {
            Add("com.unity.test-framework");
        }

        static void Add(string id)
        {
            var req = Client.Add(id);
            while (!req.IsCompleted) System.Threading.Thread.Sleep(100);
            if (req.Status != StatusCode.Success)
            {
                Debug.LogError($"[Floret] Add {id} failed: {req.Error?.message}");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[Floret] Added {req.Result.name}@{req.Result.version}");
        }

        public static void Configure()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.buildAppBundle = false;

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, PackageName);
            PlayerSettings.productName = "Floret";
            PlayerSettings.companyName = "Choked Broccoli Studio";
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            AssetDatabase.SaveAssets();

            // Let the Meta SDK apply its own required settings (XR loader, manifest, etc).
            var task = OVRProjectSetup.FixAllAsync(BuildTargetGroup.Android);
            EditorApplication.update += Poll;
            void Poll()
            {
                if (!task.IsCompleted) return;
                EditorApplication.update -= Poll;
                AssetDatabase.SaveAssets();
                Debug.Log($"[Floret] Project setup done (fix status: {task.Status}).");
                EditorApplication.Exit(task.IsFaulted ? 1 : 0);
            }
        }
    }
}
