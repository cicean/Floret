# Design

## Context

Matrix today: the whole field is the system passthrough with a green colour ramp and adaptive exposure. That graded real picture is the **base layer and stays unchanged** (reference-street). On top of it sits `MatrixRain` (`Floret/MatrixRain` shader): an inside-out sphere around the head, working in yaw and tan(pitch); room-wide rain columns, camera-picture stipple and contour lines. It knows nothing about geometry, so the rain is a curtain in front of everything.

The project already runs the Meta Depth API for another filter (package `com.unity.xr.meta-openxr`, OpenXR occlusion and session features, `USE_SCENE` in the manifest, an `EnvironmentDepthManager` in the scene, globals `_EnvironmentDepthTexture`, `_EnvironmentDepthReprojectionMatrices[2]`, `_EnvironmentDepthZBufferParams`). That infrastructure is reused read-only; its owner's code is not changed.

## Decisions

**1. Geometry from depth, per pixel.** For a sphere fragment at world point `W` and eye position `O`: depth uv from `D = M_eye * W`; linear depth `z` from the depth texture; surface point `P = O + (W - O) * z / D.w`. Invalid depth or beyond about 4.5 m: no surface, so no code there; the graded real picture shows through unchanged (not black).
- Alternative rejected: object segmentation masks (first idea in this change). They only cover recognised classes, so walls and floors, the main carriers in the reference, get nothing.
- Alternative rejected: room mesh from MRUK (needs the room scanned and set up).

**2. Normal from depth taps.** Four neighbour depth taps give two tangent vectors of the surface; `n = cross(...)`. A planarity score is the residual of the central tap against the plane through the neighbours (relative to distance). Depth edge = large depth jump to a neighbour. Crease = strong change of normal between opposite neighbours.

**3. Orientation classes and stable tangents.** Using world up:
- Floor or ceiling (|n.y| high): flow along the horizontal direction away from the wearer (radial, as the floor streaks in the reference); grid axes = world x and z.
- Facing wall (normal roughly towards the wearer): flow vertical, falling; grid axes = wall tangent and y.
- Side wall (normal roughly perpendicular to the view): flow along the wall's horizontal tangent (rows, as in the reference); grid axes = tangent and y.
The wall tangent is `normalize(cross(up, n))` with the horizontal azimuth of `n` snapped to 15 degree steps plus hysteresis, so noisy normals do not make the grid shimmer. The class is a smooth blend by `|n.y|` and facing, not a hard switch, to avoid popping.

**3a. Triplanar wrap for the 3D feel.** Besides the three orientation classes, glyph coordinates come from `P` projected on the three world planes (x, y, z), blended by `|n|^k` weights (k about 4), each with its own flow vector projected onto the local surface (`f - n * dot(f, n)`). On a plane this equals the class rule; over a corner or a gentle curve the weights change smoothly, so the code bends around the shape with no seam. Cost: up to three glyph lookups per pixel, limited to the two strongest weights.

**3b. Depth cues.** (1) Parallax: the fine 0/1 layer is evaluated at `P - n * 0.5 cell` (behind the surface), so it shifts against the bold layer when the head moves. (2) Facing shading: brightness times `0.35 + 0.65 * |dot(n, view)|`, so facing parts are lit and grazing ones fade; a soft rim term lifts the edge where `dot` is small and a depth edge is near. (3) Distance: gain falls with `z` and glyphs shrink naturally (metric cells). (4) Crease darkening and glow: a thin dark band beside a crease line (ambient-occlusion look) with the line itself glowing. These are what make the surface read as solid.

**4. World-fixed physical grid.** Glyph cells have a metric size (default 5 cm) in the surface's grid axes, anchored in world coordinates (`P`), so the code stays stuck to the wall when the head moves and shrinks with distance as in the reference. Cell size on screen below about 3 px fades out (replaced by lines). Mosaic glyphs for the bold layer, 0/1 for the fine layer, as before; trails and a bright head per row or column, driven by time and a hash of the cell's line index (so each row or column has its own speed and length).

**5. Weak surfaces become lines.** Code weight `w = planarity * areaCoherence * grazingFade * rangeFade`. Planarity from decision 2; area coherence from a wider (about 3x) second ring of depth taps (a small or ragged patch has a large residual); grazing fade from the cell size on screen; range fade towards 4.5 m. Lines are not scaled by `w` (they stay at full strength where `w` is low), so cluttered or thin things show as outlines only. Large planar surfaces have `w` near 1: bold, obvious rain.

**6. Structure lines.** Contour = depth edge OR crease OR the existing picture-edge detector (inside the camera's view). Depth lines cover the whole display field; picture lines only the camera's field. Brightness steps: depth edge (silhouette) strongest, crease medium, picture edge as today. This gives the far silhouette, door and window frames, wall-floor lines of the reference.

**7a. Additive over the real picture, light-driven (reference-street).** The overlay is added over the green passthrough, so the real scene stays visible underneath. Code gain is multiplied by the surface's brightness (camera picture inside its field, a flat gain elsewhere), so lit windows, signs and wet-floor reflections carry the boldest code, while dark areas and people carry almost none and stay dark silhouettes (faces keep their existing brightening). Glass facades prefer fine vertical strand columns; bright or wet floor prefers long streaks along the depth direction; bright sources get a soft yellow-green bloom (a few blurred taps of picture brightness, kept cheap). The code's additive gain is capped (`codeCap`) so it never washes out the scene.

**7b. Motion = world-fixed code plus calm shimmer (opening clip).** The code never slides with the head: its coordinates are the surface point `P` in world space, so walking forward makes walls open outward, the floor stream towards the wearer and the far end hold still, exactly the measured pattern of the clip. The shimmer is local: each cell re-rolls its glyph at a slow rate (about 1 to 2 times per second, staggered by hash), and bright heads travel along each row or column at a moderate speed (default about 3 to 8 cells per second, per-line random), with a soft glow and a long dim tail. Not fast, not frantic. Keys: `shimmerRate`, `headSpeed`, `tailLength`. Reference 4 (static camera) shows the same world-fixed columns with heads running down inside them and about half of the pattern turned over per second, so the default re-roll is on the faster side of 1 to 2 per second and head speed 5 to 8 rows/s.

**7c. Film look (reference 4).** (a) Direction: every vertical surface falls vertically (class "facing" and "side wall" merge; `flowFacing` default 1), floor keeps depth-direction rows. (b) Density: per-column brightness and width from hashes, dark-gap probability about 7 %, highlight share about 2 %, near columns soft (lower alpha, larger blur) by `z`. (c) Floating specks: a sparse set of world-fixed particles in a 3D hash grid (about 0.5 m cells, a few per cell), drifting down slowly, drawn as soft bright glyph discs with radius from distance (depth-of-field look), rendered in the same pass by marching 2 to 3 candidate cells along the pixel ray up to the surface depth. (d) Thin structures: where the depth-edge detector finds a narrow ridge (edges on both sides within a few texels) the pixel is drawn as a bright strand using the local ridge direction, not weakened by planarity. (e) People: bright fill of fine code inside the person mask (read through a small accessor on `PersonDetector`: box, mask, view rectangle; same lookup as the silhouette idea tried earlier, now only for people), shaded by depth normal and a rim from the mask edge, plus a halo = the mask blurred outward by a few taps. If the accessor is not wanted, people fall back to ordinary surfaces with a stronger edge glow.

**7d. Entering.** `_Reveal` becomes a falling front: code appears at screen heights above `1 - reveal`, i.e. a wave sweeping down the view in about 2.5 s; behind the front surfaces are fully code, ahead of it the real graded scene shows. The room-fixed columns make the front look like rain washing over the room.

**7. Brightness and patches.** Per row or column a slow hash-driven gain (0.4 to 1.2) so brightness comes in streaks and patches, with bright heads. Inside the camera's view the picture brightness still modulates the code (bright window = bolder); outside, flat gain. The camera-brightness stipple is kept as a faint underlay (`stippleGain`, default low) pending the user's answer; faces keep their existing brightening and reduced rain.

**8. Depth lifecycle and fallback.** `MatrixRain` enables the `EnvironmentDepthManager` when the filter starts (permission requested if missing, the same API the other filter uses), and disables it again in `OnDisable`/`OnDestroy` so other filters find it as they expect. While depth is not ready, or the permission is missing, `_DepthOn = 0`: the shader draws the current Matrix look and the component shows a notice through the existing toast (reason: permission / unsupported / waiting), repeated until ready. No other filter's code is edited.

**9. Tuning.** New `tune.json` keys: `cellSize` (m), `surfaceGain`, `weakCut`, `lineDepth`, `lineCrease`, `stippleGain`, `flowFacing` (0 = always along wall, 1 = always fall), `codeCap`, `bloom`, `depthParallax` (offset of the fine layer, cells), `facingShade`, `rim`. Tuned on device from screen captures, then baked into the scene builder values.

## Risks / Trade-offs

- Depth quality (limitations 1 to 3) decides how clean the planes look. The first device test checks: a plain wall, a corridor, a floor, a sofa, a person. If normals are too noisy, widen the tap ring and raise the angle step.
- Frame rate with about 9 depth taps plus rain plus lines in one pass: measure; levers are a half-resolution normal, dropping the area ring, or skipping the fine layer.
- Depth runs in the system compositor and the sampled depth can lag the head: edges may swim for a moment when the head turns fast.
- Eye versus left-camera alignment: depth shapes and picture-based brightness can be off by a few pixels at near range.
- Flow direction rules are an interpretation of the reference; `flowFacing` and the class thresholds exist so they can be changed without a rebuild.
- A throwaway prototype of an earlier idea (rain inside object silhouettes) exists uncommitted in the working tree (`PersonDetector`, `MatrixRain`, `FloretMatrixRain`). It is superseded by this design and should be discarded, not merged.

## Rejected / later

- Object silhouettes as the carriers of the rain (superseded).
- Real mesh reconstruction for curved surfaces; semantic labelling of walls and floors from the room scan.
