# Proposal

## Why

The three filters (HUD, Matrix, Minecraft) are silent except for the HUD's typing clicks. The reference clips have sound that is half of the mood. I measured the reference audio in the browser (loudness and pitch per second; I cannot listen to it):

| Clip | Audio found |
|---|---|
| `matrix effect/aad2d988…mp4` (52 s: dark start, sparse columns, dense code tunnel, big glyph numerals, end card) | Starts quiet and low (RMS 0.05, pitch falling from ~1 kHz to ~0.4 kHz), then a build-up in three steps to RMS 0.5 by 30 s with the dominant pitch dropping to a low drone (~430–800 zero-crossings per s). A rising, heavy, low drone with pulses. |
| `matrix effect/426d056e…mp4` (3.5 s code tunnel) | Constant loud mid-band noise/tone (RMS 0.19). A tunnel whoosh. |
| `matrix effect/视频2026-12-01_201121_223.mp4` (13 s) | Steady mid sound (RMS 0.11–0.20). |
| `matrix effect/b8975f0a…mp4`, `minecraft/视频2026-12-02_203226_475.mp4` | Silent (RMS 0.00). No sound to match. |
| `minecraft/fc1ed114…mp4` (28 s first-person) | Soft, even bed (RMS 0.04–0.08) with sparse events: ambient music and footsteps/blocks. |

Direction from the user: add Matrix movie-style music/sound effects (using the reference videos), and Minecraft game-style music/sound effects, **played when switching into a filter**.

## What Changes

- **Entry sound per filter**, played when the wearer switches into it, over the filter's entering effect:
  - **Matrix**: a ~2 s rising low drone with filtered-noise "code build" that ends in a sub hit as the rain is fully built, matching the clip's low rising drone.
  - **Minecraft**: a block-place "pop" and a soft three-note piano arpeggio.
  - **HUD**: a short power-up sweep (the typing clicks stay).
- **Ambient bed per filter**, looped quietly while the filter is on and crossfaded on switch:
  - Matrix: low drone pad with sparse data blips.
  - Minecraft: sparse soft piano notes from a pentatonic scale every 6–12 s, in the style of the game's calm music.
  - HUD: none (typing clicks and scan beeps are the sound).
- Switching: the old bed fades out in 0.3 s, the new entry plays; a switch that follows another within 0.5 s only plays the last one.
- **All sounds are synthesised in code** at start-up (no audio files). Each filter can optionally take its own `AudioClip` for entry and ambient (`FilterDefinition`), so the user can drop in a track they have the rights to; it replaces the synthesised sound.
- Master volume and a mute switch (reusing `HudTypeSound.Muted`, moved to one `FilterAudio` setting).
- Out of scope: shipping the clips' original audio or the films'/game's actual music (copyright; the reference audio is only analysed for character), spatial audio, sound for the raw view, sound keyed to the detected scene.

## Capabilities

### New Capabilities
- `filter-audio`: entry sound, ambient bed, switching rules, override clips, volume and mute.

### Modified Capabilities
<!-- `terminator-vision` typing sound stays as is; it is routed through the shared mute/volume. -->

## Impact

- Code: `FilterAudio` component (listens for filter changes, owns pooled `AudioSource`s and crossfade), pure DSP generators in `Floret.Core` (`SoundSynth`: drone, noise build, pop, piano note, sweep; tested for length, peak ≤ 1, not silent, deterministic), `FilterDefinition` gets `entryClip`, `ambientClip`, `entryProfile`/`ambientProfile`; `FilterController` raises a filter-changed event; `HudTypeSound` shares the mute; `FloretSceneBuilder` adds the component and sets the profiles; edit-mode tests.
- Performance: synthesis once at start-up (about 20 s of mono audio, under 2 MB), no per-frame cost.
- Privacy: no microphone, nothing recorded or sent.
