# Spec Delta

## Purpose

Defines the "Minecraft" filter: the real room rebuilt as a world of real 3D cubes from depth, coloured from the camera, in Minecraft style. It replaces the Pixel art filter.

## ADDED Requirements

### Requirement: Real 3D cube world
When the Minecraft filter is active, every visible surface SHALL be drawn as cubes of one fixed size (about 8 cm) on a grid fixed to the room, at the surface's true distance from the wearer (measured by the headset's depth sensing), so that walls, floors, furniture and objects are built of cubes. The wearer SHALL see the cube faces with correct perspective: moving the head SHALL change which faces of a cube are visible and shift near cubes against far cubes.

#### Scenario: Desk and laptop
- **WHEN** the wearer looks at a laptop on a desk and moves their head sideways
- **THEN** the desk and laptop appear as stacks of cubes, near cubes shift against far cubes, and side faces of cubes appear and disappear

#### Scenario: Far background
- **WHEN** the wearer looks at a wall or window beyond the depth sensor's range
- **THEN** it is also drawn as cubes (at a clamped distance), not as the plain passthrough

### Requirement: Full view
The effect SHALL cover the whole field of view at all times with no unfiltered region and no picture edge.

#### Scenario: Turning the head
- **WHEN** the wearer turns their head quickly
- **THEN** the whole view stays in the cube world

### Requirement: Matches the real scene
Each cube's colour and light SHALL follow the camera picture at that place (through a Minecraft-like palette that keeps most of the real colour), so objects, furniture and openings remain recognisable. Very bright areas (windows, lamps, screens) SHALL appear as pale glass-like cubes at full light, clearly lighter than walls.

#### Scenario: Window in a dim room
- **WHEN** a bright window is in view in a dim room
- **THEN** its cubes are pale and bright and clearly lighter than the dark wall around it

### Requirement: Minecraft look of the cubes
Cube faces SHALL be shaded by direction (top 1.0, front 0.8, sides 0.6, bottom 0.5), carry a small texture of lightly varying texels with a few darker speckles, and show dark edges, with light in about six steps above a floor that keeps dark areas readable.

#### Scenario: Face shading
- **WHEN** the filter is active
- **THEN** top faces are visibly brighter than front faces, which are brighter than side faces

### Requirement: Permission and fallback
The filter SHALL request the scene permission it needs for depth. If depth is not available or permission is refused, the filter SHALL still show cubes (all surfaces at a fixed far distance) and a short notice.

#### Scenario: Permission refused (toast text: "allow the scene (spatial data) permission for real 3D")
- **WHEN** the wearer refuses the permission
- **THEN** a notice appears and the view stays a cube world without real geometry

### Requirement: Replaces Pixel art; switching and default
The Pixel art filter SHALL no longer exist. Minecraft SHALL take its place, reachable with the existing filter-switch button in the order HUD, Matrix, Minecraft, and HUD SHALL remain the filter selected at launch.

#### Scenario: Cycling
- **WHEN** the wearer presses the filter-switch button repeatedly from launch
- **THEN** the filters appear in the order Matrix, Minecraft, HUD, and none is named Pixel art

### Requirement: Performance and privacy
The filter SHALL keep at least 66 fps over 30 seconds, and no camera or depth frame SHALL be stored or sent.

#### Scenario: Frame rate
- **WHEN** the filter runs for 30 seconds
- **THEN** the debug readout shows at least 66 fps
