# Roadmap And Backlog

## Four-Week Delivery Outline

### Week 1

- Create or restore the solution bootstrap if needed.
- Confirm logging and settings foundation.
- Implement WASAPI loopback capture.
- Save captured audio to WAV.
- Normalize audio to `16 kHz mono`.
- Validate transcription from file.

Expected result:

```text
System audio -> WAV -> transcription
```

### Week 2

- Integrate `Whisper.net.Runtime.Vulkan`.
- Add model selection.
- Implement ring buffer.
- Add periodic live window transcription.
- Add simple latency metrics.

Expected result:

```text
Live audio -> text in normal app window
```

### Week 3

- Build transparent overlay window.
- Implement always-on-top and click-through behavior.
- Add overlay visual tuning.
- Persist size and position.
- Validate with borderless games.

Expected result:

```text
Live text over target applications
```

### Week 4

- Reduce duplicate captions.
- Add basic VAD or silence gating.
- Persist configuration.
- Implement Vulkan to CPU fallback behavior.
- Finish README and release packaging notes.

Expected result:

```text
Usable local MVP
```

## Technical Backlog

| ID | Description | Priority |
|----|-------------|----------|
| MVP-001 | Select output audio device | High |
| MVP-002 | Start and stop live captions | High |
| MVP-003 | Select Whisper model | High |
| MVP-004 | Prefer Vulkan backend | High |
| MVP-005 | Render subtitles in overlay | High |
| MVP-006 | Move overlay | Medium |
| MVP-007 | Change subtitle font size | Medium |
| MVP-008 | Persist configuration | Medium |
| MVP-009 | Show average latency | Medium |
| MVP-010 | Fallback to CPU if Vulkan fails | High |
| MVP-011 | Capture only Discord or another process | Low for MVP |

## Dependency Order

1. Environment validation.
2. Audio capture.
3. Audio normalization.
4. File transcription.
5. Live transcription.
6. Overlay.
7. Caption cleanup.
8. Source selection improvements.

## Execution Guidance

- Do not start overlay work before live text exists.
- Do not optimize per-process capture before validating the simple system-loopback path.
- Do not over-invest in cleanup before measuring real duplication behavior from live windows.
