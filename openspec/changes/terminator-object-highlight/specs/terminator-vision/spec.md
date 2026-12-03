# Spec Delta

## ADDED Requirements

### Requirement: Gaze object highlight
When the wearer keeps looking at a detected non-person object, the HUD SHALL draw a thin white silhouette outline around it, solid where the edge is strong and dashed where it is weak, and show a label `VISUAL: MODEL <number> <NAME>` under it and an `ANALYSIS: MATCH:` table beside it.

#### Scenario: Looking at an object
- **WHEN** the view centre stays inside a detected object's box for 0.5 s
- **THEN** a white outline draws on around the object within 0.4 s, with the visual label and analysis table

#### Scenario: Outline follows the object
- **WHEN** the wearer moves their head while the object stays where it is
- **THEN** the outline stays on the object in the room, with no more than 0.2 s lag

#### Scenario: Looking away
- **WHEN** the view centre leaves the object for more than 0.4 s
- **THEN** the outline, label and table fade out within 0.25 s

#### Scenario: One object at a time
- **WHEN** two detected boxes overlap at the view centre
- **THEN** only the smaller box's object is highlighted

#### Scenario: Names are stable
- **WHEN** the same tracked object is highlighted twice within a minute
- **THEN** it shows the same model number and the same table values after the table settles

### Requirement: Scan sequence text
While an object is held the HUD SHALL show a `SCAN LEVEL` counter that counts up, type the label in with the typewriter reveal, fill the table, and finish with `ASSESS: SUITABLE`.

#### Scenario: Sequence
- **WHEN** an object highlight starts
- **THEN** the counter appears first, then the label types in, then the table fills, then `ASSESS: SUITABLE` appears, in under 2 s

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
The detector SHALL report non-person objects with their class, so they can be highlighted. People SHALL keep the zoom box and criteria table, not the outline.

#### Scenario: Person versus object
- **WHEN** a person and a chair are both in view
- **THEN** the person gets the zoom box; only the chair can get the white outline

### Requirement: Outline performance
Highlighting SHALL hold at least 66 fps over 30 seconds on Quest 3 with detection running.

#### Scenario: Frame rate
- **WHEN** an object is highlighted
- **THEN** the debug readout shows at least 66 fps over 30 seconds
