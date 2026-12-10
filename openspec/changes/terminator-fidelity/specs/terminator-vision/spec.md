# Spec Delta

## MODIFIED Requirements

### Requirement: Outline follows the edge
The outline of a scanned target SHALL be one thin, continuous, smooth closed line that follows the target's real edge. It SHALL be solid where the edge is visible and dashed only where the line lies inside the silhouette of a nearer target.

#### Scenario: Smooth line
- **WHEN** a target is outlined
- **THEN** the line has no loops and no sharp turns: along the line the direction changes by less than 12 degrees per 1 % of its length (corners of the object excepted)

#### Scenario: On the edge
- **WHEN** a target is outlined
- **THEN** for at least 80 % of its length the line is within 2 % of the target's box size of the target's edge in the picture

#### Scenario: Settles over detections
- **WHEN** the target is detected again
- **THEN** the line moves towards the new shape by half the difference, so it does not jump between detections

#### Scenario: Overlapping boxes do not dash
- **WHEN** the boxes of two targets overlap but their silhouettes do not
- **THEN** the outline of neither target is dashed

#### Scenario: Pen follows the line
- **WHEN** the outline is traced
- **THEN** the bright pen point travels along the line itself, from the topmost point clockwise

## ADDED Requirements

### Requirement: Person detection latency
Detection of a person SHALL take no more than about 250 ms per update on the headset, with the frame rate at least 66, and the outline of a person walking at 1 m/s SHALL trail the person by less than half the person's width.

#### Scenario: Budget
- **WHEN** a person is in view and no scan is running
- **THEN** the debug log shows no more than 300 ms per detection and at least 66 fps over 30 s

#### Scenario: Pose is occasional
- **WHEN** a body scan or head analysis runs
- **THEN** the pose model runs on the person's crop at the start of the scan and then at most every 1.5 s, and adds at most 80 ms to an update

### Requirement: Face mesh fitted to the captured face
The head analysis SHALL build its mesh from the landmarks of the frozen capture: jaw line and cheeks as the outer edge, the mouth opening as the hole, drawn progressively from the chin. If no face can be found it SHALL fall back to a template fitted by the pose keypoints.

#### Scenario: Follows the face
- **WHEN** the capture contains a face wider than 24 px
- **THEN** the hole of the mesh lies on the mouth and the outer edge follows the jaw, not a fixed ring

#### Scenario: Fallback
- **WHEN** no face can be found
- **THEN** the template mesh is drawn, turned and scaled by the eye line and nose position

### Requirement: Search mode
When nothing has been scanned for 1 s the HUD SHALL show search mode: a grid at the lower right that grows from a small patch to about 12 x 11 cells in 0.3 s; one bright horizontal and one bright vertical line that jump to a new place inside the grid about every 0.1 s; a translucent grey disc with a thin cross that hops to a new place about every 0.25 s; the text `TARGET NOT ACQUIRED` and `SCAN MODE` with five refreshing numbers at the top right; and `SEARCH MODE` with a blinking square at the lower left.

#### Scenario: Appears when idle
- **WHEN** no target has been scanned for 1 s
- **THEN** the grid starts to grow, the lines and the disc start to move, and the texts type in

#### Scenario: Scan lines move
- **WHEN** search mode is on
- **THEN** both lines change place at least 8 times a second and always stay inside the grid

#### Scenario: Acquire
- **WHEN** a target starts to be scanned
- **THEN** the disc moves onto the target within 0.3 s, the caption reads `TARGET ACQUIRED`, and search mode ends

#### Scenario: Looks at things the model does not know
- **WHEN** the view holds only things the detector does not recognise
- **THEN** search mode stays on and the filter does not look idle

### Requirement: No overlapping pages
While any target scan shows, the standing pages SHALL fade out within 0.3 s and return when the scan ends.

#### Scenario: Fade
- **WHEN** a body scan, an object scan or a head analysis starts
- **THEN** the standing `CRITERIA`, `ANALYSIS` and number-column pages are hidden, so the scan's own tables are not overprinted

### Requirement: Outline does not shake
A target that does not move SHALL have an outline that does not move by more than 0.3 % of its box size between two consecutive frames; a moving target's outline SHALL move with it (locked in the room) and only its change of shape is filtered.

#### Scenario: Still target
- **WHEN** a target stands still for 5 s
- **THEN** no point of its outline moves by more than 0.3 % of the box size from one frame to the next

#### Scenario: Noise does not reach the screen
- **WHEN** a new detection of a still target differs from the shown shape by less than 1 % of the box size
- **THEN** the shown outline does not change

### Requirement: The face analysis answers a question
After a head capture the HUD SHALL carry on from the mesh to a read-out of what the face is doing and a database match, in the order: image enhancement (blocks resolve into the sharp capture, with `HUE1 SATU BALN CONT SHRP BLUR` numbers running), mesh analysis, read-outs (`SPEECH`, `EXPRESSION`, `GAZE`, `MOTION`), `QUERYING DATABASE` with a progress of dots, a typed `MATCH CRITERIA` profile with `PERCENTAGE MATCH` and `IDENT POSITIVE`, and `TARGET ACQUIRED`. The name and profile come from a fixed list of made-up entries chosen by the target's id, so the same person gets the same profile.

#### Scenario: Enhancement
- **WHEN** the head is captured
- **THEN** the picture first shows as blocks and becomes sharp within 0.6 s while the enhancement numbers run

#### Scenario: Read-outs
- **WHEN** the mesh is complete
- **THEN** `SPEECH`, `EXPRESSION`, `GAZE` and `MOTION` are typed beside it; with the landmark model they follow the real mouth opening and eye line

#### Scenario: Database match
- **WHEN** the query ends
- **THEN** the profile is typed row by row with `PERCENTAGE MATCH`, `IDENT POSITIVE` and a blinking square appear, and `TARGET ACQUIRED` stays over the picture for 1 s before the view returns

#### Scenario: Same person, same profile
- **WHEN** the same tracked person is analysed twice
- **THEN** the same name and profile are shown

### Requirement: Colours follow the film
The filter's picture SHALL be the film's red and the HUD SHALL use the film's colours: picture mid-tones with a mean colour within 12 of (130, 37, 35) on each channel and a hue between -2 and +10 degrees; main text pale cyan-grey within 15 of (168, 198, 193); outlines, frames and thin grids warm white within 15 of (240, 232, 228); mesh and grids on black light cyan within 15 of (160, 185, 191).

#### Scenario: Picture
- **WHEN** a phone cast of the filter is measured by pixel bucketing
- **THEN** the mid-tone mean and hue are within the limits above

#### Scenario: Text
- **WHEN** the pale text pixels of the cast are measured
- **THEN** their mean is within the limit of the film's text colour
