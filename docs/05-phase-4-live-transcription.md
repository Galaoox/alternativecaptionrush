# Phase 4: Live Transcription

## Objective

Move from file-based transcription to continuous live transcription over captured system audio.

## Scope

- Continuous audio buffering.
- Sliding transcription windows.
- Periodic inference on buffered audio.
- Partial caption publication.
- Start and stop control without blocking the UI.

## Expected Components

- `Captions.Pipeline/CaptionPipeline.cs`
- `Captions.Pipeline/VadService.cs`
- `Captions.Pipeline/LatencyMetrics.cs`

## Functional Flow

```text
Live system audio
        ↓
Bounded chunk queue (drop oldest under pressure)
        ↓
Fixed window extraction without overlap
        ↓
Whisper inference
        ↓
Partial text published to UI
```

## Initial Runtime Parameters

```json
{
  "language": "en",
  "model": "base.en",
  "windowMs": 5000,
  "stepMs": 1000,
  "backend": "vulkan",
  "fallbackBackend": "cpu"
}
```

The `model` value comes from the same typed MVP catalog used by file transcription: `tiny.en`, `base.en`, `small.en`, `small.en-q5_1`, or `large-v3-turbo-q5_0`. Quantized variants resolve to distinct local file names so downloads do not overwrite unquantized models.

## Deliverables

- Continuous transcription loop.
- Ring buffer-backed inference.
- Basic latency instrumentation.
- UI that remains responsive while captions run.

## Acceptance Criteria

- Speech from Discord or another source appears as text.
- The UI does not freeze while transcription is running.
- The user can stop and restart capture safely.
- Latency stays in a usable range, ideally between `1.5` and `4` seconds.

## Implementation Notes

- Keep the inference pipeline outside WPF code-behind.
- MVP live transcription uses fixed windows without overlap, dedupe, VAD, diarization, or caption cleanup.
- Backpressure is intentionally bounded: when capture produces chunks faster than transcription can consume them, the oldest queued chunk is dropped so audio callbacks stay responsive and captions remain closer to current audio.
- This phase can publish imperfect text; cleanup happens later.

## Risks

- Inference slower than the step interval causes backlog.
- GPU runtime works for file inference but fails under long-running sessions.
- Over-aggressive buffering increases latency beyond usability.
