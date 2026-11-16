# Tasks

## 1. Project setup and first deploy

- [x] 1.1 Open the project in Unity 6000.0.85f2, let packages resolve, and verify there are no console errors and `Library/PackageCache` contains the Meta XR packages
- [x] 1.2 Switch the build target to Android, set ARM64/IL2CPP and the Meta XR plug-in, set package name `com.chokedbroccoli.floret`, and verify Project Validation shows no blocking errors
- [x] 1.3 Create the main scene with the Meta camera rig and an enabled system passthrough layer, build to the connected Quest 3 over ADB, and verify the real room is visible in the headset (Path B baseline)

## 2. Camera access (passthrough-camera-access)

- [x] 2.1 Inspect the installed Meta XR packages for a camera-access component, choose the API, and record the choice and OS requirement in `docs/camera-access.md`
- [x] 2.2 Add manifest permission and the runtime permission request, and verify on device that the prompt appears on first launch and no frame is read before accepting
- [x] 2.3 Show the camera image on a head-locked quad and verify on device that it updates continuously; record the access state (streaming/denied/unsupported) in the readout
- [x] 2.5 Show the left camera image to the left eye and the right camera image to the right eye (two camera components, one material, eye-selected texture), and verify on device that nearby objects have depth
- [x] 2.4 Implement the fallback so a denied or unsupported result keeps Path B and shows a "frame access unavailable" indicator, and verify by denying the permission on device

## 3. Filter framework (live-filter-rendering)

- [x] 3.1 Add the filter data asset type and controller (list, current index, raw toggle), with an edit-mode test that cycling wraps around and raw toggle restores the previous filter
- [x] 3.2 Bind controller buttons: switch filter, toggle raw view, toggle debug readout; verify each works on device
- [x] 3.3 Add the debug readout showing frame rate, latency, camera state and the low-frame-rate flag, hidden by default; verify on device that it updates at least once per second
- [x] 3.4 Show the filter name briefly on switch and verify on device it appears and disappears

## 4. HUD filter (hud-filter)

- [x] 4.1 Write the grayscale + contrast shader for the stereo camera feed and verify on device that the view has no color
- [x] 4.2 Build the head-locked red HUD overlay (edge frame and side panel) and verify on device it stays fixed relative to the view when the head moves
- [x] 4.3 Give the system passthrough layer the same look (grayscale and contrast colour map) so the periphery around the camera feed matches, and verify on device that the whole field of view is filtered with no visible unfiltered area; also verify the same look when forcing fallback mode
- [x] 4.4 Set HUD as the default filter and verify it is active on launch

## 5. Measurement and test note

- [ ] 5.1 With the readout on, record frame rate and latency in an empty room and on a street scene, and write them to `docs/test-notes.md`
- [ ] 5.2 Run the on-device session with the second headset owner, and verify `docs/test-notes.md` ends with a list of findings and next steps

## 6. Stretch (only if groups 1-5 are done)

- [x] 6.1 Add the pixel-art shader (pixelate and palette quantize) as a second filter and verify on device that switching reaches it
- [x] 6.2 Add person detection at a reduced rate with red boxes in the overlay; verify boxes appear on a person and that no frame is written to storage or sent over the network (code search for file and network calls in the frame path)
