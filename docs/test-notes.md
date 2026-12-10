# Floret test notes

Device: Meta Quest 3 (Horizon OS 209), Unity 6000.0.85f2, development build, package `com.chokedbroccoli.floret` (renamed to `com.chokedbroccoli.hyperdream` after these tests).
Measurements come from the app's own log line `[Floret] perf: ...` (every 4 s) and `[Floret] detect: ...`,
read over `adb logcat`. The on-screen readout (left controller X) shows the same numbers.

## 5.1 Measurements

### Indoor room (done 2026-11-15)

Filter: HUD (grayscale + red HUD + person detection on). 17 samples over about 70 s, a person walking in and out of view.

| Measure | Result |
| --- | --- |
| Frame rate | 68-72 fps against a 72 fps target (average about 70) |
| Camera frame age (latency) | 24-54 ms (average about 33 ms) |
| Person detection, one run | 150 ms with nobody in view, 220-256 ms with people in view |
| Frame rate while detection runs | 65-72 fps |

One sample of 0 fps with a 34 s detection run was the app paused while the headset was idle; it is excluded.

### Street scene

Not measured yet. Needs someone to wear the headset outdoors with the log running
(`adb logcat -v time Unity:I '*:S' > street.log`, or read the on-screen readout).

## What changed because of measurement

- First detection build ran the model in one go at 640x640: the frame rate fell to 43-45 fps and each run took 240-290 ms.
  Fix 1: run the model a few layers per frame (`ScheduleIterable`). Fix 2: re-cut the model to a 320x320 input.
  Result: back to 68-72 fps.
- The camera image is about 25-50 ms old when it arrives, and was drawn glued to the head, so it swam when turning.
  The picture is now fixed in the room at the head pose of its frame, and detection boxes are room-anchored and smoothed.
- The first detection run after launch takes several seconds on a cold start (shader and pipeline set-up); later runs do not.

## Checks against the spec

| Check | Result |
| --- | --- |
| Whole view filtered (centre camera feed + periphery system passthrough with the same grayscale look) | Seen on device, both normal and fallback mode |
| Permission denied: red notice, system passthrough kept, whole view still grayscale, no crash | Passed (permission revoked and locked with adb) |
| Permission granted again afterwards | Passed |
| Person box appears on a real person | Passed: `TARGET 001 / PERSON 89%`, box on the person |
| No frame stored or sent | Passed, see below |

### No frame stored or sent

- Code search over `Assets/Scripts` for file, directory, network, texture-encode and screen-capture calls
  (`System.IO`, `File.`, `Directory.`, `UnityWebRequest`, `HttpClient`, `WebClient`, `Socket`, `EncodeTo`, `ReadPixels`,
  `ScreenCapture`, `persistentDataPath`, `GetPixels`, `GetRawTextureData`, `AsyncGPUReadback`): no matches.
- The camera image goes GPU texture -> letterbox blit -> model input -> box coordinates. Only the box numbers are read back.
- The built APK has no `android.permission.INTERNET` (the build removes Unity's default one; checked with `aapt2 dump permissions`).
  The app therefore cannot send anything over the network.

## Licence note (before any release)

The person model is Ultralytics YOLO11n (from the Unity `inference-engine-yolo` repository), licence GPL-3.0 / AGPL-3.0.
That is fine for development on our own headset. For a store release we need a model with a licence that allows it, or a commercial licence.
The 320x320 file in `Assets/Models/yolo11n-320.onnx` is the original 640 model with its fixed sizes changed
(attention reshape, anchor grid, output length); it was checked on device by detecting real people.

## Open items

- 5.1: street measurements.
- 5.2: on-device session with the second headset owner (not run yet).
- 6.1: the Minecraft filter (replaced pixel art) is built; needs a look on device (press A on the right controller).

## Findings and next steps (to be completed after the second-headset session)

Findings so far:
1. Whole-view filtering works: centre from camera frames, edges from the system passthrough layer with matching look.
   A faint square edge between the two remains where the camera feed meets the periphery (the feed sits at a fixed 1 m).
2. Person detection runs on the headset at about 4-6 runs per second without hurting frame rate.
3. Boxes lag a person who moves quickly (detection takes 150-250 ms); they are smoothed and room-anchored to look steady.
4. The "permission denied" notice text is large; it should be smaller.

Next steps:
1. Run the street measurement and the second-headset session, then fill this section.
2. Decide the model / licence route for release.
3. Optional: target data lines (distance, speed) from box changes; sharper box labels.
4. Optional: depth-correct box placement (needs the depth API) to remove the small parallax at the screen edge.
