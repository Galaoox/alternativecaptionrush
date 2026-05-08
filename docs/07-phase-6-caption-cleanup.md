# Phase 6: Caption Cleanup

## Objective

Reduce repeated or unstable text produced by sliding-window transcription so the user sees readable captions instead of incremental noise.

## Scope

- Partial phrase stabilization.
- Duplicate removal.
- Consecutive segment merge.
- Phrase closure after silence.

## Expected Components

- `Captions.Pipeline/CaptionStabilizer.cs`
- `Captions.Pipeline/DuplicateCleaner.cs`
- Optional later: `SegmentMerger.cs`

## Problem Example

Undesirable output:

```text
enemy on
enemy on B
enemy on B site
enemy on B site planting
```

Desired user-facing output:

```text
enemy on B site planting
```

## MVP Cleanup Rules

1. Keep a recent text window.
2. Compare each new transcription against the previous one.
3. Detect prefix or suffix overlap.
4. Append only the new portion.
5. Close the active caption after `1.5` to `2` seconds of silence.

## Deliverables

- Cleaner visible captions.
- Fewer duplicate phrases.
- More stable transition from partial to final text.

## Acceptance Criteria

- Repeated prefixes and suffixes are reduced noticeably.
- Short pauses do not instantly fragment captions.
- Longer silence closes the active caption cleanly.

## Risks

- Cleanup logic can become too aggressive and remove valid text.
- Silence heuristics vary by source and speaking style.
- The same logic may need separate tuning for English and Spanish speech.
