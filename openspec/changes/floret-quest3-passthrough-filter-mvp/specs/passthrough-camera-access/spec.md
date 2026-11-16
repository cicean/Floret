# Spec Delta

## Purpose

Defines how the app obtains live passthrough camera frames on Quest 3, including the user permission flow and what happens when frames are unavailable, so that filters have a defined image source.

## ADDED Requirements

### Requirement: Camera permission request
The app SHALL request the headset camera permission at runtime before reading any passthrough camera frame, and SHALL NOT read frames until the user grants it.

#### Scenario: First launch
- **WHEN** the app starts on a headset where the permission has not been granted
- **THEN** the system permission prompt is shown and no camera frame is read until the user accepts

#### Scenario: Permission denied
- **WHEN** the user denies the permission
- **THEN** the app continues in fallback mode and shows a message that camera access was denied

### Requirement: Live camera frames
When permission is granted and the device supports it, the app SHALL provide a continuously updating camera image of the user's real surroundings to the rendering stage.

#### Scenario: Frames flowing
- **WHEN** permission is granted on a supported Quest 3
- **THEN** the camera image updates continuously while the app is in the foreground

### Requirement: Fallback when frames are unavailable
If camera frames cannot be obtained (unsupported OS version, permission denied, or device error), the app SHALL still show the passthrough view and SHALL tell the user which mode is active.

#### Scenario: Frames unavailable
- **WHEN** camera frame access fails at startup
- **THEN** the app shows the system passthrough view with available overlay effects and displays a visible "frame access unavailable" indicator

### Requirement: Camera access status
The app SHALL expose the current access state (granted, denied, unsupported, or streaming) in the debug readout, so the result of on-device verification can be recorded.

#### Scenario: State shown
- **WHEN** the debug readout is visible
- **THEN** it shows the current camera access state
