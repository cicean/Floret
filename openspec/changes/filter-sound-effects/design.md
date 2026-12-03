# Design

## Context

`FilterController` switches filters (A button) and already runs a Matrix entering effect (~2 s of columns building up). `HudTypeSound` synthesises clicks with `AudioClip.Create`. The reference audio could only be analysed numerically (loudness / pitch contour per second), not listened to, so the sounds below are modelled on those curves and on the well-known character of each source, and will need ear tuning on the headset.

## Decisions

**1. Synthesise, do not ship the originals.**
The Matrix music and Minecraft music are copyrighted. Generating the sounds avoids shipping them and keeps the APK small. Override slots (`entryClip`, `ambientClip` on `FilterDefinition`) let the user use any clip they own; leaving them empty uses the synthesised sound. The reference clips' audio is only analysed.

**2. `SoundSynth` (pure, in `Floret.Core`) builds float[] buffers.**
- `MatrixEntry(seconds=2.0)`: a saw/sine drone sweeping 45 → 110 Hz with amplitude rising (matches the clip's low rising drone), plus band-passed noise whose centre rises 300 → 3000 Hz (the "code build"), ends with a 0.35 s sub hit at 40 Hz with fast decay.
- `MatrixAmbient(seconds=12)`: low 55 Hz pad (two detuned sines, slow tremolo) with sparse 1.2–2.4 kHz blips (5 ms, random pitch from a seed) every 0.4–1.5 s; made loop-safe by starting and ending at zero amplitude with a crossfaded tail.
- `MinecraftEntry`: a 60 ms pitch-dropping thump + noise burst (block place) then three piano-like notes (C4, E4, G4 style arpeggio, additive sine with 1/n partials, 1.2 s decay, 140 ms apart).
- `MinecraftAmbient(seconds=40)`: a quiet looping bed built from 5–7 piano notes from a C major pentatonic set with long decays and gaps, so the loop seems like sparse game music (wide gaps avoid an obvious repeat).
- `HudEntry`: a 0.3 s rising sine sweep 400 → 1400 Hz with a short click.
All use a seeded `System.Random`, so tests are deterministic. Mono, 44.1 kHz. Total about 20 s of audio generated once at start-up; if generation took too long it could move to a background thread, but 20 s of simple DSP should take well under 100 ms.
- Alternative rejected: streaming loops from files (adds assets with licence questions).

**3. `FilterAudio` component.**
Subscribes to `FilterController.FilterChanged(FilterDefinition)`. On a change: after a 0.5 s debounce (last switch wins), fade the active ambient `AudioSource` to 0 over 0.3 s, play the new filter's entry on a one-shot source, start its ambient loop on a second source fading in over 0.8 s (starting after the entry's main body, so they do not clash). Two ambient sources alternate for crossfades. Entry uses `PlayOneShot`; ambient uses `loop = true`. The raw view stops all.
Pausing: when the app loses focus (`OnApplicationPause`), pause all sources.

**4. Volume and mute.**
`FilterAudio.Muted` and `FilterAudio.Master` (0.6 default); entry 0.8, ambient 0.35 relative; typing clicks keep their 0.25 and obey the same mute. Reading the headset's own volume is left to the system. Mute is a field in `PlayerPrefs` and toggled by a controller input chosen during implementation (a long-press of the existing button, or the thumbstick click) — it is the only open input question; if none is free, expose it in the debug readout menu.

**5. Matrix sound follows the entering effect.**
`MatrixRain` already knows the entering time (~2 s). `FilterAudio` plays the Matrix entry exactly when the filter is selected, so its 2 s build matches the column build-up; the sub hit lands at the end of the effect.

**6. Overrides.**
If a `FilterDefinition` has an `entryClip` or `ambientClip`, it replaces the matching synthesised clip. Override clips are played as is (no pitch change).

## Risks

- I could not listen to the references; first device pass needs tuning of pitches and levels (cheap: the constants live in `SoundSynth` and `FilterAudio`).
- Ambient loops may click at the seam; tested with a "start and end near zero" check.
- Audio on Quest may be muted by the system's passthrough settings; fail silently, log once.

## Implementation notes

- Switching rule as built: the entry sound plays at once (no debounce delay, so Matrix's build-up lines up with the visuals); a further switch cuts the previous entry immediately and starts the new one, so only the last filter's entry is heard.
- Mute: right thumbstick click, stored in `PlayerPrefs`.
