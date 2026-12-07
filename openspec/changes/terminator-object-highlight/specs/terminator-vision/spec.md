# Spec Delta

## ADDED Requirements

### Requirement: Sequential object scan
While the Terminator filter is on, the HUD SHALL scan detected non-person objects one at a time, in a sweeping order, and for each object trace a thin white outline of its contour, solid where the edge is visible and dashed where it is occluded, and show a label `VISUAL: MODEL <number> <NAME>` under it and an `ANALYSIS: MATCH:` table beside it. When the object is finished the scan SHALL move to the next object.

#### Scenario: Objects are scanned one after another
- **WHEN** three detected objects are in view
- **THEN** they are scanned one at a time, each for about 2.4 s, never two at once, the first being the one nearest the view centre and each next one the nearest unscanned object to the one just finished

#### Scenario: Outline is traced
- **WHEN** an object's scan starts
- **THEN** its outline is drawn round the object like a pen over about 0.8 s, held about 0.35 s and faded within 0.25 s, while the label and table keep typing

#### Scenario: Occluded parts are dashed
- **WHEN** part of the scanned object is hidden behind a nearer object
- **THEN** the outline along that hidden part is dashed and the rest is solid

#### Scenario: Outline follows the object
- **WHEN** the wearer moves their head while the outline shows
- **THEN** the outline stays on the object in the room, with no more than 0.2 s lag

#### Scenario: Not rescanned straight away
- **WHEN** every object in view has been scanned
- **THEN** none is scanned again for 6 s, and a newly appearing object is scanned at once

#### Scenario: Object lost mid-scan
- **WHEN** the scanned object leaves the view for 0.5 s
- **THEN** its outline, label and table stop and the scan moves on to the next object

#### Scenario: Nothing to scan
- **WHEN** no non-person object is detected
- **THEN** no outline, label or table is shown and the page text stays as it is

#### Scenario: Names are stable
- **WHEN** the same tracked object is scanned twice within a minute
- **THEN** it shows the same model number and the same table values after the table settles

### Requirement: Scan sequence text
For each scanned object the HUD SHALL show a `SCAN LEVEL` counter that counts up, type the label in with the typewriter reveal, fill the table row by row, and finish with `ASSESS: SUITABLE`.

#### Scenario: Sequence
- **WHEN** an object's scan starts
- **THEN** the counter appears first, then the label types in, then the table fills, then `ASSESS: SUITABLE` appears, in about 2.4 s, before the scan moves on

### Requirement: Typing sound
The HUD SHALL play a short teletype click for each character as text types in, rate-limited to 30 per second, and a soft beep when an analysis table completes. The sound SHALL be generated in code, be limited to a low volume, and be mutable.

#### Scenario: Click per character
- **WHEN** a text block types in
- **THEN** a click plays with each new character, at most 30 per second

#### Scenario: Refresh is silent
- **WHEN** a number table only refreshes its values
- **THEN** no click plays

#### Scenario: Muted
- **WHEN** sound is muted
- **THEN** nothing plays and typing still shows

### Requirement: Objects are detected, not only people
The detector SHALL report non-person objects with their class, so they can be scanned. People SHALL keep the zoom box and criteria table, not the outline.

#### Scenario: Person versus object
- **WHEN** a person and a chair are both in view
- **THEN** the person gets the zoom box; only the chair can get the white outline

### Requirement: Outline performance
Scanning SHALL hold at least 66 fps over 30 seconds on Quest 3 with detection running.

#### Scenario: Frame rate
- **WHEN** objects are being scanned
- **THEN** the debug readout shows at least 66 fps over 30 seconds
