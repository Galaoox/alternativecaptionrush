# Phase 2: Audio Normalization

## Objective

Convert captured Windows audio into a Whisper-friendly format, targeting `16 kHz`, `mono`, and PCM suitable for inference.

## Scope

- Resample from the device native format.
- Downmix to mono.
- Store normalized output for validation.
- Introduce a ring buffer abstraction for later live processing.

## Expected Components

- `Captions.Audio/AudioResampler.cs`
- `Captions.Audio/AudioRingBuffer.cs`

## Functional Flow

```text
Captured device audio
        ↓
Resample
        ↓
Downmix to mono
        ↓
Write normalized test WAV
```

## Deliverables

- Stable conversion from capture format to `16 kHz mono`.
- Test WAV produced from normalized audio.
- Ring buffer design ready for the live transcription phase.

## Acceptance Criteria

- Captured audio is converted to `16 kHz mono`.
- The normalized file can be saved and replayed.
- The normalized file is suitable for Whisper transcription in the next phase.

## Implementation Notes

- Keep this phase independent from overlay and UI polish.
- Prefer explicit format conversion over hidden implicit assumptions.
- Preserve enough logging to confirm sample rate, channels, and conversion timings.

## Risks

- Incorrect resampling introduces artifacts.
- Channel conversion damages voice intelligibility.
- Buffering logic designed here becomes unsuitable for the live windowing strategy.
