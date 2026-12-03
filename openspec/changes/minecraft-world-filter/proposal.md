# Proposal

## Why

The Pixel art filter (third in the list) is a generic retro look. The product plan's third look is "the real world as a real 3D Minecraft world".

Reference: a 28 s first-person Minecraft clip (`D:\01Project\reference resource\vr filter plan source\minecraft\fc1ed114b3873d08b079ce86c331a1c5.mp4`) plus web research: the world is made of **cubes with three visible faces**, face shading top 1.0 / front 0.8 / side 0.6 / bottom 0.5, stepped light, 16x16 textures, a small natural palette.

Four device tests failed, each in a way that taught the same lesson: **a 2D picture of cubes painted over the view is not a 3D world.** Flat blocks on the camera picture; a full-view isometric cube lattice fixed to a sphere (a "geometric canvas"); object stand-ins from detection laid over a flat mosaic. User's words: the whole scene, including the far background, must be real 3D Minecraft, matching the real room, and objects (plate, computer, window) must stay recognisable.

## What Changes

- **Pixel art is replaced** by **Minecraft** (same slot, third, same switch button).
- **Real 3D voxel world from depth.** Quest 3's environment depth (Meta Depth API) gives the distance to every surface in view. The filter turns each view pixel into a point in the room, snaps it to a **world-fixed voxel grid** (about 8 cm cubes) and draws the cube that the pixel's ray really hits: its **true front face** (top, front or side as seen from where the wearer stands), with correct perspective, so walls, desks, laptops, plates and window frames become stacks of cubes you can walk around and parallax against.
- Each cube's colour comes from the camera picture at that place (projected from the camera's own position, so there is no parallax error), snapped towards a Minecraft-like palette but keeping most of the real colour so objects stay recognisable; stepped light; very bright cubes (windows, lamps, screens) become pale glass blocks; Minecraft face shading, texel texture and dark edges.
- Full view: drawn on an inside-out sphere around the head, opaque, so nothing of the real passthrough shows. Where the depth is invalid or farther than about 4.5 m, surfaces are placed at 4.5 m so the far background is cubes too.
- The object-detection stand-in models (previous attempt) are **not used** in this filter: real geometry already gives objects their shape. The code stays in the project, unused.
- The old per-eye shaders and the isometric lattice are removed.
- Out of scope: true semantic recognition of windows/doors (they are recognised by being bright, as glass), mobs, sound, sky, voxel physics.

## Capabilities

### New Capabilities
- `minecraft-filter`: real depth voxel world, colour and light, face shading, full view, switching.

### Modified Capabilities
<!-- Pixel art is removed. -->

## Impact

- Packages and settings: add `com.unity.xr.meta-openxr` (Meta Depth API through OpenXR), enable the OpenXR occlusion and session features, scene support Required, manifest permission `com.oculus.permission.USE_SCENE` (runtime request at filter start; the user must grant it once). Vulkan and multiview are already set.
- Code: rewrite `Floret/MinecraftWorld` shader (depth reconstruction, voxel ray-box hit, faces); `MinecraftWorld` component (depth manager on/off, permission, camera position); scene builder (depth manager object, overlay without detection).
- Docs: README, CHANGELOG, test notes.
- Performance: one full-view fragment pass with one depth sample and about 6 colour taps; the depth API itself costs GPU time. Must hold 66 fps.
- Privacy: unchanged in kind: the depth and camera images reach only the GPU; nothing is stored or sent. Scene permission is requested.
