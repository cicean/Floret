# Developer notes (Unity + Quest 3)

Hard-won facts, kept in the repo so any machine has them. Verified on a Quest 3, Unity 6000.6.11f1.

## Build and device

- **Scene assets and build are two steps.** `Floret.EditorTools.FloretSceneBuilder.BuildAndroid` only packages the app. Filter assets, materials and overlay prefabs are written by `CreateMainScene` (run it with `-quit`). After changing builder values run `CreateMainScene` first, then `BuildAndroid` (add `-buildTarget Android`, no `-quit`). Shader-only edits need just the build.
- **Unity batchmode dies (exit 127, OVRPlugin.dll)** if an adb server is running: stop adb right before every Unity launch (`taskkill /F /IM adb.exe`; `adb kill-server` hung a chained command twice). Unity Hub must be running for the licence. Never run two Unity instances at once, and wait for one to finish before installing.
- Editors live in `D:\cicean\Unity\Hub\Editor` on the first machine (not Program Files); adjust the path on another machine.
- **Install:** the headset must be awake (`dumpsys power | grep mWakefulness` shows `Awake`) with no system dialog, otherwise launching is blocked and screenshots are empty. Installing with `adb install` often fails on this device; pushing the APK to the device's temporary folder and running `pm install -r -d` on it works.
- App id `com.chokedbroccoli.floret`. The app may run as Android user 0 or user 10. Permissions are per user: `pm grant --user 10 <pkg> com.oculus.permission.USE_SCENE` (and the other scene permission) is needed for depth in user 10. `tune.json` (`/sdcard/Android/data/<pkg>/files/tune.json`, read by `LiveTuning`, for example `{"filter":3}`) only works when the app runs as user 0.
- `adb shell screencap -p` returns both eyes (4128x2208). `screenrecord` is capped at about 30 fps, so it cannot measure higher rates: the app logs `[Floret] perf: fps N/72` every 4 seconds (`adb logcat -s Unity`) and, for the Cuphead neural picture, `[Floret] neural: results=.. lastRun=.. ms`.
- Unity can write a stray `i` into hex fields of some `.asset` files (`OculusProjectConfig.asset`, `OpenXR Package Settings.asset`, `ProjectSettings.asset`). Check `git diff` after Unity runs and revert those files; never commit them.

## Passthrough and colour

- The app can only read the **left passthrough camera picture**, whose field of view is smaller than the display. Anything drawn from it ends in a visible "frame/patch" unless it is handled (film-style vignette and wash in the overlay). The system passthrough layer is the only full-field source: colour map, 3D colour LUT (`OVRPassthroughLayer.SetColorLut`, 32^3 works) and edge rendering (about 1 px wide).
- The project is in **Linear colour space**: the camera texture samples as linear light, the passthrough colour map works on display values. Convert in shaders (`LinearToGammaSpace`, `GammaToLinearSpace`) or bands land differently inside and outside the picture. Render textures that hold display values are created `RenderTextureReadWrite.Linear`.
- Auto exposure that follows the scene makes posterised looks flicker; use a fixed gain (`fixedGain`).
- Depth ("Matrix" and "Minecraft" need it, HUD, Terminator and Cuphead do not): `FilterController` owns it through `needsDepth` and `DepthPolicy`. Do not switch depth from a filter's own `OnDestroy` (it runs after the next filter has started).

## Cuphead filter: where it stands (2026-12-09)

User requirements: whole field of view, no frame or patch, no flicker, offline, no recognition, music. Designs and their status (all under `openspec/changes/`):

| Change | What | Status |
|---|---|---|
| `cuphead-filter` | passthrough colour LUT and film overlay | merged (PR 3) |
| `cuphead-painted-frame` | GPU painted picture: Kuwahara, pen lines, vintage palette; 72 fps | in the branch, fallback and pen-line source |
| `cartoon-object-redraw` | recognise objects, draw cartoon characters | rejected (slow, cannot cover the object); code kept, not wired (`ToonObjects`, `FloretToonObject`, `SquashStretch`, `ToonKit`) |
| `cuphead-neural-frame` | neural network on whole frames, shown by capture pose | spike works; **23 to 32 fps and rainbow colours with the candy model**; next: lower load, vintage palette on the output, cross-fade, own small model |

Neural model: `Assets/Models/candy-9.onnx` (ONNX Model Zoo fast neural style, BSD-3-Clause, fixed 224 x 224, RGB 0..255) is a spike model. AnimeGAN models are non-commercial and must not be shipped.
