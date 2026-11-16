# Passthrough camera access (task 2.1)

Source: installed package source, `com.meta.xr.mrutilitykit@209.0.0`
(`Core/Scripts/PassthroughCameraAccess.cs`) and `com.meta.xr.sdk.core@209.0.0`.

## Choice

Use `Meta.XR.PassthroughCameraAccess` (a MonoBehaviour from MRUK 209). No fallback camera API is needed.

- Gives a `Texture` (`GetTexture()`) and can assign it into a material each frame (`TargetMaterial`, optional `TexturePropertyName`, default `_MainTex`).
- Left or right RGB camera, `RequestedResolution` default 1280x960, `MaxFramerate` default 60 (set only while disabled).
- State properties: `IsPlaying` (has received a frame), `IsUpdatedThisFrame`, `CurrentResolution`, `Intrinsics`.
- `IsSupported` (static) is true on Quest 3 / 3S / VR Glasses with Horizon OS version >= 74; in the editor only over Link.

## Requirements

- Android permission `horizonos.permission.HEADSET_CAMERA` (`OVRPermissionsRequester.PassthroughCameraAccessPermission`) in the manifest and granted at runtime.
- Project config: `isPassthroughCameraAccessEnabled = true` and passthrough support enabled in `OculusProjectConfig`.
- The component checks the permission when enabled and waits for it (coroutine), so a denied permission leaves `IsPlaying` false.
- OS requirement: Horizon OS >= 74 (from `IsSupported`). Not yet confirmed against the headset's installed OS version.
