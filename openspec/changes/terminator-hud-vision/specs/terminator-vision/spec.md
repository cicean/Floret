# Spec Delta

## Purpose

Defines how the HUD filter imitates the Terminator vision shown in the reference clip: red-monochrome look, procedural data HUD, and person targeting.

## ADDED Requirements

### Requirement: Red monochrome look
When the HUD filter is active, the whole field of view (camera feed and system passthrough periphery) SHALL be shown in a single red hue ramp from near-black shadows through saturated red to pink-white highlights.

#### Scenario: Look on the camera feed
- **WHEN** the HUD filter is selected
- **THEN** the filtered scene contains no neutral grey or other hues, and bright areas appear pink-white

#### Scenario: Periphery matches the feed
- **WHEN** the HUD filter is selected
- **THEN** the area outside the camera feed uses the same red ramp, with no visible colour step at the feed edge

### Requirement: Text-only overlay
The HUD overlay SHALL NOT draw a frame, corner brackets or backing panels. Its text SHALL be off-white, bold and upper case, with a thin dark shadow for legibility.

#### Scenario: No frame
- **WHEN** the HUD filter is selected
- **THEN** no outline, bracket or dark panel is visible; only text, tables, compass and grid appear on the picture

### Requirement: Refreshing data blocks
The HUD SHALL show blocks of number rows (groups of 6, 3 and 2 digits) whose values keep changing, with headings and phrases in the style of the reference clip.

#### Scenario: Numbers refresh
- **WHEN** a number table is visible for one second
- **THEN** at least five of its rows have changed value

#### Scenario: Pages change
- **WHEN** the HUD has been visible for 20 seconds
- **THEN** at least three different pages have been shown, each typing in over about one second, at different positions in the view

### Requirement: Compass and grid instruments
The HUD SHALL show a compass rose with eight direction labels at the left of the view, and a thin grid reticle at the top right on some pages.

#### Scenario: Compass visible
- **WHEN** the HUD filter is selected
- **THEN** a compass rose labelled N, NE, E, SE, S, SW, W, NW is visible at the left

### Requirement: Person targeting presentation
Where a person is detected, the HUD SHALL mark them with a cream box with corner ticks, a zoom box showing a magnified view of the head area, and a criteria table (HGHT, WGHT, NECK, SHLD, BACK, INSM, SLEV, CHST, COLR, BICP, TRIC, QUAD with numbers) whose values stay the same while that person keeps the same id.

#### Scenario: Person in view
- **WHEN** a person is detected
- **THEN** the cream box, the zoom box and the criteria table appear on that person

#### Scenario: Stable values
- **WHEN** the same person stays in view for 10 seconds
- **THEN** their criteria numbers do not change

#### Scenario: Zoom unavailable
- **WHEN** the camera texture is unavailable
- **THEN** the zoom box is hidden and the box and criteria table still show

### Requirement: Performance and privacy
The HUD filter SHALL keep the app at its target frame rate on Quest 3, and the zoom box SHALL NOT store or transmit any camera frame.

#### Scenario: Frame rate
- **WHEN** the HUD filter runs with a person in view
- **THEN** the debug readout shows at least 66 fps over 30 seconds

### Requirement: Uniform full-field filter that never drops out
The red look SHALL cover the whole field of view evenly at all times while the HUD filter is active, including while the wearer's head moves, with no visible rectangle where the camera image ends.

#### Scenario: Head movement
- **WHEN** the wearer turns their head quickly
- **THEN** the whole view stays red; no part shows natural colour

#### Scenario: No window edge
- **WHEN** the HUD filter is active and the wearer looks around
- **THEN** no region of the view is visibly darker or lighter than its surroundings because of where the camera image ends

### Requirement: Adaptive exposure
The red look SHALL adapt its exposure to the scene brightness, so a dim room and a lit room both show visible shadow detail and strong contrast.

#### Scenario: Lights on and off
- **WHEN** the room lights are switched off or on
- **THEN** within about two seconds the view returns to a similar overall brightness, without washing out to pink-white when bright or crushing to black when dim
