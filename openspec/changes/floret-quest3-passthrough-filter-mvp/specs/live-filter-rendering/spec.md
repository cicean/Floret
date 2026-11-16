# Spec Delta

## Purpose

Defines how the app applies a selectable real-time filter to the passthrough view, lets the user compare against the raw view, and reports performance, so that filters can be judged on the headset.

## ADDED Requirements

### Requirement: Filtered passthrough view
The app SHALL display the user's surroundings with the currently selected filter applied in real time, covering the full field of view of both eyes, with a separate image for each eye so the view is stereoscopic.

#### Scenario: Filter applied
- **WHEN** a filter is selected and the app is running
- **THEN** the user sees their surroundings with that filter, updating as they move, with no unfiltered region in the field of view

#### Scenario: Stereoscopic view
- **WHEN** the user looks at a nearby object with the filter applied
- **THEN** each eye sees the image from its own side, so the object has depth

### Requirement: Filter switching
The user SHALL be able to switch between available filters while the app runs, without restarting it.

#### Scenario: Switch filter
- **WHEN** the user triggers the filter-switch control
- **THEN** the next filter is applied within one second and its name is shown briefly

### Requirement: Raw view comparison
The user SHALL be able to toggle to the unfiltered passthrough view and back.

#### Scenario: Compare with raw
- **WHEN** the user triggers the raw-view control
- **THEN** the filter is removed from the view until the control is triggered again

### Requirement: Performance readout
The app SHALL provide a toggleable debug readout showing frame rate and filter latency, hidden by default.

#### Scenario: Show readout
- **WHEN** the user toggles the debug readout on
- **THEN** current frame rate and latency are displayed and update at least once per second

### Requirement: Comfort safeguard
If the measured frame rate stays below the device's display refresh target for more than five seconds, the app SHALL indicate this in the debug readout.

#### Scenario: Sustained low frame rate
- **WHEN** frame rate stays below target for over five seconds
- **THEN** the readout flags the low frame rate
