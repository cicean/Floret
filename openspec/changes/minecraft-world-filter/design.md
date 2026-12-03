# Design

## Context

Attempts 1 to 4 (flat blocks, isometric lattice, object stand-ins) all drew cubes in screen space, which reads as a pattern, not a world. A real voxel world needs depth. The project runs OpenXR on Quest 3 (Vulkan, multiview) with Meta XR SDK 209, which includes `EnvironmentDepthManager` and shader includes for the depth texture; its OpenXR provider needs the `com.unity.xr.meta-openxr` package and the OpenXR AROcclusion and ARSession features. The Matrix filter already provides the pattern for a full-view sphere overlay with a camera-picture lookup (capture pose, intrinsics).

## Decisions

**1. Depth source: Meta Depth API through `EnvironmentDepthManager`.**
The manager (off by default, switched on while this filter is active) publishes `_EnvironmentDepthTexture` (array, one slice per eye), `_EnvironmentDepthReprojectionMatrices[2]` and `_EnvironmentDepthZBufferParams` as globals. Occlusion shader keywords stay off (`OcclusionShadersMode.None`); we only read the texture. Needs permission `com.oculus.permission.USE_SCENE` (manifest + runtime request in `MinecraftWorld`). Alternative rejected: depth from a model on the camera image (too noisy and slow on device); room mesh from MRUK scene (needs the room set up, coarse).

**2. Full-view sphere, per-eye ray.**
Same inside-out sphere (2 m) following the head as Matrix. For a fragment at sphere point `W`: the eye position `O` (`unity_StereoWorldSpaceCameraPos[eye]`), the depth-space point `D = M_eye * W` gives the depth uv `(D.xy/D.w + 1) / 2` and `D.w` = distance of `W` along the depth camera's forward axis; the sampled linear depth `z` (from `SampleEnvironmentDepthLinear`) scales the ray: `P = O + (W - O) * z / D.w`, the surface point. Invalid or beyond 4.5 m: `z = 4.5 m` (clamped; the far background becomes a distant cube wall).

**3. The cube the ray really hits (not a screen pattern).**
Voxel cell `C = floor(P / s)` with `s` about 0.08 m (`_Voxel`). The ray `O + t * d` is intersected with the cell's box (slab method): `t_enter = max(min(t0, t1))`; the axis of the max is the face the viewer sees, its normal is `-sign(d)` on that axis. Hit point `H = O + d * t_enter`; face coordinates are `frac(H.other axes / s)`. Because each pixel uses the cell containing its own surface point, neighbouring pixels land on neighbouring cubes and the cube faces appear with true perspective: moving the head shows different faces (parallax), which a painted pattern cannot do. Voxel edges darken near the face border.

**4. Colour from the camera, projected from the camera.**
Cube face centre `X = (C + 0.5) * s` (shifted by the face normal) is projected into the left camera picture with the capture pose: `dc = CamRot * (X - CamPos)`, then the same intrinsics mapping as Matrix (`_CamA`). Six taps (centre and neighbours across the face) are averaged. Using the cube centre as a world point (with depth) removes the parallax error between camera and eye. Outside the camera's view (about 73 degrees; the picture fades over its border) the colour is the picture's average with a per-cube light jitter.

**5. Palette, light, glass, faces (from the earlier shader).**
Hue snaps to the nearest of 15 brightness-normalised palette colours with `_Keep` 0.6 of the real colour kept (objects stay recognisable); light from luminance stretched over 0.03 to 0.58 in 6 steps with a floor of 0.12; luminance above 0.62 to 0.85 turns into pale glass at full light (windows, lamps, screens). Face shading: top 1.0, front/back (z) 0.8, sides (x) 0.6, bottom 0.5, by the world axis of the face; texel noise 4x4 per face, 1 in 10 dark speckles.

**6. Detection models dropped from this filter.**
The detector stand-ins (`MinecraftObjects`, `BlockSprites`, `MinecraftBlock` shader) stay in the project but are not attached; detection is off in this filter (saves GPU for depth).

**7. Setup.** `FloretProjectSetup.AddDepthPackage` adds the package; `EnableDepth` enables AROcclusion and ARSession OpenXR features and `sceneSupport = Required`; the manifest gets `USE_SCENE`. Both run in batch mode before the build.

## Risks / Trade-offs

- Depth is low resolution (about 320 px wide per eye) and noisy; voxel snapping at 8 cm hides most of it, but thin objects (a plate, cables) can flicker or vanish. Mitigation: tune `_Voxel` (6 to 12 cm) and add a median of 3 depth taps if needed.
- Depth range is about 4 to 5 m indoors; beyond that the far background is a flat cube wall at 4.5 m.
- Depth runs on the GPU in the system compositor; frame rate must be measured (target 66 fps).
- The user must grant the scene permission once; if refused the filter falls back to the flat wall at 4.5 m (still cubes, no real geometry) and shows a short notice.
- Everything is Quest 3 / 3S only.

**8. Bug found on device: red flash when switching to Minecraft.** `FilterController` rebuilt the passthrough colour map from auto exposure for any filter with `autoExposure`, even without a ramp; Minecraft has auto exposure but no ramp, so the default red ramp (HUD's) was applied. Fix: that update runs only when `useRamp` is set, and the Minecraft filter does not style the periphery (natural passthrough until cubes appear). Also: outside the camera picture the colour is the border colour carried outward and faded to the average over a wide band, so no frame shows when the head moves.

**9. Device finding: scene permission.** On device the filter first drew a flat far wall because `EnvDepth=0` in the system log: the log line added to `MinecraftWorld` showed `permission=False`. `com.oculus.permission.USE_SCENE` had been marked user-denied and fixed (a launch blocked by a system dialog dismissed the request), so the depth manager kept waiting. Granting it (`pm grant --user 10`) made `available=True` and the real 3D cubes appeared. Product consequence: the app must request the permission at a moment when the user can see the dialog, and the filter must show a notice and fall back to the far wall when it is not granted (requirement "Permission and fallback"; the notice is still to do).

**10. Texel colour (recognisability).** After the first depth test the cubes were recognisable as shapes but not as things (laptop vs microwave): one average colour per cube. Each face is now 8x8 texels and every texel samples the camera at its own world point on the face (one tap, projected from the camera position); the default cube size is 6 cm and `_Keep` 0.93 so the palette only tints. Research: the game's block textures are 16x16 pixels per face and "Faithful"-style packs keep structure and add detail, so the cube carries a small picture of what is there. On device the room (kitchen island, oven door, plant, paintings, windows, floor) reads clearly as 3D cubes.

**11. Permission notice and measurements.** Frame rate on Quest 3 with the filter active: 72 of 72 fps in every 4 s window over about 35 s (the readout line `[Floret] perf`). Without the scene permission the cubes sit on the flat far wall (a fine mosaic of the scene, still readable); `MinecraftWorld` then shows a toast naming the reason and repeats it every 20 s until depth is ready. The system's own dialog is requested at filter start; if the wearer denies it with "don't ask again", the toast tells them to allow it in the app's permissions.
