# Phase 7: Audio Source Selection

## Objective

Keep the MVP simple by capturing the full output device first, while documenting the future path toward per-process capture.

## MVP Direction

The first version should capture the selected output device only:

- Headphones
- Speakers
- External DAC

This is enough to validate the product value without the complexity of process-specific capture.

## Deferred Direction

Later versions may capture or exclude specific processes such as:

- `Discord.exe`
- `Game.exe`
- `Chrome.exe`

## Why This Is Deferred

- Per-process capture requires newer Windows APIs and additional complexity.
- The MVP still needs validation of latency, overlay usability, and inference stability first.
- Solving source isolation too early increases risk without validating the core product loop.

## Deliverables

- Output device selector for the MVP.
- Documented upgrade path toward process loopback capture.

## Acceptance Criteria

- The user can choose the output endpoint used for loopback capture.
- The system-wide capture path is stable enough for MVP validation.
- Future process capture is explicitly treated as `v2`, not hidden inside MVP scope.

## Risks

- Game audio and voice chat are mixed together.
- Music, effects, and combat noise reduce transcription quality.
- Users may expect process isolation before the product is technically ready.
