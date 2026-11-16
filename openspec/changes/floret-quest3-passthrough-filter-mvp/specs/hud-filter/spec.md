# Spec Delta

## Purpose

Defines the beginner-tier "HUD" filter that turns the live view into a high-contrast black-and-white image with a red heads-up-display overlay, and the optional person-marking extension.

## ADDED Requirements

### Requirement: Black-and-white high-contrast look
When the HUD filter is active, the view SHALL appear in grayscale with increased contrast.

#### Scenario: Grayscale view
- **WHEN** the HUD filter is selected
- **THEN** the surroundings contain no color other than the red HUD elements

### Requirement: Red HUD overlay
When the HUD filter is active, the view SHALL show red HUD elements: a frame near the edge of the field of view and a side data panel.

#### Scenario: Overlay visible
- **WHEN** the HUD filter is selected
- **THEN** the red frame and side panel are visible and stay fixed relative to the user's view

### Requirement: Person markers (optional)
Where person detection is enabled, the HUD filter SHALL mark detected people with red boxes and SHALL NOT store or transmit any camera frame.

#### Scenario: Person in view
- **WHEN** a person is detected in the camera image
- **THEN** a red box marks their position in the view

#### Scenario: No frame leaves the device
- **WHEN** the HUD filter runs with person detection
- **THEN** no camera frame is saved to storage or sent over the network

### Requirement: HUD filter is the default
On launch, the app SHALL start with the HUD filter selected.

#### Scenario: Launch
- **WHEN** the app starts
- **THEN** the HUD filter is the active filter
