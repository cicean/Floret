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
            manager.shouldBoundaryVisibilityBeSuppressed = true;   // see the boundary note below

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
            // Passthrough apps may ask the system not to cover the view with the Guardian boundary. Without this, walking
            // out of the stationary boundary swaps the filtered view for the system's unfiltered passthrough.
            config.boundaryVisibilitySupport = OVRProjectConfig.FeatureSupport.Supported;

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
            var hudMat = FeedMaterial("Assets/Materials/FloretFilterHUD.mat", "Floret/FilterTerminator");
            hudMat.SetFloat("_Contrast", RampContrast);
            hudMat.SetFloat("_Brightness", RampBrightness);
            hudMat.SetFloat("_Lift", RampLift);
            hudMat.SetFloat("_OutGamma", RampOutGamma);
            var minecraft = MinecraftFilterAsset("Assets/Filters/Minecraft.asset", "Minecraft",
                BuildMinecraftOverlay("Assets/Prefabs/MinecraftOverlay.prefab", "Assets/Materials/FloretMinecraftWorld.mat"));
            var cuphead = CupheadFilterAsset("Assets/Filters/Cuphead.asset", "Cuphead",
                BuildCupheadOverlay("Assets/Prefabs/CupheadOverlay.prefab", "Assets/Materials/FloretCupheadToon.mat"));
            var hud = FilterAsset("Assets/Filters/HUD.asset", "HUD", hudMat, BuildHudOverlay());
            hud.useRamp = true;                      // periphery gets the same red ramp as the feed
            hud.rampContrast = RampContrast;
            hud.rampBrightness = RampBrightness;
            hud.rampLift = RampLift;
            hud.systemPassthroughOnly = true;           // whole view through the system layer: uniform, always on
            hud.autoExposure = true;
            EditorUtility.SetDirty(hud);

            // Matrix filter: green look through the system passthrough layer plus falling code around the wearer.
            // Mosaic glyphs in front, fine 0/1 behind, brighter where the scene is bright, people become 0/1 code.
            var matrix = MatrixFilterAsset("Assets/Filters/Matrix.asset", "Matrix",
                BuildMatrixOverlay("Assets/Prefabs/MatrixOverlay.prefab", "Assets/Materials/FloretMatrixRain.mat"));
            // Person detection: small on-device model, switched on by filters that set detectPeople.
            var detectorGo = new GameObject("PersonDetector");
            var detector = detectorGo.AddComponent<Floret.PersonDetector>();
            var targetCream = FlatMaterial("Assets/Materials/FloretHudCream.mat", new Color(0.93f, 0.9f, 0.82f, 1f));
            var zoomMat = FeedMaterial("Assets/Materials/FloretZoomCrop.mat", "Floret/ZoomCrop");
            zoomMat.SetFloat("_Contrast", RampContrast);
            zoomMat.SetFloat("_Brightness", RampBrightness);
            zoomMat.SetFloat("_Lift", RampLift);
            zoomMat.SetFloat("_OutGamma", RampOutGamma);
            var outlineMat = FeedMaterial("Assets/Materials/FloretObjectOutline.mat", "Floret/ObjectOutline");
            EditorUtility.SetDirty(outlineMat);
            var letterbox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FloretLetterbox.mat");
            if (letterbox == null)
            {
                letterbox = new Material(Shader.Find("Floret/Letterbox"));
                AssetDatabase.CreateAsset(letterbox, "Assets/Materials/FloretLetterbox.mat");
            }
            var modelAsset = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/Models/yolo11n-seg-416.onnx");
            if (modelAsset == null) Debug.LogWarning("[Floret] Assets/Models/yolo11n-seg-416.onnx not imported as a model; person detection stays off.");
            var poseAsset = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/Models/yolo11n-pose-416.onnx");
            if (poseAsset == null) Debug.LogWarning("[Floret] Assets/Models/yolo11n-pose-416.onnx not imported as a model; body grids fall back to the rule layout.");
            Wire(detector, ("model", modelAsset), ("poseModel", poseAsset), ("letterboxMaterial", letterbox), ("boxMaterial", targetCream), ("zoomMaterial", zoomMat), ("outlineMaterial", outlineMat),
                ("camera_", left), ("display", display), ("boxParent", eye));
            hud.detectPeople = true;
            EditorUtility.SetDirty(hud);

            // Environment depth for the Minecraft filter: off until that filter turns it on, no occlusion keywords.
            var depthGo = new GameObject("EnvironmentDepth");
            depthGo.SetActive(true);
            var depthManager = depthGo.AddComponent<Meta.XR.EnvironmentDepth.EnvironmentDepthManager>();
            depthManager.OcclusionShadersMode = Meta.XR.EnvironmentDepth.OcclusionShadersMode.None;
            depthManager.enabled = false;

            var controllerGo = new GameObject("FilterController");
            var controller = controllerGo.AddComponent<Floret.FilterController>();
            controllerGo.AddComponent<Floret.LiveTuning>();      // reads tune.json while tuning on device
            hud.soundProfile = Floret.SoundProfile.Hud;
            matrix.soundProfile = Floret.SoundProfile.Matrix;
            matrix.needsDepth = true;        // Matrix and Minecraft draw from the headset depth; HUD, Terminator and Cuphead are flat 2D
            matrix.ambientClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/MatrixMusic.wav");
            matrix.ambientIsMusic = matrix.ambientClip != null;   // original track; falls back to SoundSynth.MatrixMusic if missing
            minecraft.soundProfile = Floret.SoundProfile.Minecraft;
            minecraft.needsDepth = true;
            EditorUtility.SetDirty(hud);
            EditorUtility.SetDirty(matrix);
            EditorUtility.SetDirty(minecraft);
            var autoExposure = controllerGo.AddComponent<Floret.AutoExposure>();
            Wire(autoExposure, ("camera_", left));
            Wire(controllerGo.AddComponent<Floret.FilterAudio>(), ("controller", controller));
            var cso = new SerializedObject(controller);
            var list = cso.FindProperty("filters");
            list.arraySize = 4;
            list.GetArrayElementAtIndex(0).objectReferenceValue = hud;
            list.GetArrayElementAtIndex(1).objectReferenceValue = matrix;
            list.GetArrayElementAtIndex(2).objectReferenceValue = minecraft;
            list.GetArrayElementAtIndex(3).objectReferenceValue = cuphead;
            cso.FindProperty("rawMaterial").objectReferenceValue = rawMat;
            cso.FindProperty("display").objectReferenceValue = display;
            cso.FindProperty("toast").objectReferenceValue = toast;
            cso.FindProperty("overlayParent").objectReferenceValue = eye;
            cso.FindProperty("detector").objectReferenceValue = detector;
            cso.FindProperty("exposure").objectReferenceValue = autoExposure;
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

        // Terminator-vision HUD: a head-locked overlay that draws itself (text blocks, refreshing number tables, compass,
        // grid). All content comes from TerminatorHudModel at runtime; the prefab is only the host object.
        static GameObject BuildHudOverlay()
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var root = new GameObject("HUDOverlay");
            root.AddComponent<Floret.TerminatorHud>();
            root.AddComponent<Floret.HudTypeSound>();      // teletype clicks while text types in
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/HUDOverlay.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // Overlay prefab for a Matrix filter: a host object with MatrixRain and its own rain material.
        static GameObject BuildMatrixOverlay(string prefabPath, string materialPath)
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var mat = FeedMaterial(materialPath, "Floret/MatrixRain");
            mat.SetFloat("_Columns", 200f);
            mat.SetFloat("_Density", 0.75f);
            mat.SetFloat("_Gain", 0.6f);
            mat.SetFloat("_FillGain", 2.2f);
            mat.SetFloat("_FillScale", 4f);
            mat.SetFloat("_FillGamma", 1.3f);
            mat.SetFloat("_DarkCut", 0.08f);
            mat.SetFloat("_LevelHi", 0.7f);
            mat.SetFloat("_LevelMax", 1.0f);
            mat.SetFloat("_LineGain", 1.6f);
            mat.SetFloat("_LineLo", 0.12f);
            mat.SetFloat("_LineHi", 0.3f);
            mat.SetFloat("_LineWidth", 1.5f);
            // Over a detected face: exposure up, denser stipple, fewer lines, quieter rain.
            mat.SetFloat("_BodyGain", 2.5f);
            mat.SetFloat("_FaceGain", 1.3f);
            mat.SetFloat("_FaceDark", 0.02f);
            mat.SetFloat("_FaceHi", 0.32f);
            mat.SetFloat("_FaceGamma", 0.8f);
            mat.SetFloat("_FaceMax", 0.95f);
            mat.SetFloat("_FaceLine", 0.5f);
            mat.SetFloat("_FaceRain", 0.3f);
            EditorUtility.SetDirty(mat);

            var root = new GameObject("MatrixOverlay");
            Wire(root.AddComponent<Floret.MatrixRain>(), ("template", mat));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Floret.FilterDefinition MatrixFilterAsset(string path, string displayName, GameObject overlay)
        {
            var filter = FilterAsset(path, displayName, null, overlay);
            filter.useRamp = true;
            filter.rampKind = Floret.RampKind.Green;
            filter.rampContrast = MatrixContrast;
            filter.rampBrightness = MatrixBrightness;
            filter.rampLift = MatrixLift;
            filter.systemPassthroughOnly = true;     // whole view through the system layer: uniform, always on
            filter.autoExposure = true;
            filter.exposureTarget = MatrixExposureTarget;
            filter.exposureLogAverage = false;
            // People/face enhancement is OFF by default (the user found the tracking odd); tune.json "people": 1 turns it on.
            filter.detectPeople = false;
            filter.showTargetBoxes = false;          // never draw Terminator-style boxes in this filter
            EditorUtility.SetDirty(filter);
            return filter;
        }

        // Overlay prefab for the Minecraft filter: a host object with MinecraftWorld and its own cube material.
        static GameObject BuildMinecraftOverlay(string prefabPath, string materialPath)
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var mat = FeedMaterial(materialPath, "Floret/MinecraftWorld");
            EditorUtility.SetDirty(mat);
            var root = new GameObject("MinecraftOverlay");
            Wire(root.AddComponent<Floret.MinecraftWorld>(), ("template", mat));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // Full view through the cube overlay; the system passthrough is hidden behind it, the camera quads are off.
        static Floret.FilterDefinition MinecraftFilterAsset(string path, string displayName, GameObject overlay)
        {
            var filter = FilterAsset(path, displayName, null, overlay);
            filter.useRamp = false;
            filter.stylePeriphery = false;           // natural passthrough until the cubes appear; never a colour map left from another filter
            filter.systemPassthroughOnly = true;
            filter.autoExposure = true;
            filter.exposureTarget = MatrixExposureTarget;
            filter.exposureLogAverage = false;
            filter.detectPeople = false;             // real geometry gives objects their shape; no detection here
            filter.showTargetBoxes = false;
            EditorUtility.SetDirty(filter);
            return filter;
        }

        // Overlay prefab for the Cuphead filter: a host object with CupheadToon and its own toon material.
        static GameObject BuildCupheadOverlay(string prefabPath, string materialPath)
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var mat = FeedMaterial(materialPath, "Floret/CupheadToon");
            // Tuned on a Quest 3 in a dim room (2026-12-03); same numbers as the shader defaults.
            mat.SetFloat("_Bands", 5f); mat.SetFloat("_Gain", 1.6f); mat.SetFloat("_BandSoft", 0.25f); mat.SetFloat("_Wobble", 0.6f); mat.SetFloat("_Flicker", 0f); mat.SetFloat("_Sat", 0.6f);
            mat.SetFloat("_LineLo", 0.18f); mat.SetFloat("_LineHi", 0.36f); mat.SetFloat("_Gap", 0.2f); mat.SetFloat("_LineWidth", 2.2f); mat.SetFloat("_ChromaEdge", 1.5f);
            mat.SetFloat("_Paper", 0.4f); mat.SetFloat("_Scan", 0.12f); mat.SetFloat("_Grain", 0.04f); mat.SetFloat("_Scratch", 0.5f); mat.SetFloat("_Dust", 0.3f); mat.SetFloat("_Vignette", 0.25f); mat.SetFloat("_FilmOnly", 0f); mat.SetFloat("_ToneGamma", 0.8f); mat.SetFloat("_ToneFloor", 0.12f);
            EditorUtility.SetDirty(mat);
            var root = new GameObject("CupheadOverlay");
            // The painted-frame pass chain (Kuwahara painting and pen lines on the camera picture); see openspec change cuphead-painted-frame.
            var paintMat = FeedMaterial("Assets/Materials/FloretPaintedFrame.mat", "Hidden/Floret/PaintedFrame");
            Wire(root.AddComponent<Floret.CupheadToon>(), ("template", mat), ("paintMaterial", paintMat));
            // Whole-picture neural cartoonisation (openspec change cuphead-neural-frame): a small style network (ONNX Model Zoo
            // fast neural style "candy", BSD-3-Clause) turns camera frames into a cartoon picture, asynchronously, and the overlay
            // shows it by the pose each frame was captured at. The cartoon-character overlay (ToonObjects, change
            // cartoon-object-redraw) stays in the project but is not enabled: too slow and it cannot hide the real object.
            var neuralModel = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/Models/candy-9.onnx");
            if (neuralModel == null) Debug.LogWarning("[Floret] Assets/Models/candy-9.onnx is not imported as a model; the Cuphead filter falls back to the painted picture.");
            var cupheadToon = root.GetComponent<Floret.CupheadToon>();
            Wire(cupheadToon, ("neuralModel", neuralModel));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // Cartoon overlay inside the camera's view; the system passthrough around it gets a faded, low-saturation sepia.
        static Floret.FilterDefinition CupheadFilterAsset(string path, string displayName, GameObject overlay)
        {
            var filter = FilterAsset(path, displayName, null, overlay);
            // The system passthrough does the whole picture over the full field of view: the Cuphead colour LUT (flat vintage
            // bands with real hue) and edge rendering (black ink). The overlay only adds old-film grain, scratches and
            // vignette. No camera picture is involved, so there is no frame and no blurry surround. Fixed gain (no auto
            // exposure): a moving gain would shift the flat bands and read as flicker.
            filter.useRamp = true;
            filter.rampKind = Floret.RampKind.Cuphead;
            filter.rampContrast = 0f;
            filter.rampBrightness = 0f;
            filter.rampLift = 0.8f;
            filter.stylePeriphery = true;
            filter.systemPassthroughOnly = true;
            filter.autoExposure = false;
            filter.fixedGain = 1.6f;
            filter.edgeRendering = false;   // the opaque painted overlay draws its own pen lines
            filter.edgeColor = new Color(0.03f, 0.02f, 0.02f, 1f);
            filter.exposureTarget = 0.55f;
            filter.exposureLogAverage = false;
            filter.detectPeople = false;    // no recognition: the whole picture is stylised, nothing is replaced
            filter.showTargetBoxes = false;
            filter.soundProfile = Floret.SoundProfile.Cuphead;   // generated 1930s ragtime music and a needle-drop entry
            EditorUtility.SetDirty(filter);
            return filter;
        }

        static Material FlatMaterial(string path, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Unlit/Color"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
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

        const float HudContrast = 0.15f, PeripheryBrightness = 0.14f;
        const float RampContrast = 0.3f, RampBrightness = 0.04f, RampLift = 0.8f;
        // Feed shader output gamma. 2.2 left the camera feed visibly darker than the system passthrough around it on device; 1.3 evens them out.
        const float RampOutGamma = 1.3f;
        // Matrix look: a little darker than the Terminator look so the rain stands out.
        // Tuned on the headset with tune.json (see openspec change matrix-rain-filter).
        const float MatrixContrast = 0.6f, MatrixBrightness = -0.3f, MatrixLift = 1.0f, MatrixExposureTarget = 0.25f;

        // Icon art (made by a script, see the openspec change notes): the full icon, and the two layers Android's
        // adaptive icon needs. The foreground keeps everything inside the middle 58 % of the image (the circular
        // mask's safe zone); the background is plain dark with a soft green glow.
        const string IconPath = "Assets/Icons/FloretIcon.png";
        const string IconForegroundPath = "Assets/Icons/FloretIcon_fg.png";
        const string IconBackgroundPath = "Assets/Icons/FloretIcon_bg.png";

        /// <summary>
        /// Sets the app icon for Android: the default icon, and the adaptive icon (background + foreground; Unity 6.6 makes the round and legacy
        /// icons from it). Without the adaptive layers Unity falls back to its own logo, which is what the Quest library showed.
        /// </summary>
        public static void ApplyIcon()
        {
            var full = LoadIcon(IconPath);
            var foreground = LoadIcon(IconForegroundPath);
            var background = LoadIcon(IconBackgroundPath);
            if (full == null || foreground == null || background == null)
            {
                Debug.LogWarning("[Floret] Icon art missing under Assets/Icons; the app keeps its current icon.");
                return;
            }

            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            SetPlatformIcons(android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, icon =>
            {
                icon.SetTexture(background, 0);    // layer 0: background
                icon.SetTexture(foreground, 1);    // layer 1: foreground
            });

            AssetDatabase.SaveAssets();
            Debug.Log("[Floret] App icon set (default and adaptive) from Assets/Icons");
        }

        static void SetPlatformIcons(UnityEditor.Build.NamedBuildTarget target, PlatformIconKind kind, System.Action<PlatformIcon> assign)
        {
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var icon in icons) assign(icon);
            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }

        // Icons are used at several sizes, so keep the source sharp: no compression, no mip maps.
        static Texture2D LoadIcon(string path)
        {
            EnsureSharpImport(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureSharpImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            var changed = importer.textureCompression != TextureImporterCompression.Uncompressed
                          || importer.mipmapEnabled || !importer.alphaIsTransparency || importer.maxTextureSize < 1024;
            importer.textureType = TextureImporterType.Default;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>
        /// Build an APK. Optional args: -floretApk path (default Builds/Floret.apk, or Builds/Floret-release.apk with
        /// -floretRelease), -floretRelease (a release build: no Development flag, so no script debugging overhead).
        /// </summary>
        public static void BuildAndroid()
        {
            var path = "Builds/Floret.apk";
            var args = System.Environment.GetCommandLineArgs();
            var release = System.Array.IndexOf(args, "-floretRelease") >= 0;
            if (release) path = "Builds/Floret-release.apk";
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
                options = release ? BuildOptions.None : BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Floret] {(release ? "release" : "development")} build result: {report.summary.result}, {report.summary.totalSize} bytes, {report.summary.totalErrors} errors -> {path}");
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
