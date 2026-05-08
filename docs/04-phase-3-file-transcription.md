# Phase 3: File Transcription

## Objective

Transcribe a prepared `.wav` file locally using Whisper without introducing live streaming yet.

## Scope

- Load a local Whisper model.
- Execute inference against a `.wav` file.
- Print or display transcription results.
- Allow controlled model and language selection.
- Prefer `Vulkan`, with `CPU` fallback available.

## Expected Components

- `Captions.Speech/WhisperNetTranscriptionEngine.cs`
- `Captions.Speech/ModelManager.cs`
- `Captions.Speech/RuntimeSelector.cs`

## Initial Model Set

- `tiny.en` for fast English validation.
- `base.en` as the default English-oriented MVP option.
- `base` for broader bilingual validation.

## Functional Flow

```text
normalized.wav
        ↓
Whisper model load
        ↓
Whisper inference
        ↓
Text result in UI or console
```

## Deliverables

- Local model loading.
- Local inference from file.
- Language and model selection path.
- Runtime decision path with fallback behavior.

## Acceptance Criteria

- The application accepts a WAV file for transcription.
- The transcription result is shown to the user.
- The user can change model and language.
- Backend choice is visible and failures are logged clearly.

## Decision Notes

- This MVP should start with `Whisper.net` instead of direct `whisper.cpp` interop.
- The reason is delivery speed, simpler .NET integration, and available Vulkan runtime packaging.

## Risks

- Vulkan runtime loads inconsistently across machines.
- Model size increases latency too much for later live use.
- File transcription succeeds, but the same pipeline becomes unstable under continuous live windows.
