# Spec Delta

## Purpose

Defines the "Matrix" filter: a green look in which everything in view, people included, is drawn as code (0/1 on edges, mosaic on surfaces), with falling rain on top.

## ADDED Requirements

### Requirement: Green monochrome look
When the Matrix filter is active, the whole field of view SHALL be shown in a single green hue ramp from near-black shadows through saturated green to yellow-green highlights, evenly across the view and at all times, including while the head moves.

#### Scenario: Whole view green
- **WHEN** the Matrix filter is selected and the wearer turns their head quickly
- **THEN** the whole view stays green; no region shows natural colour or a visible window edge

### Requirement: Falling code around the wearer
The filter SHALL draw columns of falling glyphs that surround the wearer, fixed to the room's directions (not to the head), with a bright head glyph and a fading trail per column, columns of different speed and length, and a finer, dimmer second layer behind for depth.

#### Scenario: Rain is room-fixed
- **WHEN** the wearer turns their head
- **THEN** the rain stays where it was in the room and the view sweeps across it

#### Scenario: Columns vary
- **WHEN** the filter has been active for 5 seconds
- **THEN** columns fall at visibly different speeds and have visibly different trail lengths

### Requirement: Mosaic glyphs and binary digits together
The bold front layer SHALL use mosaic glyphs (5x7 pixel patterns with gaps between pixels) and the fine back layer SHALL use the binary digits 0 and 1.

#### Scenario: Two glyph kinds
- **WHEN** the Matrix filter is active
- **THEN** bold mosaic glyphs and fine 0/1 digits are visible at the same time

### Requirement: Rain reacts to the scene
Falling code SHALL be bolder where the camera sees bright parts of the scene and fainter where it sees dark parts. Neither the rain nor the scene code SHALL show a visible colour edge where the camera view ends.

#### Scenario: Bright window
- **WHEN** the wearer looks at a bright window or lamp in a dim room
- **THEN** the code over it is visibly brighter than over dark walls

#### Scenario: No edge
- **WHEN** the wearer looks around
- **THEN** no boundary is visible where the camera's view ends; only glyph brightness differs, never colour

### Requirement: Everything in view becomes code
Everything the camera sees, people included, SHALL be drawn as fine code: a stipple of small glyph dots whose density follows the picture's brightness, so a face, clothes or a wall read as continuous shaded surfaces made of dots, and dark areas stay dark. Object edges SHALL be drawn as thin glowing contour lines. No object, including people, SHALL receive a separate box, frame or block of digits.

#### Scenario: Person in view
- **WHEN** a person stands in view
- **THEN** their face, hair and clothes appear as shaded stipple of green glyph dots, with a glowing outline, the same treatment as any other object

#### Scenario: Streets and objects
- **WHEN** the wearer looks at a room or street
- **THEN** walls and floor are mostly dark with rows of fine dots where they are lit, and the edges of objects glow as thin lines

#### Scenario: No boxes
- **WHEN** a person stands in view with the Matrix filter active
- **THEN** no rectangle, box, zoom box or measurement table is drawn

### Requirement: Entering effect
When the Matrix filter is selected, columns SHALL start raining one after another over about 2 seconds.

#### Scenario: Selecting the filter
- **WHEN** the wearer switches to the Matrix filter
- **THEN** within 2 seconds the rain builds from nothing to full density

### Requirement: Switching and default
The Matrix filter SHALL be reachable with the existing filter-switch button, in the order HUD, Matrix, Pixel art, and the HUD filter SHALL remain the filter selected at launch.

#### Scenario: Cycling
- **WHEN** the wearer presses the filter-switch button repeatedly from launch
- **THEN** the filters appear in the order Matrix, Pixel art, HUD

### Requirement: Adaptive exposure, performance and privacy
The green look SHALL adapt to scene brightness like the Terminator look, the app SHALL keep at least 66 fps over 30 seconds with the Matrix filter active, and no camera frame SHALL be stored or sent.

#### Scenario: Frame rate
- **WHEN** the Matrix filter runs for 30 seconds with a person in view
- **THEN** the debug readout shows at least 66 fps

### Requirement: Faces are clearly visible
Where a person's face is detected, the filter SHALL raise the exposure of the code over the face and make its stipple denser, with a soft edge and without any box or outline, so the face (eyes, nose, mouth, hair line) can be recognised; contour lines and falling rain SHALL be weaker over the face. The rest of the view keeps its look.

#### Scenario: Face in view
- **WHEN** a person faces the wearer at about one to two metres
- **THEN** their face is drawn as an even, dense green stipple with visible shading, and the area around it keeps the sparse stipple and contour lines

#### Scenario: No face
- **WHEN** no person is detected
- **THEN** the view is unchanged from the global look
