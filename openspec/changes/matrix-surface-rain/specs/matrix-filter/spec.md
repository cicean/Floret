# Spec Delta

## Purpose

Changes the Matrix filter's falling code from a room-wide background rain into code laid on every visible surface, running in the direction of that surface's texture, with structure lines for the 3D architecture. Applies to the Matrix filter only.

## MODIFIED Requirements

### Requirement: Falling code around the wearer
The filter SHALL draw code on the **surfaces of everything in view** (walls, floor, ceiling, furniture, people), not as a curtain in front of them. The code SHALL have a physical size on the surface (glyph rows shrink with distance), SHALL be fixed to the surface in the room (not to the head), and SHALL consist of rows or columns with a bright head glyph and a fading trail, of different speed and length, with a finer dimmer layer for depth. The code SHALL be laid over the real, green-graded view, which stays visible underneath; it SHALL NOT black out or replace the scene.

#### Scenario: Code is stuck to the wall
- **WHEN** the wearer faces a wall and walks sideways
- **THEN** the code stays on the wall and moves with it, with correct perspective (only the sparse floating specks of "Floating specks" drift in the air)

#### Scenario: Size follows distance
- **WHEN** the wearer looks down a corridor
- **THEN** the glyphs on near wall sections are larger and on far sections smaller, converging to the far end

#### Scenario: Columns vary
- **WHEN** a surface has been in view for 5 seconds
- **THEN** rows or columns on it run at visibly different speeds and lengths

### Requirement: Code follows the surface's direction
The direction of the code SHALL follow each surface's orientation: on every vertical surface (facing walls and side walls alike) it falls vertically, in perspective; on floors it runs as fine rows and streaks along the depth direction; on ceilings it falls or runs along the depth direction. Changes between these SHALL be smooth, not popping, as the wearer moves.

#### Scenario: Side wall
- **WHEN** the wearer stands in a corridor
- **THEN** the side walls show vertical columns of code that converge in perspective towards the far end

#### Scenario: Far wall
- **WHEN** the wearer faces the end wall of a room
- **THEN** it shows vertical falling columns

#### Scenario: Floor
- **WHEN** the wearer looks at the floor ahead
- **THEN** the code on it runs as streaks along the direction of view depth

### Requirement: Code flows over solid surfaces
The code SHALL read as flowing over surfaces that have volume. It SHALL show correct perspective foreshortening and parallax when the wearer moves (the fine layer sits slightly behind the bold one), SHALL continue without a visible seam across corners and gentle curves, SHALL be brighter on parts facing the wearer and fade on parts at a grazing angle, SHALL be bolder when near and finer and dimmer when far, and SHALL be accompanied by a dark band and a glow along creases and edges.

#### Scenario: Parallax
- **WHEN** the wearer moves their head sideways in front of a wall with code
- **THEN** the fine layer shifts slightly against the bold layer, giving a sense of depth

#### Scenario: Round a corner
- **WHEN** the wearer looks at a wall corner
- **THEN** the code runs round the corner continuously, bends with the surface and shows a glowing crease line

#### Scenario: Facing and grazing
- **WHEN** the wearer looks along a wall
- **THEN** the part of the wall facing them carries brighter code than the part at a grazing angle

### Requirement: Rain reacts to the scene
Code SHALL be bolder where the camera sees bright parts of a surface and fainter where it sees dark parts, within the camera's field; outside it the code SHALL use a flat brightness. Brightness SHALL come in patches and streaks (different per row or column), not evenly. No colour edge SHALL show where the camera view ends.

#### Scenario: Bright window
- **WHEN** the wearer looks at a bright window in a dim room
- **THEN** the code on and around it is visibly brighter than on dark walls

### Requirement: Steady columns with running heads
The code SHALL stay fixed to the surfaces in the room, so that when the wearer walks forward the side walls open outward, the floor comes towards them and the far end stays nearly still. Columns stay in place; bright heads with soft glow and long dim tails run down inside them at a per-column varying speed of several rows per second, and glyphs change at staggered times so that roughly half of the pattern has turned over after one second. The flow SHALL NOT flicker at frame rate, and the thin structure lines SHALL stay steady while the code runs.

#### Scenario: Walking forward
- **WHEN** the wearer walks forward along a corridor
- **THEN** the code on the side walls expands outward in perspective, the floor code approaches, and the code at the far end barely moves

#### Scenario: Standing still
- **WHEN** the wearer stands still
- **THEN** the code shimmers slowly: heads travel along rows and columns and glyphs change gradually, while contour lines do not move

### Requirement: Dense, layered code
Large surfaces SHALL be covered densely with code with strong contrast: dark gaps between columns, columns of different brightness and width, near columns larger and softer, far columns finer, and a small share of near-white highlights. Nearly the whole view of a large surface SHALL read as code.

#### Scenario: Corridor wall
- **WHEN** a long plain wall is in view
- **THEN** it is covered by many vertical columns of mixed brightness with dark gaps, larger and softer near the wearer and finer far away

### Requirement: People and animals are ordinary objects
People and animals SHALL NOT be detected, tracked, masked or drawn as a separate figure. They are surfaces like any other: their edges are drawn by the picture-edge lines, fine areas carry the tone dots, and code lands on them only where the measured surface is large and well measured. No mask, halo, box or cut-out shape SHALL move with them.

#### Scenario: Person in view
- **WHEN** a person stands in view
- **THEN** their outline and clothing edges are drawn as contour lines and tone dots like a piece of furniture, and nothing lags behind them as a shape of its own

### Requirement: Floating specks
Sparse, soft, whitish glyph particles SHALL drift through the air at different depths, bigger and blurrier when near, giving the space volume. They SHALL be few enough not to hide the surfaces.

#### Scenario: Looking down the room
- **WHEN** the filter is active
- **THEN** a few soft bright glyph specks drift at different distances in front of the surfaces

### Requirement: Thin structures as strands
Thin things found by the depth edges (cables, rails, plant stems, chair legs) SHALL be drawn as bright code strands following their shape instead of being weakened away.

#### Scenario: Hanging cable
- **WHEN** a cable hangs in view
- **THEN** it is drawn as a bright line of code along its length

### Requirement: Real scene stays visible
The base of the view SHALL remain the real scene in the green grade, so shapes, light and dark and signs stay readable under the code; the code SHALL be added over it and SHALL be capped so it never hides the room's shapes. Code SHALL be strongest on bright, large or reflective surfaces (lit windows and shop fronts, wet floor, around signs) and weaker on small dark areas. Bright light sources SHALL glow softly.

#### Scenario: Night street
- **WHEN** the wearer looks along a wet street with shop windows and passers-by
- **THEN** the street and shops are still recognisable in green; windows carry fine vertical strands of code, the wet ground carries long streaks of code along the depth direction

#### Scenario: Dim room
- **WHEN** the wearer looks at a dim wall
- **THEN** the wall stays visible as a dark green picture with little code

### Requirement: Mosaic glyphs and binary digits together
The bold layer SHALL use mosaic glyphs and the fine layer SHALL use the binary digits 0 and 1.

#### Scenario: Two glyph kinds
- **WHEN** a large wall is in view
- **THEN** mosaic glyphs and 0/1 digits are both visible on it

### Requirement: Entering the digital world
When the Matrix filter is selected, the view SHALL convert from the real scene into the code look: code falls from above, and surfaces turn into code as the rain passes over them, over about 2.5 seconds, then settles into the steady look.

#### Scenario: Selecting the filter
- **WHEN** the wearer switches to the Matrix filter in a room
- **THEN** code rains down from the top of the view and, within 2.5 seconds, the surfaces in view have turned into code

## ADDED Requirements

### Requirement: Code strength follows surface quality
Where a surface is large and flat the code SHALL be bold and clearly visible. Where a surface is small, narrow, seen at a grazing angle, ragged or not flat enough to give a stable direction, the code SHALL fade and the surface SHALL be shown by its contour lines only. Contour lines SHALL keep their full strength where the code is weak.

#### Scenario: Big wall
- **WHEN** a plain wall fills a large part of the view
- **THEN** it carries obvious, dense code

#### Scenario: Clutter
- **WHEN** the wearer looks at a sofa, plants or a person
- **THEN** they are shown mainly by outlines, with weak code at most

### Requirement: Structure lines
The filter SHALL draw thin glowing lines along depth edges (silhouettes of near things against far ones), creases between surfaces (wall to floor, wall to wall) and picture edges (window and door frames, panel borders) so the 3D structure of the room stays readable. Depth edge lines SHALL be the strongest, creases next, picture edges weaker.

#### Scenario: Corridor
- **WHEN** the wearer looks down a corridor
- **THEN** the edges where walls meet floor and ceiling, door frames and the outline of the far opening are drawn as clean lines

### Requirement: No recognition needed
The code SHALL be placed from measured geometry only. It SHALL NOT depend on recognising what an object is, and no box, frame or cut-out SHALL be drawn around any object or person.

#### Scenario: Unknown object
- **WHEN** an object of no known kind is in view
- **THEN** its surfaces get code or lines like any other surface

### Requirement: Range and missing geometry
Where no geometry is measured (invalid, or beyond about 4.5 m) no code SHALL be drawn and the area shows the green-graded real view unchanged.

#### Scenario: Far end
- **WHEN** the wearer looks across a large hall
- **THEN** surfaces beyond the measuring range show the graded real view without code, near surfaces carry code

### Requirement: Surface look only, Quest 3 family
The Matrix filter SHALL have one look, the surface look, and SHALL NOT keep an older room-wide look as a fallback. It SHALL run on Quest 3 and Quest 3S. While depth is not ready (the first seconds, or the scene permission is missing) it SHALL draw nothing and show a notice naming the reason, repeated until depth is ready. On any other headset it SHALL draw nothing and say that a Quest 3 or Quest 3S is needed. The headset decision SHALL live in one place (`MatrixDeviceProfile`) so that other hardware can be added later by giving it its own surface source, without changes elsewhere.

#### Scenario: Permission denied
- **WHEN** the scene permission is not granted
- **THEN** nothing is drawn and a notice says that the scene permission is needed

#### Scenario: Other headset
- **WHEN** the app runs on a headset that is not a Quest 3 or Quest 3S
- **THEN** the filter draws nothing and a notice says it needs a Quest 3 or Quest 3S

### Requirement: Matrix-only scope and depth state
The change SHALL affect only the Matrix filter. On leaving the Matrix filter the depth feature SHALL be returned to the state the other filters expect, and no other filter SHALL look or behave differently.

#### Scenario: Switching around
- **WHEN** the wearer cycles through all filters and back to Matrix
- **THEN** each other filter looks and behaves as before and Matrix shows its surface look again

### Requirement: Performance, offline use and privacy
The filter SHALL keep at least 66 fps over 30 seconds with the surface look active, SHALL work fully offline using only on-device depth, and no camera frame or depth map SHALL be stored or sent.

#### Scenario: No network
- **WHEN** the headset has no network connection
- **THEN** the filter looks and behaves the same

#### Scenario: Frame rate
- **WHEN** the filter runs for 30 seconds in a furnished room
- **THEN** the debug readout shows at least 66 fps

## REMOVED Requirements

### Requirement: Everything in view becomes code
**Reason**: the camera-brightness stipple that drew the whole picture as code is replaced by surface code and structure lines; a faint stipple remains only as an underlay (and for faces) until the user decides. Contour lines move to the new "Structure lines" requirement.
**Migration**: stipple strength is the tuning key `stippleGain`; "No boxes" is covered by "No recognition needed".
