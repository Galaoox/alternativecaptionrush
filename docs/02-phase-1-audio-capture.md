# Phase 1: Audio Capture

## Objective

Capture playback audio from the Windows output device and save it as a `.wav` file.

## Scope

- System audio capture through `WASAPI loopback`.
- Device selection at the output endpoint level.
- Manual start and stop control.
- Save captured audio for verification.

## Out of Scope

- Live transcription.
- Voice activity detection.
- Overlay rendering.
- Per-process capture.

## Expected Components

- `Captions.Audio/WasapiLoopbackAudioCapture.cs`
- `Captions.Audio/AudioDeviceService.cs`

## Functional Flow

```text
Output device audio
        ↓
WASAPI loopback capture
        ↓
Buffered recording session
        ↓
Write recorded.wav
```

## UI Deliverable

The first usable screen can be minimal:

```text
[Select Device]
[Start Capture]
[Stop Capture]
[Save recorded.wav]
```

## Acceptance Criteria

- The user can select an output device.
- The application captures audible system playback.
- A `.wav` file is generated.
- The generated file plays back correctly.

## Technical Notes

- This phase should validate real audio capture before introducing any speech logic.
- No UI code-behind should own capture orchestration beyond wiring commands.
- If no audio is playing, capture callbacks may not produce useful data; the test flow should explicitly include active playback.

## Risks

- Capturing the wrong output device.
- Silence mistaken for failure when nothing is playing.
- Sample format differences depending on the selected endpoint.
