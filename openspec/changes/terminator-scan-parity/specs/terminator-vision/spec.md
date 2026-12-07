# Spec Delta

## MODIFIED Requirements

### Requirement: Sequential object scan
While the Terminator filter is on, the HUD SHALL scan every detected target (objects, people and animals) one at a time. The first target scanned SHALL be the one nearest the screen centre, each next one the unscanned target nearest the screen centre, so the scan spreads outward from the centre. Objects get a thin white contour of their silhouette, solid where the edge is visible and dashed where it is hidden behind a nearer object, a label `VISUAL: MODEL <number> <NAME>` and an `ANALYSIS: MATCH:` table. Living things get the presentations defined below.

#### Scenario: Centre first, then outward
- **WHEN** four targets are in view at 5, 12, 20 and 30 degrees from the screen centre
- **THEN** they are scanned in that order, one at a time, never two at once

#### Scenario: The centre is the screen centre
- **WHEN** the wearer turns their head so that a different target is now nearest the centre
- **THEN** the next target scanned is the unscanned one nearest the new centre

#### Scenario: Not rescanned straight away
- **WHEN** every target in view has been scanned
- **THEN** none is scanned again for 6 s, and a newly appearing target is scanned at once

#### Scenario: Target lost mid-scan
- **WHEN** the scanned target leaves the view for 0.5 s
- **THEN** its presentation stops and the scan moves to the next target

## ADDED Requirements

### Requirement: Near living thing body scan
When the scanned target is a person or an animal that is near, the HUD SHALL show a white silhouette of its body, sweep a scan band from the top of the silhouette to its bottom over about 3 s, lay a warped wire grid over each body part as the band passes it, and show body text pages and a `CRITERIA` table filling row by row, finishing with `ASSESSMENT COMPLETE`.

#### Scenario: Near rule
- **WHEN** a living thing's box is at least 55 % of the view height
- **THEN** it gets the body scan; it does not flip back to the far presentation unless its box falls below 40 % of the view height

#### Scenario: Silhouette
- **WHEN** a near body scan starts
- **THEN** a thin white contour of the body's segmentation mask is traced within 1 s

#### Scenario: Sweep and grids
- **WHEN** the scan band reaches the head band, torso, an arm or a leg
- **THEN** a wire grid of at least 8 by 6 cells, with lines thinner than 2 px, appears over that part and stays until the scan ends

#### Scenario: Text pages
- **WHEN** the band is moving down the body
- **THEN** the pages `DEGREE ABSOLUTE`, `CHECKSUM`, `EXTRAPOLATION LEVEL`, `GRID PRECISION MODE`, `Z-BUFFER ACCURACY MODE` and `ALL MEASUREMENTS SET` type in, in that order, and the criteria table adds one row every 0.25 s

#### Scenario: Animals
- **WHEN** the near target is an animal
- **THEN** it gets the same body scan, with the species name in the label

### Requirement: Far moving living thing head analysis
When the scanned target is a person or an animal that is not near and is moving, the HUD SHALL show `MOTION SELECT`, jump a zoom rectangle onto its head region, enlarge the rectangle to a magnified live view, show the caption `ANALYSIS`, build a triangle mesh over the face region and show `MAGNIFICATION`, `PROCESSING` and `RESOLUTION` number columns.

#### Scenario: Moving rule
- **WHEN** a far target's box centre moves more than 4 % of the view width per second over 0.5 s
- **THEN** the head analysis starts, within one detection update

#### Scenario: Magnify
- **WHEN** the head analysis starts
- **THEN** the zoom rectangle shows a magnified live crop of the head region and grows to about 45 % of the view width within 1 s

#### Scenario: Mesh
- **WHEN** the zoom rectangle has grown
- **THEN** a triangle mesh of at least 140 triangles is drawn over the face region, from the chin round to the lips, in about 1.5 s, and stays until the analysis ends

#### Scenario: Not moving
- **WHEN** a far living thing is not moving
- **THEN** it gets only the plain target box and criteria table, as before

#### Scenario: Head region
- **WHEN** the target is a person
- **THEN** the head region is the top 15 % of its box clipped to its mask; for an animal it is the top 30 %

### Requirement: Animated edge instruments
The HUD SHALL show a compass rose whose cross rotates, a `✱` marker at the lower-left of the view that changes shape while an analysis or zoom is running, and a `■` cursor that blinks after captions.

#### Scenario: Compass moves
- **WHEN** the Terminator filter is on
- **THEN** the compass cross rotates about once every 12 s, with a fixed needle at N

#### Scenario: Marker during analysis
- **WHEN** a body scan or head analysis is running
- **THEN** the `✱` marker is visible and its tick marks change shape every 0.15 s; it is hidden otherwise

#### Scenario: Cursor
- **WHEN** a caption such as `ANALYSIS`, `MATCH` or `SEARCH MODE` is shown
- **THEN** a small square after it blinks at 2 Hz

### Requirement: Living-thing scan sound
The living-thing pages SHALL use the same typing clicks as other text, with the 30 clicks per second limit and the mute setting.

#### Scenario: Pages type
- **WHEN** a body page or the criteria table types in
- **THEN** a click plays per new character, at most 30 per second

### Requirement: Living thing false alarms
A living-thing scan SHALL start only after the target has been detected in two consecutive updates with a score of at least 0.5.

#### Scenario: Single spurious detection
- **WHEN** a person is detected in one update and not in the next
- **THEN** no body scan or head analysis starts

## REMOVED Requirements

### Requirement: Person target frame
**Reason**: The film has no frame round a person and no `TARGET 001 / PERSON 89 %` label. Its only people presentations are the body scan and the framed magnified head view.
**Migration**: People are shown only by the near body scan and the far head analysis. The cream target frame, the `TARGET` and `PERSON` labels, the standing criteria table and the empty red zoom rectangle are no longer drawn.

## MODIFIED Requirements

### Requirement: Far moving living thing head analysis
When the scanned target is a person or an animal that is not near and is moving, and its head shows enough detail, the HUD SHALL show `MOTION SELECT`, jump a white-bordered zoom rectangle onto its head region, enlarge the rectangle to a magnified live view, show the caption `ANALYSIS`, build a triangle mesh over the face region and show `MAGNIFICATION`, `PROCESSING` and `RESOLUTION` number columns.

#### Scenario: Head detail
- **WHEN** the head region is at least 3.5 % of the camera image height (about 34 px of 960)
- **THEN** the head analysis may start; below that size nothing is drawn for the target

#### Scenario: No frame without detail
- **WHEN** a far moving person's head is too small to show detail
- **THEN** no frame, label or zoom rectangle is drawn for them

## MODIFIED Requirements (review round 3, 2026-12-07)

### Requirement: Far moving living thing head analysis
Renamed in effect to *far living thing head analysis*. When the scanned target is a person or an animal that is not near, the HUD SHALL magnify its head and analyse it: `MOTION SELECT`, a white-bordered zoom rectangle that jumps onto the head region and grows to a magnified live view, the caption `ANALYSIS`, a triangle mesh built over the face region, and `MAGNIFICATION`, `PROCESSING` and `RESOLUTION` number columns. The trigger is that the face cannot be seen well from where the viewer stands (the target is far, or small in the view): it does **not** depend on the target moving.

#### Scenario: Far target
- **WHEN** a confirmed person or animal is not near (box under 40 % of the view height after being near, 55 % to become near) and its head region is at least 1.2 % of the camera image height
- **THEN** it gets the head analysis, whether or not it moves

#### Scenario: Too small to show anything
- **WHEN** the head region is under 1.2 % of the camera image height
- **THEN** nothing is drawn for the target

The scenarios *Moving rule*, *Not moving* and *Head detail* (3.5 %) of the earlier text are replaced by the two above.

## MODIFIED Requirements (review round 4, 2026-12-07: capture, freeze, finish, return)

### Requirement: Far living thing head analysis
Re-read of the film (40.4–47.3 s) shows one continuous 7 s sequence. The HUD SHALL: (1) lock a small white-bordered rectangle on the head with `MOTION SELECT`; (2) **capture** the magnified head picture and **freeze** it, the rectangle growing and then staying fixed on the screen, not following the person any more; (3) type `ANALYSIS`, show `MAGNIFICATION` numbers and build a triangle mesh over the face region **on the frozen picture**; (4) fade the picture to black behind the mesh and hold the mesh alone for about 2.5 s while the right-hand number blocks keep refreshing; (5) then clear and go back to the main view. While this runs no other target is scanned, and the sequence is not interrupted if the person moves out of view or the detector loses them.

#### Scenario: Capture and freeze
- **WHEN** the zoom rectangle starts to grow
- **THEN** the magnified picture is a still capture, the rectangle stops following the person, and moving the head or the person does not change it

#### Scenario: Scanning pauses
- **WHEN** the head analysis is running
- **THEN** no other target is scanned and the standing HUD pages are hidden until it ends

#### Scenario: Not interrupted
- **WHEN** the person leaves the view or the detector loses them during the analysis
- **THEN** the analysis still runs to its end (about 7 s)

#### Scenario: Timeline
- **WHEN** the analysis runs
- **THEN** the rectangle is on the head for 0.3 s, grows to about 60 % of the view width (1.8 : 1) in 0.7 s, `ANALYSIS` is typed from 0.6 s, the mesh is drawn from 1.5 s to 3.2 s, the picture fades to black from 3.6 s, the mesh stays alone until 6.6 s and the view returns at 7.0 s

#### Scenario: Look
- **WHEN** the mesh is drawn
- **THEN** its lines are light cyan, thin, and at least 140 triangles

### Requirement: Head analysis freezes the picture we draw (review round 5)
While the head analysis runs, the filtered camera picture the app draws SHALL stand still (frozen on the last frame), no other target is scanned, and when the sequence ends everything runs again. The system's own passthrough at the edge of the view is not drawn by the app and keeps running.

#### Scenario: Frozen background
- **WHEN** the magnified head is captured
- **THEN** the feed behind it stops updating until the sequence ends, then resumes

#### Scenario: Size of the zoom rectangle
- **WHEN** the rectangle has grown
- **THEN** it is about 60 % of the view width, 1.8 : 1, with the crop about 1.3 times the head width (measured on the film: 54 % wide, about 1.9 : 1, face filling the frame; the app's view is 4:3, so a little wider)
