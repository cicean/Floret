# Proposal

## Why

The Quest 3 live-filter side project (Floret) has a Unity 6 skeleton with Meta XR Core and MRUK 209.0.0 installed, but no app code. Development, implementation and on-device debugging all have to happen in one day, with a headset connected, so the scope must be a small MVP that proves the core claim: real passthrough camera frames can be filtered live on Quest 3. Whether the app can read passthrough camera frames at all is the largest unverified risk in the product plan, so the change must answer it first.

## What Changes

- Add a Quest 3 Unity app that displays the passthrough view with a live filter applied to the camera frames the user is looking at.
- Verify access to passthrough camera frames on device (OS version, permission prompt, SDK component) before any filter work; record the result.
- Implement the beginner-tier "HUD" filter: black-and-white, high-contrast image with a red HUD overlay (edge frame and side data panel).
- Add a filter switcher, a raw-passthrough comparison mode, and a debug readout of frame rate and latency.
- Configure the project for Android/Quest build and deploy over a USB or Wi-Fi ADB connection.
- Stretch, only if time remains after the above works on device: person-detection boxes marked in red, and the intermediate 8-bit pixel-art filter as a shader.
- Out of scope: whole-frame AI regeneration (research stage), recording, sharing, accounts, multiplayer, cloud backend, store submission.

## Capabilities

### New Capabilities
- `passthrough-camera-access`: obtaining live passthrough camera frames on Quest 3, including the permission flow and a defined fallback when frames are unavailable.
- `live-filter-rendering`: applying a selectable real-time filter to the passthrough view, a raw-view comparison mode, and a frame-rate and latency debug readout.
- `hud-filter`: the black-and-white plus red HUD overlay filter, with optional person-detection boxes.

### Modified Capabilities
<!-- None: openspec/specs is empty. -->

## Impact

- Code: new Unity scripts, shaders, scene and prefabs under `Assets/`; Android/Quest XR settings in `ProjectSettings/`.
- Dependencies: existing `com.meta.xr.sdk.core` and `com.meta.xr.mrutilitykit` 209.0.0. Person detection, if reached, adds an on-device inference package (to be decided in design).
- Device: needs a Quest 3 with developer mode, a connected cable or Wi-Fi ADB, and a registered Meta Horizon developer account (product plan task 1, in progress).
- Risk: if passthrough camera frames are not accessible to apps on the device's OS version, the filters fall back to overlay effects on Meta's own passthrough layer, and the scope of the HUD filter shrinks accordingly.
- Privacy: passthrough frames contain people and streets. The MVP processes frames on device only and stores or sends nothing.
