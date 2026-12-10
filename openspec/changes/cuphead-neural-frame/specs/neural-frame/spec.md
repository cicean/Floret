# Spec Delta

## Purpose

Defines the neural cartoon picture of the Cuphead filter: a network turns whole camera frames into a cartoon picture on the device, asynchronously, and the overlay shows it by the pose it was captured at, so the view stays continuous.

## ADDED Requirements

### Requirement: Whole picture, no recognition, offline
The filter SHALL turn the whole camera picture into a cartoon picture with a neural network that runs on the headset. It SHALL NOT use the network connection and SHALL NOT recognise objects, people or scenes.

#### Scenario: No network
- **WHEN** the headset has no network connection
- **THEN** the filter works the same

### Requirement: Continuous view
The rendered view SHALL never wait for the network. Each neural picture SHALL be drawn by the camera rotation it was captured at, so it stays fixed to the room while the head turns; when a newer neural picture is ready it SHALL replace the older one.

#### Scenario: Head turn
- **WHEN** the wearer turns the head while the network is running
- **THEN** the picture stays on the same parts of the room and the view stays smooth

### Requirement: Frame rate
With the network running, the filter SHALL hold at least 66 frames per second on a Quest 3, measured with the app's own performance log over 30 seconds.

#### Scenario: Frame rate with the network
- **WHEN** the Cuphead filter has been active for 30 seconds
- **THEN** the performance log shows at least 66 fps in every 4-second window

### Requirement: Vintage palette
The neural picture SHALL be shown in the 1930s vintage palette (plum, mauve brown, terracotta, tan, cream) whatever the network's own colours are, keeping the network's shapes and the sharp pen lines.

#### Scenario: Colourful object
- **WHEN** the wearer looks at a bright blue or red object
- **THEN** it appears in muted vintage tones inside the flat colour shapes, not in bright rainbow colours

### Requirement: Calm in time
Consecutive neural pictures SHALL be cross-faded so that the update rate is not seen as flicker. For a still scene the share of pixels that change strongly between frames 0.1 s apart SHALL stay below 0.3%, measured on headset screen recordings.

#### Scenario: Still scene
- **WHEN** the wearer holds still and looks at a static scene for 8 seconds
- **THEN** the measured share of strongly changing pixels is below 0.3%

### Requirement: Fallback
If the network is missing or fails to load or run, the filter SHALL show the painted picture instead, without a black view or an error on screen.

#### Scenario: Model missing
- **WHEN** the network cannot be loaded
- **THEN** the painted picture is shown and a warning is logged

### Requirement: Licensed models only
Every network shipped in the app SHALL come with a licence that allows shipping it, recorded with its source in the design. Networks whose licence forbids commercial use SHALL NOT be shipped without the owner's recorded authorisation.

#### Scenario: Review
- **WHEN** the shipped models are reviewed
- **THEN** each has its source and a licence that allows shipping recorded

### Requirement: Privacy
Camera frames SHALL be processed only on the device and SHALL NOT be stored or sent.

#### Scenario: Data
- **WHEN** the filter runs
- **THEN** no camera frame leaves the GPU
