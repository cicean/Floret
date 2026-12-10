# Changelog

All notable changes to HyperDream (code name Floret) are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- Live camera filter app for Meta Quest 3: stereo passthrough camera frames (one camera per eye) drawn over the real
  surroundings, with the system passthrough layer around them given the same look, so the whole view is filtered.
- **HUD filter** (default): black and white with moderate contrast, a red frame near the edge of the view, a top-left status
  block, a right data panel and a bottom-left status bar on translucent dark panels.
- **Person detection**: YOLO11n re-cut to a 320 by 320 input runs on the headset a few times per second, drawing a red target
  box with `TARGET 001 / PERSON 89%`, a short lock-on animation, room-anchored boxes with smoothing, and stable ids per person.
- **Minecraft filter** (replaces Pixel art): the real room rebuilt as 3D cubes from the headset depth (Meta Depth API). Each pixel is placed in the room, snapped to a world-fixed 6 cm cube and drawn as the true cube face seen from where you stand (perspective and parallax), 8x8 texels per face sampled from the camera so objects stay recognisable, Minecraft face shading (top 1.0, front 0.8, sides 0.6), block textures, stepped light, bright areas as pale glass. Needs the scene permission (USE_SCENE).
- **Cuphead filter** (4th, after Minecraft): the whole view redrawn as a 1930s hand-drawn cartoon: flat cel fills in a faded vintage palette, black hand-inked outlines of varying width, room-fixed paper/gouache texture, old-film grain, dust, scratches, flicker and vignette, and a 12 Hz "boil" that re-draws lines and texture. Procedural shader only; no new permission. Reference: Cuphead footage. Sound is a follow-up.
- Controls: right controller A (next filter), B (raw view on and off), left controller X (debug readout).
- Debug readout and log lines: frame rate against the display target with a low-frame-rate flag, camera frame age, camera state,
  detector state and run time (`[Floret] perf: ...`, `[Floret] detect: ...`).
- Camera permission flow: request at first launch, no frame read before it is granted, and a fallback that keeps the system
  passthrough (still filtered) with a short notice if it is refused.
- Project setup and build tooling: Android/IL2CPP/ARM64 settings, scene builder, app icon, development APK build, all from
  the command line (`Floret.EditorTools.FloretSceneBuilder`).
- Unit tests for filter selection and detection tracking (10 tests).
- Documentation: `README.md`, `docs/camera-access.md`, `docs/test-notes.md` and the OpenSpec change
  `floret-quest3-passthrough-filter-mvp` (proposal, specs, design, tasks).

### Changed

- The app id (package name) is now `com.chokedbroccoli.hyperdream`; it was `com.chokedbroccoli.floret`. Android treats it as a new app: the old build stays installed until removed (`adb uninstall com.chokedbroccoli.floret`) and the camera and scene permissions are asked for again. Code names (`Floret.*` namespaces, `Floret*` classes, shaders and files) are unchanged.
- The camera picture fades into the system passthrough at its border, so there is no visible window edge.
- Each camera frame stays fixed in the room at the head pose it was taken at, so the picture does not swim when turning.
- The person model runs a few layers per frame instead of all at once, keeping the frame rate at 68 to 72 fps
  (it dropped to 43 to 45 fps when run in one go at 640 by 640).
- Detections are matched between updates in room angles instead of image coordinates, so one person no longer gets two
  boxes while the head turns.

### Security and privacy

- Camera frames are processed on the device only: no file, screenshot, or network calls in the frame path.
- The built app has no `android.permission.INTERNET` (the build removes Unity's default one).

### Known issues

- Boxes trail a person who moves fast (one detection takes 150 to 250 ms).
- A faint seam can remain where the camera picture meets the system passthrough, because the picture is drawn at 1 m.
- The "camera permission denied" notice text is too large.
- The person model is GPL-3.0 / AGPL-3.0 licensed: fine for development, not cleared for a store release.
- Not yet measured: street scene frame rate and latency; on-device session with a second headset owner.
