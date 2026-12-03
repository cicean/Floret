# Tasks

## 1. Sound generation (pure, in `Floret.Core`)

- [x] 1.1 `SoundSynth`: drone, band-passed rising noise, sub hit, piano-like note, pop, sweep, blip helpers with seeded randomness
- [x] 1.2 Compose `MatrixEntry`, `MatrixAmbient`, `MinecraftEntry`, `MinecraftAmbient`, `HudEntry`
- [x] 1.3 Edit-mode tests: not silent, peak ≤ 1, near-zero start and end, deterministic by seed, expected lengths

## 2. Playback

- [x] 2.1 `FilterDefinition`: add `entryClip`, `ambientClip` and a sound profile enum (None, Hud, Matrix, Minecraft)
- [x] 2.2 `FilterController`: raise `FilterChanged` (including raw view = no filter)
- [x] 2.3 `FilterAudio`: generate clips at start, debounce 0.5 s, entry one-shot, two crossfading ambient loop sources, stop on raw view, pause on app pause
- [x] 2.4 Master volume, mute stored in `PlayerPrefs`; `HudTypeSound` obeys the same mute; mute = right thumbstick click

## 3. Wiring

- [x] 3.1 `FloretSceneBuilder`: add `FilterAudio`, set profiles on HUD, Matrix and Minecraft assets; regenerate the scene
- [x] 3.2 Edit-mode tests pass (50/50); Quest build still to do

## 4. Device tuning

- [ ] 4.1 Switch between all filters on the headset: check entry timing against the Matrix build-up, loudness, no clicks at loop seams, no dropouts
- [ ] 4.2 Tune constants in `SoundSynth` and `FilterAudio` by ear; optionally try user clips through the override slots
- [ ] 4.3 Update CHANGELOG
