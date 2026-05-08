# Phase 0: Environment Setup

## Objective

Prepare a Windows machine to build, run, and validate the local transcription pipeline with Vulkan support.

## Why This Phase Exists

The rest of the MVP depends on native runtime prerequisites that can fail silently or late if the environment is not validated first.

## Inputs

- Windows development machine.
- AMD GPU with Vulkan support.
- Repository checkout.

## Required Tools

- `.NET 10 SDK`
- `Visual Studio` with `.NET desktop development`
- `Visual Studio` with `Desktop development with C++`
- `Vulkan SDK`
- `AMD Adrenalin` driver
- `VC++ Redistributable 2022 x64`
- `Git`
- `PowerShell 7`
- Optional: `FFmpeg`

## Environment Checklist

1. Install `.NET 10 SDK`.
2. Install `Visual Studio` workloads required for WPF and native dependencies.
3. Install `Vulkan SDK`.
4. Update the AMD GPU driver.
5. Install `VC++ Redistributable 2022 x64`.
6. Run `vulkaninfo` successfully.
7. Confirm the repository builds prerequisites are available.
8. Verify the root solution file (`.sln` or `.slnx`) exists and is usable by the local toolchain.

## Repository Bootstrap Expectations

The repository currently has these projects:

- `Captions.App`
- `Captions.Audio`
- `Captions.Speech`
- `Captions.Pipeline`
- `Captions.Overlay`
- `Captions.Infrastructure`

Bootstrap work should ensure:

- The projects are part of a valid solution file.
- Package restore works.
- The application entry point can run locally.

## Deliverables

- Working developer machine.
- Validated Vulkan runtime.
- Confirmed solution structure.
- Baseline log of environment verification.

## Exit Criteria

- `vulkaninfo` detects the AMD GPU correctly.
- Native prerequisites are installed.
- The repository structure is confirmed usable for development.
- Any missing bootstrap artifact, especially solution metadata (`.sln` or `.slnx`), is identified and resolved.

## Risks

- Vulkan SDK installed but GPU driver missing or outdated.
- Whisper runtime present but native dependencies fail at execution time.
- Project structure exists but solution-level bootstrap is incomplete.
