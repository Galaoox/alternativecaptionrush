# MVP Overview

## Objective

Build a Windows desktop application that captures system audio, transcribes it locally with Whisper using Vulkan when available, and renders live subtitles in a transparent overlay window above other applications.

## Target User Outcome

The user should be able to:

1. Open the application.
2. Select an output audio device.
3. Start live captions.
4. See subtitles over Discord, a browser, or a game running in borderless fullscreen.
5. Stop captions and keep configuration for the next run.

## MVP Processing Chain

```text
Discord / Game / System audio
        ↓
WASAPI loopback capture
        ↓
Convert to 16 kHz mono PCM
        ↓
Basic speech activity detection
        ↓
Local Whisper inference
        ↓
Transparent overlay subtitles
```

## Included Scope

- Windows desktop app in `.NET 10` and `WPF`.
- Audio capture with `NAudio` and `WASAPI loopback`.
- Local transcription with `Whisper.net`.
- Preferred inference backend `Vulkan`.
- Automatic fallback to `CPU` if Vulkan is unavailable.
- Transparent overlay window.
- Basic local JSON configuration.
- Logging and simple latency metrics.

## Excluded Scope

- Translation.
- AI summaries.
- Cloud accounts or backend services.
- Graphics injection into games.
- Auto-update and installer work.
- Per-process audio capture in the initial MVP.

## Technical Direction

- Keep `Captions.App` focused on UI composition.
- Keep capture logic inside `Captions.Audio`.
- Keep transcription logic inside `Captions.Speech`.
- Keep end-to-end orchestration inside `Captions.Pipeline`.
- Keep overlay-specific behavior inside `Captions.Overlay`.
- Keep logging and settings inside `Captions.Infrastructure`.

## Current Repository Reality

- The repository already contains the expected project split.
- Package references for `NAudio`, `Whisper.net`, `Whisper.net.Runtime.Vulkan`, `Serilog`, and `CommunityToolkit.Mvvm` are already present.
- The codebase is still in bootstrap state, with placeholder classes in the non-UI projects.
- A root solution file exists as `VULKAN_LIVE_CAPTIONS.slnx`, so tooling and scripts should account for `.slnx` instead of assuming `.sln`.

## Success Definition

The MVP is successful when the application can reliably validate this path:

```text
WASAPI loopback -> 16 kHz mono audio -> Whisper local inference -> text -> overlay
```

## Design Constraints

- Do not inject into games.
- Expect the overlay to work best on borderless or windowed fullscreen.
- Prefer the smallest working implementation over speculative architecture.
- Keep business and orchestration logic out of WPF code-behind.
