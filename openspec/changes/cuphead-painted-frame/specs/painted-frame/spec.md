# Spec Delta

## Purpose

Defines the "painted frame" look of the Cuphead filter: the whole view reads as one painted frame of a 1930s cartoon, produced by an image-wide pipeline on the device, with no recognition and no per-object overlays.

## ADDED Requirements

### Requirement: Offline and without recognition
The look SHALL be produced entirely on the headset: the filter SHALL NOT use the network, and SHALL NOT run object, person or scene detection, and SHALL NOT use auto exposure (fixed gain).

#### Scenario: No network
- **WHEN** the headset has no network connection
- **THEN** the filter works exactly the same

### Requirement: One painted picture
The Cuphead filter SHALL render the view as one picture in which textures are merged into painted colour shapes that follow edges, edges are drawn as thick steady black pen lines, colours come from the vintage palette, and paper and film effects lie over everything. The same image-wide processing SHALL apply everywhere the camera sees.

#### Scenario: Room with a cup and a plant
- **WHEN** the wearer looks at a room with a cup on a table and a plant
- **THEN** the cup, table and plant all show the same painted treatment: flat brush-like colour shapes, a thick black outline and the same palette, with nothing added to individual objects

### Requirement: Detail follows structure
The painting SHALL keep the structure of the scene: outlines of objects stay sharp while surface texture and sensor noise are merged into larger colour shapes.

#### Scenario: Carpet
- **WHEN** the wearer looks at a textured carpet
- **THEN** the carpet shows a few painted colour patches, not speckle

### Requirement: Full field of view with a film-cel frame
The effect SHALL cover the whole field of view at all times. Where the camera does not see, the view SHALL show a soft wash of the neighbouring colours that darkens into a film-frame vignette, so that the corners are treated like a vintage cartoon cel and no visible seam or patch separates a differently looking middle from the surround.

#### Scenario: Looking around
- **WHEN** the wearer looks around the room for 30 seconds
- **THEN** the whole view stays in the painted look and the wearer does not perceive a patch of different quality in the middle

### Requirement: Calm in time
Between consecutive camera frames the result SHALL change only because the scene changed: pixels SHALL NOT flip between colour shapes because of sensor noise. For a still scene the share of pixels that change strongly between frames 0.1 s apart SHALL stay below 0.3%, measured on headset screen recordings.

#### Scenario: Still scene
- **WHEN** the wearer holds still and looks at a static scene for 8 seconds
- **THEN** the measured share of strongly changing pixels between frames 0.1 s apart is below 0.3%

### Requirement: Original style mix
The look MAY mix styles of 1920s to 1940s American studio animation, and SHALL NOT reproduce existing characters, logos or recognisable trademarked designs.

#### Scenario: Review
- **WHEN** the shipped look is reviewed
- **THEN** no character, logo or trademarked design appears; the look comes only from the app's own filters and palette

### Requirement: Performance and privacy
The filter SHALL hold at least 66 frames per second on a Quest 3 with the painted-frame pass on. Camera images SHALL be processed only on the device and SHALL NOT be stored or sent.

#### Scenario: Frame rate
- **WHEN** the filter has been active for 30 seconds
- **THEN** the debug readout shows at least 66 fps in every 4-second window
