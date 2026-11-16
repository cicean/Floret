# Design

## Context

Unity 6 (6000.0.85f2) project with `com.meta.xr.sdk.core` and `com.meta.xr.mrutilitykit` at 209.0.0 from the Meta registry; no app code, scenes or Android settings yet. Work happens with a Quest 3 connected, so every group of tasks ends in an on-device check. The Meta SDK's exact camera-access API in version 209 has not been inspected (packages are not yet resolved in `Library/`), so the first task confirms it from the installed package source and docs rather than from memory. See proposal.md for scope and risk.

## Goals / Non-Goals

**Goals:**
- Reach "passthrough visible, filtered, on device" as early as possible, then iterate.
- Keep the filter stage swappable so pixel-art and later filters are one shader each.
- Keep the app working (degraded) when camera frames are not available.

**Non-Goals:**
- Meta Spatial SDK, OpenXR-only builds, or non-Quest devices.
- Whole-frame AI regeneration, cloud inference, recording.

## Decisions

**1. Two render paths behind one filter interface.**
- Path A (preferred): read camera frames into a texture, draw it on a head-locked full-view quad with the filter material. This gives true per-pixel filtering and is the only path that can feed person detection.
- Path B (fallback): keep Meta's own passthrough layer and apply its built-in color mapping (grayscale, contrast) plus edge coloring, with the HUD drawn as overlay geometry.
- Why: Path B needs no camera permission, so the app is demoable even if Path A is blocked by OS version or permission. Path B's look (grayscale + red edges + HUD) already approximates the HUD filter.
- Alternative rejected: Path A only; one blocker would leave nothing to show.

**2. Camera access verified first, implemented against the installed SDK.**
Use the camera-access component shipped in the installed Meta XR packages if present; otherwise Unity's camera device API with the headset camera permission. The choice is made in the first implementation task and recorded in `docs/camera-access.md`.
- Alternative rejected: committing to an API in this design from memory.

**3. Built-in render pipeline, no URP migration.**
Shaders are simple unlit (grayscale, contrast, pixelate). Avoids adding a pipeline package and settings in a one-day effort. Revisit if a later filter needs URP features.

**4. Filter = material + optional overlay prefab.**
A filter is a small data asset holding a material (for the quad) and an optional overlay prefab (HUD frame and panel). A controller holds the list, the current index, and the raw-view toggle. HUD, then pixel-art, add entries without touching the controller.

**5. Head-locked overlay, world-fixed nothing.**
The HUD frame and side panel are children of the camera rig's center-eye anchor, so they stay fixed relative to the view as the spec requires. Quad distance and scale are tuned on device so the image roughly matches the real view; exact parallax correction is out of scope.

**6. Controls on the controller buttons.**
A button switches filters, another toggles raw view, another toggles the debug readout. No hand-tracking UI in the MVP.

**7. Person detection is a separate, optional step.**
If reached, run a small detection model on the CPU-side frame at a reduced rate (not every frame) using Unity's inference package, and draw boxes in the overlay. Skipped entirely if frame rate or time does not allow.

**8. Deploy over ADB.**
Android target, IL2CPP/ARM64, Meta XR as the active XR plug-in, developer mode on the headset. Prefer a USB cable for first runs; Wi-Fi ADB afterwards.

## Risks / Trade-offs

- [Camera frames unavailable on this OS/account] → Path B fallback; the status is shown in the readout and recorded.
- [Quad image does not align with the real world] → accept an approximate match for the MVP; tune distance and field of view on device.
- [Extra latency from camera frame to display makes the view uncomfortable] → raw-view toggle, low-frame-rate indicator, keep first filters to cheap shaders; test while seated.
- [Detection model drops frame rate] → run at reduced rate or drop it; it is optional.
- [Package version 209 API differs from published samples] → inspect the installed package before writing code (decision 2).

## Migration Plan

New app, nothing to migrate. Rollback is reverting the commits. Builds are local development builds installed over ADB; no store submission.

## Open Questions

- Developer account: company or personal name. Needed only for store release, not for development builds.
- Exact on-device acceptance bar for the Sunday test; the tasks produce a recorded test note either way.

## Addendum (found on device, 2026-11-15)

**Filtered view must fill the whole field of view.** The camera image covers about 73 degrees; Quest 3 shows about 110 degrees per eye. A quad that is correctly scaled fills only the centre, and stretching it to fill the view magnifies and distorts the picture (seen on device). Decision: combine both paths instead of choosing one. The centre is the camera feed with the filter shader (Path A). The periphery is the system passthrough layer given the same look through its colour map (Path B). The red HUD frame sits on top and covers the seam. This changes tasks 4.1-4.3 from "Path A or fallback" to "Path A plus Path B at the same time"; task 2.4 (fallback when frames are unavailable) is unaffected, because then the whole view is Path B.

**Stereo (decided by the user, replaces the earlier single-camera MVP).** Two camera components (left and right) share one material; the shader picks the left or right image by eye index. The cameras sit near the eyes, so a head-locked quad per eye keeps useful parallax without extra pose maths. Cost: two camera streams and more latency; measured in group 5.
