# Risks, Metrics, And Validation

## Primary Technical Risks

### 1. High Latency

If captions appear too late, the product is not useful for live gameplay or voice chat assistance.

Mitigations:

- Prefer `tiny.en` or `base.en` initially.
- Use windows around `3` to `5` seconds.
- Keep steps around `500` to `1000` ms.
- Skip silent windows when possible.
- Show partial captions before final cleanup.

### 2. Mixed Audio Noise

System-wide loopback capture also includes game sounds, music, and effects.

Mitigations:

- Keep MVP expectations explicit.
- Recommend lowering non-voice audio when validating quality.
- Defer process capture and virtual-device filtering to later versions.

### 3. Vulkan Runtime Failure

The preferred acceleration path may fail due to driver or runtime problems.

Mitigations:

- Validate with `vulkaninfo` during environment setup.
- Log the selected runtime clearly.
- Fall back to `CPU` automatically.
- Add an explicit runtime test path in the app later.

### 4. Overlay Limitations

Normal Windows overlays may not appear above fullscreen exclusive games.

Mitigations:

- Support borderless and windowed fullscreen as the target mode.
- Avoid game injection.
- Document unsupported fullscreen scenarios clearly.

### 5. Duplicate Or Fragmented Captions

Sliding windows tend to repeat or partially rebuild text.

Mitigations:

- Compare consecutive transcriptions.
- Merge overlapping text conservatively.
- Close captions after measured silence.

## Metrics To Measure From The Start

| Metric | Target |
|--------|--------|
| Total latency | `1.5` to `4` seconds |
| Inference time | Less than window size |
| CPU usage | Acceptable during gameplay |
| VRAM usage | Low to moderate |
| Duplicate captions | Minimal |
| Crashes per hour | `0` |
| Empty or false captions | Low |

## Suggested Log Shape

```text
[Audio] Captured 1000ms
[VAD] Speech detected: true
[Whisper] Backend: Vulkan
[Whisper] Inference time: 1320ms
[Caption] Text: "enemy on B site"
[Metrics] Total latency: 2400ms
```

## Validation Strategy

- Validate every phase with a concrete artifact, not only with code completion.
- For capture phases, require playable WAV outputs.
- For speech phases, require visible transcription results.
- For overlay work, require real visibility tests over normal apps and borderless games.
- For cleanup, compare before and after outputs on the same speech sample.

## Release Gate For MVP

The MVP should not be considered ready until:

1. The full capture-to-overlay chain works end to end.
2. Vulkan works on the target AMD machine or CPU fallback keeps the app usable.
3. The UI remains responsive during live transcription.
4. Caption duplication is reduced enough to be readable.
5. Main configuration values persist across runs.
