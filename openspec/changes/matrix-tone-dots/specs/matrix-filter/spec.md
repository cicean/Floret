# Spec Delta

## Purpose

Adds a tone-dot look for very near surfaces and for areas without usable depth, so close faces and bodies show light and shade as fine green dots. Applies to the Matrix filter only.

## ADDED Requirements

### Requirement: Tone dots where depth is missing or the surface is near
Where the measured depth is missing or unstable, or the surface is nearer than about 1.2 m, the filter SHALL draw fine green dots in place of code. The chance of a dot SHALL follow the local brightness of the camera picture after a local contrast stretch, so lit areas are dense and shaded areas are nearly black. The filter SHALL NOT detect people, faces or animals to decide this.

#### Scenario: Face up close
- **WHEN** a person stands within 1 m, facing the wearer
- **THEN** the face and body show as dense dots on lit parts and sparse dots in shadow, so the form of the face can be read, on a dark ground

#### Scenario: Depth missing on a person
- **WHEN** a person moves in view and the depth has no data on them
- **THEN** they are still drawn in tone dots, and no code, box or mask is drawn on or around them

### Requirement: Dots get finer when nearer
Dot size SHALL decrease as the surface gets nearer, down to about one screen pixel at close range.

#### Scenario: Stepping closer
- **WHEN** the wearer moves from 1.5 m to 0.6 m from a person
- **THEN** the dots become finer and more facial detail can be read

### Requirement: Smooth change between code and dots
The change between code and dots SHALL be a smooth blend in distance and in depth confidence, SHALL NOT flicker when the depth flickers, and SHALL NOT draw both strongly on the same pixel.

#### Scenario: Walking towards a wall
- **WHEN** the wearer walks up to a wall until it is within the near range
- **THEN** the code on it gives way to dots without a visible jump

### Requirement: Background rain stays
Surfaces with good depth beyond the near range SHALL keep the surface rain of the Matrix filter, so a dot figure can stand in front of rain.

#### Scenario: Person in front of a wall
- **WHEN** a person stands 1 m in front of a wall
- **THEN** the person is drawn in dots and the wall behind keeps its falling code

### Requirement: Dots stay within the frame budget
The dot layer SHALL NOT take the filter below the frame rate required by the surface look, and SHALL NOT store or send any camera frame.

#### Scenario: Frame rate
- **WHEN** a person stands close for 30 seconds
- **THEN** the debug readout stays at or above the surface look's required fps
