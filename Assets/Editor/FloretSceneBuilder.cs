using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Floret.EditorTools
{
    /// <summary>Creates the main scene and builds the Quest APK. Command line entry points below.</summary>
    public static class FloretSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        const string RigPrefab = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";

        [MenuItem("Floret/Create Main Scene")]
        public static void CreateMainScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefab);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            rig.name = "OVRCameraRig";

            var manager = rig.GetComponent<OVRManager>();
            manager.isInsightPassthroughEnabled = true;

            // Passthrough shows through wherever the camera renders nothing.
            // Every eye camera (the prefab has left/right/center; only center is enabled by default).
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            RenderSettings.skybox = null;

            // System passthrough layer: the Path B baseline from design.md.
            rig.AddComponent<OVRPassthroughLayer>();

            // Project config: passthrough must be declared in the manifest.
            var config = OVRProjectConfig.CachedProjectConfig;
            config.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Supported;
            config.isPassthroughCameraAccessEnabled = true; // adds horizonos.permission.HEADSET_CAMERA

            // App logic root.
            var app = new GameObject("Floret");
            app.AddComponent<Floret.CameraAccessGate>();

            BuildCameraFeed(rig);
            EditorUtility.SetDirty(config);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Floret] Main scene created at " + ScenePath);
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // One camera component per eye; disabled until permission is granted (CameraFrameDisplay enables them).
        static Meta.XR.PassthroughCameraAccess AddCamera(Transform parent, string name,
            Meta.XR.PassthroughCameraAccess.CameraPositionType position, string textureProperty, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var pca = go.AddComponent<Meta.XR.PassthroughCameraAccess>();
            pca.CameraPosition = position;
            pca.TargetMaterial = mat;
            pca.TexturePropertyName = textureProperty;
            pca.enabled = false;
            return pca;
        }

        static Material EyeMaterial(string path, float eye)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Floret/CameraFeed"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Eye", eye);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static MeshFilter EyeQuad(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mf;
        }

        // Camera feed quads + permission-gated camera component + status label, all head-locked.
        static void BuildCameraFeed(GameObject rig)
        {
            var eye = FindDeep(rig.transform, "CenterEyeAnchor");

            Directory.CreateDirectory("Assets/Materials");
            var matL = EyeMaterial("Assets/Materials/FloretCameraFeedLeft.mat", 0f);
            var matR = EyeMaterial("Assets/Materials/FloretCameraFeedRight.mat", 1f);

            var feed = new GameObject("CameraFeed");
            feed.transform.SetParent(eye, false);
            var left = AddCamera(feed.transform, "LeftCamera", Meta.XR.PassthroughCameraAccess.CameraPositionType.Left, "_MainTex", matL);
            var right = AddCamera(feed.transform, "RightCamera", Meta.XR.PassthroughCameraAccess.CameraPositionType.Right, "_MainTex", matR);

            // One quad per eye, in head space; CameraFrameDisplay fills in the mesh from the camera intrinsics.
            var leftQuad = EyeQuad(eye, "CameraFeedQuadLeft", matL);
            var rightQuad = EyeQuad(eye, "CameraFeedQuadRight", matR);

            var display = feed.AddComponent<Floret.CameraFrameDisplay>();
            var so = new SerializedObject(display);
            so.FindProperty("leftCamera").objectReferenceValue = left;
            so.FindProperty("rightCamera").objectReferenceValue = right;
            so.FindProperty("leftQuad").objectReferenceValue = leftQuad;
            so.FindProperty("rightQuad").objectReferenceValue = rightQuad;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Status label: only shown when frames are unavailable or permission is pending.
            var statusText = MakeText(eye, "StatusLabel", new Vector3(0f, -0.22f, 0.9f), TextAnchor.MiddleCenter);
            Wire(statusText.gameObject.AddComponent<Floret.StatusLabel>(), ("text", statusText));

            // Filter name shown briefly when the filter changes.
            var toastText = MakeText(eye, "FilterToast", new Vector3(0f, 0.2f, 0.9f), TextAnchor.MiddleCenter);
            var toast = toastText.gameObject.AddComponent<Floret.FilterToast>();
            Wire(toast, ("text", toastText));

            // Filters. Raw = unfiltered feed. HUD = black-and-white high contrast feed + red HUD overlay.
            var rawMat = FeedMaterial("Assets/Materials/FloretFeedRaw.mat", "Floret/CameraFeed");
            var hudMat = FeedMaterial("Assets/Materials/FloretFilterHUD.mat", "Floret/FilterGrayscale");
            hudMat.SetFloat("_Contrast", HudContrast);
            hudMat.SetFloat("_Brightness", HudBrightness);
            var pixelMat = FeedMaterial("Assets/Materials/FloretFilterPixel.mat", "Floret/FilterPixelArt");
            var pixel = FilterAsset("Assets/Filters/PixelArt.asset", "Pixel art", pixelMat, null, 0.1f, 0.3f, 0.1f);
            var hud = FilterAsset("Assets/Filters/HUD.asset", "HUD", hudMat, BuildHudOverlay());

            // Person detection: small on-device model, switched on by filters that set detectPeople.
            var detectorGo = new GameObject("PersonDetector");
            var detector = detectorGo.AddComponent<Floret.PersonDetector>();
            var targetRed = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FloretHudRed.mat");
            var letterbox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FloretLetterbox.mat");
            if (letterbox == null)
            {
                letterbox = new Material(Shader.Find("Floret/Letterbox"));
                AssetDatabase.CreateAsset(letterbox, "Assets/Materials/FloretLetterbox.mat");
            }
            var modelAsset = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/Models/yolo11n-320.onnx");
            if (modelAsset == null) Debug.LogWarning("[Floret] Assets/Models/yolo11n-320.onnx not imported as a model; person detection stays off.");
            Wire(detector, ("model", modelAsset), ("letterboxMaterial", letterbox), ("boxMaterial", targetRed),
                ("camera_", left), ("display", display), ("boxParent", eye));
            hud.detectPeople = true;
            EditorUtility.SetDirty(hud);

            var controllerGo = new GameObject("FilterController");
            var controller = controllerGo.AddComponent<Floret.FilterController>();
            var cso = new SerializedObject(controller);
            var list = cso.FindProperty("filters");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = hud;
            list.GetArrayElementAtIndex(1).objectReferenceValue = pixel;
            cso.FindProperty("rawMaterial").objectReferenceValue = rawMat;
            cso.FindProperty("display").objectReferenceValue = display;
            cso.FindProperty("toast").objectReferenceValue = toast;
            cso.FindProperty("overlayParent").objectReferenceValue = eye;
            cso.FindProperty("detector").objectReferenceValue = detector;
            cso.FindProperty("passthroughLayer").objectReferenceValue = rig.GetComponent<OVRPassthroughLayer>();
            cso.ApplyModifiedPropertiesWithoutUndo();

            // Debug readout, hidden until the left controller X button is pressed.
            var readoutText = MakeText(eye, "DebugReadout", new Vector3(-0.3f, -0.12f, 0.9f), TextAnchor.MiddleLeft);
            readoutText.characterSize = 0.008f;
            var readout = readoutText.gameObject.AddComponent<Floret.DebugReadout>();
            Wire(readout, ("text", readoutText), ("camera_", left), ("filters", controller));
        }

        static TextMesh MakeText(Transform parent, string name, Vector3 localPos, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.012f;
            tm.anchor = anchor;
            tm.color = Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        static void Wire(Object target, params (string field, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in fields) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material FeedMaterial(string path, string shaderName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shaderName));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shaderName);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Red head-locked HUD: a frame with corner brackets near the edge of the view and a side data panel.
        // Positions are in the centre eye's space (metres at 0.9 m); tune on the device.
        static GameObject BuildHudOverlay()
        {
            Directory.CreateDirectory("Assets/Prefabs");
            const string matPath = "Assets/Materials/FloretHudRed.mat";
            var red = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (red == null)
            {
                red = new Material(Shader.Find("Unlit/Color"));
                AssetDatabase.CreateAsset(red, matPath);
            }
            red.color = new Color(1f, 0.1f, 0.08f, 1f);
            EditorUtility.SetDirty(red);

            const float z = 0.9f, hx = 0.70f, hy = 0.46f, t = 0.006f, bt = 0.016f, bl = 0.14f;
            var root = new GameObject("HUDOverlay");

            void Bar(string name, float cx, float cy, float w, float h, Material mat = null, float dz = 0f)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = name;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(cx, cy, z + dz);
                q.transform.localScale = new Vector3(w, h, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat != null ? mat : red;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Thin frame.
            Bar("FrameTop", 0, hy, hx * 2, t);
            Bar("FrameBottom", 0, -hy, hx * 2, t);
            Bar("FrameLeft", -hx, 0, t, hy * 2);
            Bar("FrameRight", hx, 0, t, hy * 2);
            // Heavier corner brackets.
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sy in new[] { -1f, 1f })
                {
                    Bar("BracketH", sx * (hx - bl / 2), sy * hy, bl, bt);
                    Bar("BracketV", sx * hx, sy * (hy - bl / 2), bt, bl);
                }

            const string blackPath = "Assets/Materials/FloretHudBlack.mat";
            var black = AssetDatabase.LoadAssetAtPath<Material>(blackPath);
            if (black == null)
            {
                black = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(black, blackPath);
            }
            // Translucent backing (alpha-blended) so the scene still shows through behind the text.
            black.shader = Shader.Find("Sprites/Default");
            black.color = new Color(0f, 0f, 0f, HudPanelAlpha);
            EditorUtility.SetDirty(black);

            var redColor = new Color(1f, 0.1f, 0.08f, 1f);
            void Label(string name, string text, float x, float y, TextAnchor anchor, float size)
            {
                var tm = MakeText(root.transform, name, new Vector3(x, y, z), anchor);
                tm.text = text;
                tm.characterSize = size;
                tm.fontStyle = FontStyle.Bold;
                tm.color = redColor;
            }

            // Translucent dark panel behind the text (no outline).
            void Panel(string name, float cx, float cy, float w, float h)
            {
                Bar(name + "Back", cx, cy, w, h, black, 0.004f);
            }

            // Top-left status block, as in the reference.
            var tl = new[] { "SCAN MODE  03756", "THERMAL IMAGING", "OBJECT RECOGNITION", "TARGET ANALYSIS" };
            Panel("TopLeft", -hx + 0.26f, hy - 0.115f, 0.50f, 0.20f);
            for (var i = 0; i < tl.Length; i++)
                Label("TopLeft" + i, tl[i], -hx + 0.04f, hy - 0.05f - i * 0.045f, TextAnchor.MiddleLeft, 0.0055f);

            // Right data panel, right-aligned inside the frame.
            var rl = new[] { "HUD ONLINE", "SCAN  100%", "TARGETS  --", "RANGE  --", "MODE  01" };
            Panel("Panel", hx - 0.16f, 0.0f, 0.30f, 0.29f);
            for (var i = 0; i < rl.Length; i++)
                Label("PanelLine" + i, rl[i], hx - 0.035f, 0.10f - i * 0.05f, TextAnchor.MiddleRight, 0.0060f);

            // Bottom-left SYSTEM ONLINE with a small bar.
            Label("SystemOnline", "SYSTEM ONLINE", -hx + 0.04f, -hy + 0.04f, TextAnchor.MiddleLeft, 0.0060f);
            Panel("Sys", -hx + 0.27f, -hy + 0.04f, 0.52f, 0.065f);
            for (var i = 0; i < 5; i++)
                Bar("SysBar" + i, -hx + 0.43f + i * 0.014f, -hy + 0.04f, 0.009f, 0.016f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/HUDOverlay.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Floret.FilterDefinition FilterAsset(string path, string displayName, Material feed, GameObject overlay,
            float peripheryContrast = HudContrast, float peripheryBrightness = PeripheryBrightness, float peripherySaturation = -1f)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var asset = AssetDatabase.LoadAssetAtPath<Floret.FilterDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<Floret.FilterDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.displayName = displayName;
            asset.feedMaterial = feed;
            asset.overlayPrefab = overlay;
            // Softer look: keep mid-tones so the red HUD stands out against the grey scene.
            asset.peripheryContrast = peripheryContrast;
            asset.peripheryBrightness = peripheryBrightness;
            asset.peripherySaturation = peripherySaturation;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>
        /// Camera frames must never leave the device, so the app is built without the network permission at all
        /// (Unity adds it by default). The manifest merger removes it from the final APK.
        /// </summary>
        static void RemoveInternetPermission()
        {
            const string path = "Assets/Plugins/Android/AndroidManifest.xml";
            const string line = "  <uses-permission android:name=\"android.permission.INTERNET\" tools:node=\"remove\" />";
            var text = File.ReadAllText(path);
            if (text.Contains("android.permission.INTERNET")) return;
            text = text.Replace("</manifest>", line + "\n</manifest>");
            File.WriteAllText(path, text);
        }

        const float HudContrast = 0.15f, HudBrightness = 0.08f, PeripheryBrightness = 0.14f, HudPanelAlpha = 0.5f;

        const string IconPath ="Assets/Icons/FloretIcon.png";

        /// <summary>Sets the default app icon (shown in the Quest library) from Assets/Icons/FloretIcon.png.</summary>
        public static void ApplyIcon()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (tex == null) { Debug.LogWarning("[Floret] Icon not found at " + IconPath); return; }
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log("[Floret] App icon set from " + IconPath);
        }

        /// <summary>Build a development APK. Optional arg: -floretApk path (default Builds/Floret.apk).</summary>
        public static void BuildAndroid()
        {
            var path = "Builds/Floret.apk";
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == "-floretApk") path = args[i + 1];
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            ApplyIcon();

            // Re-apply OVR project config (passthrough, permissions) to the manifest before every build.
            OVRManifestPreprocessor.GenerateOrUpdateAndroidManifest(silentMode: true);
            RemoveInternetPermission();
            AssetDatabase.SaveAssets();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Floret] Build result: {report.summary.result}, {report.summary.totalSize} bytes, {report.summary.totalErrors} errors -> {path}");
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
