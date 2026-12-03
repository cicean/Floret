# Tasks

## 1. History (attempts that did not work)

- [x] 1.1 Flat blocks on the camera quad: rejected (not full view, not 3D)
- [x] 1.2 Full-view isometric cube lattice on a sphere: rejected (a painted pattern, not a world)
- [x] 1.3 Detector stand-in block models (`BlockSprites`, `MinecraftObjects`, `MinecraftBlock`): kept in the project, not used by this filter

## 2. Depth setup

- [x] 2.1 Add package `com.unity.xr.meta-openxr`
- [x] 2.2 Enable OpenXR AROcclusion and ARSession features, `sceneSupport` Required, manifest `USE_SCENE`
- [x] 2.3 Scene builder: `EnvironmentDepthManager` object (off by default, no occlusion keywords)

## 3. Voxel world

- [x] 3.1 Shader `Floret/MinecraftWorld`: depth reconstruction along the eye ray, voxel cell and ray-box hit, face and face coordinates
- [x] 3.2 Colour: camera projection from the capture pose and position, palette snap, light steps, glass, face shading, texture, edges, fallback far wall
- [x] 3.3 `MinecraftWorld` component: depth manager on/off, scene permission request, camera position, tune.json keys
- [x] 3.4 Scene builder: overlay without detection; remove old shaders and attachments; filter asset without detection

## 4. Verify

- [x] 4.1 Run edit-mode tests and a Quest build with no errors
- [x] 4.2 On device: permission granted, A cycles HUD, Matrix, Minecraft; HUD is the launch filter
- [x] 4.3 On device: cubes are real 3D (parallax, faces change with head movement); far background is cubes; windows read as glass
- [ ] 4.4 Tune voxel size, keep, light from screen captures; bake into the scene builder
- [ ] 4.5 Check at least 66 fps for 30 seconds
- [ ] 4.6 Hand over for manual test by the wearer; record feedback
