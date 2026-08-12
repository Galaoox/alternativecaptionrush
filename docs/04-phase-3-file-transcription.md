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

The MVP exposes one typed Whisper model catalog shared by file and live transcription:

| Model key | Tradeoff shown in UI |
|---|---|
| `tiny.en` | Fastest, lowest accuracy |
| `base.en` | Fast, better accuracy |
| `small.en` | Balanced quality/cost |
| `small.en-q5_1` | Smaller download, balanced quality |
| `large-v3-turbo-q5_0` | Best MVP quality, highest cost |

`base.en` is the deterministic default. The selected key is used consistently for provisioning, local path resolution, file transcription, and live transcription. Selection is not persisted in this phase.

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
