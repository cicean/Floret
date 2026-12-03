# Spec Delta

## ADDED Requirements

### Requirement: Entry sound on switching
When the wearer switches into a filter, the app SHALL play that filter's entry sound once: for Matrix a rising low drone with a code-build noise of about 2 s ending in a low hit, for Minecraft a block-place pop followed by a soft three-note arpeggio, for HUD a short rising power-up sweep.

#### Scenario: Switch to Matrix
- **WHEN** the wearer switches to the Matrix filter
- **THEN** the Matrix entry plays once, lasts about 2 s and ends together with the rain's entering effect

#### Scenario: Switch to Minecraft
- **WHEN** the wearer switches to the Minecraft filter
- **THEN** the pop and the three-note arpeggio play once

#### Scenario: Rapid switching
- **WHEN** the wearer presses switch twice within 0.5 s
- **THEN** only the entry of the final filter plays

### Requirement: Ambient bed
While Matrix or Minecraft is active, a quiet looping ambient sound SHALL play: a low drone with sparse data blips for Matrix, sparse soft piano notes for Minecraft. HUD SHALL have no ambient bed. The bed of the previous filter SHALL fade out within 0.3 s of a switch, and the new bed SHALL fade in over about 0.8 s.

#### Scenario: Crossfade
- **WHEN** the wearer switches from Matrix to Minecraft
- **THEN** the Matrix bed is silent within 0.3 s and the Minecraft entry then bed play, with no overlap of both beds

#### Scenario: Raw view
- **WHEN** the wearer switches to the raw view
- **THEN** all filter sounds stop within 0.3 s

### Requirement: Generated, replaceable sound
All default sounds SHALL be generated in code, without audio files. A filter MAY name its own entry and ambient clips, which then replace the generated ones.

#### Scenario: Override
- **WHEN** a filter definition has an entry clip assigned
- **THEN** that clip plays on entering the filter instead of the generated entry

#### Scenario: Generated sounds are valid
- **WHEN** the generators run
- **THEN** each buffer is not silent, never exceeds full scale, starts and ends near zero, and the same seed gives the same buffer

### Requirement: Volume and mute
The sounds SHALL be limited to a moderate level, and a mute setting SHALL silence all filter sounds including the HUD typing clicks, and be remembered between runs.

#### Scenario: Muted
- **WHEN** mute is on and the wearer switches filters
- **THEN** nothing plays and the visual switch is unaffected

### Requirement: Privacy and performance
Sound SHALL NOT use the microphone or record or send anything, and generating the sounds SHALL not cause a visible frame drop at start-up or switching.

#### Scenario: Frame rate
- **WHEN** the wearer switches filters repeatedly
- **THEN** the debug readout stays at 66 fps or higher
