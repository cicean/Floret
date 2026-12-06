# Spec Delta

## Purpose

Defines the "Cuphead" filter: the whole view redrawn as a 1930s hand-drawn cartoon with flat cel fills, black ink outlines, painted paper texture, old-film effects and a constantly re-drawn "boil".

## ADDED Requirements

### Requirement: Cel-shaded flat fills
When the Cuphead filter is active, surfaces in view SHALL be drawn with flat fills of at most four brightness tones each, with fine photographic detail and noise removed, while keeping the real scene's hue so objects stay recognisable. Colours SHALL be pulled to a faded, warm vintage palette (no neon or very saturated colours).

#### Scenario: Wall with a gradient
- **WHEN** the wearer looks at a wall lit by a lamp, so that its brightness falls off smoothly
- **THEN** the wall shows two to four visible flat bands instead of a smooth gradient

#### Scenario: Colour stays recognisable
- **WHEN** the wearer looks at a red object on a white table
- **THEN** the object reads as a faded red and the table as a warm cream

### Requirement: Hand-inked black outlines
The filter SHALL draw black outlines along the edges of objects and between tone bands of strong contrast. Line width and continuity SHALL vary along the line (thick and thin, small breaks), so the lines look hand-inked and not like a uniform computer edge filter. Flat, edge-free areas SHALL stay free of lines.

#### Scenario: Object edge
- **WHEN** the wearer looks at a cup on a table
- **THEN** the cup's silhouette is outlined in black with visibly varying line width

#### Scenario: Plain wall
- **WHEN** the wearer looks at a plain wall with no edges
- **THEN** no outlines are drawn on it (apart from film scratches and dust)

### Requirement: Painted paper texture
Fills SHALL carry a procedural paper and gouache brush texture (low-contrast mottling and grain) that is fixed to the room's directions, not to the head, so it does not swim when the head turns.

#### Scenario: Turning the head
- **WHEN** the wearer turns their head
- **THEN** the texture stays on the same parts of the room and the view sweeps across it

### Requirement: Old-film look
The filter SHALL add fine film grain, occasional dust specks, thin vertical scratches, a slight overall brightness flicker, and a dark vignette at the edges of the view.

#### Scenario: Film effects visible
- **WHEN** the filter has been active for 5 seconds
- **THEN** grain, at least one scratch or dust speck, and a faint flicker have been visible, and the edges of the view are darker than the centre

### Requirement: Boil animation
Outline wobble, texture and grain SHALL be re-drawn about 12 times a second (stepped, not smoothly morphing), so a still scene visibly shimmers in the manner of hand-drawn animation, while the underlying scene still follows the real world at the display rate.

#### Scenario: Still scene
- **WHEN** the wearer holds still and looks at a static scene for 2 seconds
- **THEN** outlines visibly jitter in small steps and the grain changes about 12 times a second, while the objects do not move

### Requirement: Full view, one picture
The effect SHALL cover the whole field of view at all times as one continuous picture: no region showing the unfiltered passthrough, and no visible frame or seam where the camera picture ends. Colour, paper texture and film effects SHALL be the same everywhere; detail and ink MAY fade gradually towards the edges of the view.

#### Scenario: Turning the head quickly
- **WHEN** the wearer turns their head quickly
- **THEN** the whole view stays in the cartoon look

### Requirement: Filter order and switching
The Cuphead filter SHALL be the fourth filter in the cycle (HUD, Matrix, Minecraft, Cuphead), reached with the existing switch button, after which the cycle wraps to the first filter.

#### Scenario: Cycle
- **WHEN** the wearer presses the switch button while Minecraft is active
- **THEN** Cuphead becomes active; pressing it again returns to HUD

### Requirement: Frame rate and privacy
The filter SHALL hold at least 66 frames per second on a Quest 3. The camera picture SHALL be used only on the GPU for drawing; it SHALL NOT be stored or sent, and the filter SHALL NOT require any permission beyond those already used.

#### Scenario: Frame rate
- **WHEN** the Cuphead filter has been active for 30 seconds
- **THEN** the debug readout shows at least 66 fps in every 4-second window

### Requirement: Reference palette
The flat tones SHALL follow the reference footage: dark plum shadows, mauve-brown and terracotta mid tones, tan and cream highlights, with the real hue of the scene kept as muted pastel colour (blues, greens and reds stay recognisable), never neon.

#### Scenario: Colourful object
- **WHEN** the wearer looks at a green plant or a blue screen
- **THEN** it shows as a muted green or blue inside the flat tone bands, not as plain orange

### Requirement: Old-TV stripes
The whole view SHALL carry fine horizontal scan lines and up to two long thin vertical scratch lines at a time, re-drawn about 8 times a second, over the whole field of view.

#### Scenario: Stripes visible
- **WHEN** the filter has been active for 5 seconds
- **THEN** scan lines are visible over the entire view and at least one long vertical line has appeared

### Requirement: Cuphead music
Switching to the Cuphead filter SHALL start generated 1930s ragtime-style piano music that loops without a click, with a short needle-drop flourish if the music is not yet rendered; the existing mute control SHALL silence it, and leaving the filter SHALL fade it out.

#### Scenario: Music on switch
- **WHEN** the wearer switches to the Cuphead filter with sound on
- **THEN** ragtime piano music plays and loops until another filter is selected or sound is muted
