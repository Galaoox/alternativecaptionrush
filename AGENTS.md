# AGENTS.md

## Project Context

- This repository is a .NET 10 multi-project solution for live captions.
- `Captions.App` is the WPF entry point and composition root.
- `Captions.Pipeline` coordinates caption flow and application orchestration.
- `Captions.Audio` handles audio capture and audio-related integrations.
- `Captions.Speech` handles speech recognition integrations.
- `Captions.Overlay` contains overlay-specific behavior and presentation support.
- `Captions.Infrastructure` contains cross-cutting technical concerns such as logging and external tooling setup.

## Engineering Rules

- Apply KISS, YAGNI, SOLID, GRASP, and Clean Code in every change.
- Prefer the smallest correct change over speculative architecture.
- Do not add abstractions, interfaces, base classes, or extension points without an immediate use case.
- Keep responsibilities explicit: one class, one reason to change.
- Verify technical claims before stating them. If behavior is uncertain, investigate first.

## Architecture Boundaries

- Do not place business or orchestration logic in WPF code-behind.
- Keep `Captions.App` focused on UI wiring, composition, and presentation concerns.
- Move reusable logic into testable classes in the appropriate project.
- `Captions.Pipeline` may orchestrate modules, but it should not absorb UI concerns.
- `Captions.Audio`, `Captions.Speech`, and `Captions.Overlay` should expose focused behavior, not act as generic dumping grounds.
- `Captions.Infrastructure` should support the application, not own application flow.
- UI code must not know low-level details of logging, audio backends, or speech runtime setup unless strictly required for composition.

## TDD Policy

- TDD is deferred for now because this project is still in MVP stage.
- Do not claim that TDD is being applied if no tests were created.
- Even without TDD, keep meaningful logic out of WPF code-behind and prefer moving it into testable classes or services.
- Revisit automated tests once the MVP flow is stable or when the code starts carrying important behavior that must be protected.

## Clean Code Rules

- Use names that reveal intent.
- Keep methods short and cohesive.
- Prefer explicit flows over clever code.
- Avoid redundant comments. Add comments only when they explain non-obvious intent or constraints.
- Avoid primitive obsession when a domain concept is emerging, but do not invent types without a real need.

## Context7 Usage

- If there is any concrete doubt about framework or library behavior, use Context7 before implementing or asserting details.
- This applies especially to .NET, WPF, CommunityToolkit.Mvvm, NAudio, Whisper.net, and Serilog.
- Do not guess about API behavior, threading rules, dependency lifetimes, or platform constraints.

## Commit Rules

- All commit messages must be in English.
- Use conventional commits only.
- Prefer precise commit types such as `feat`, `fix`, `refactor`, `test`, `docs`, `build`, or `chore`.
- Examples:
  - `feat: add audio capture service`
  - `fix: prevent null caption pipeline state`
  - `test: cover speech segmentation logic`

## Verification Rules

- Validate behavior with tests when possible.
- If tests are not yet available, explain what was verified and what remains unverified.
- Never claim a pattern, framework rule, or library behavior without evidence.
- Prefer concrete findings over assumptions.

## Documentation Conventions

- Store product planning, phase plans, and execution-oriented markdown documents under `docs/`.
- Use numbered filenames to preserve reading order, such as `00-...`, `01-...`, `02-...`.
- Keep one primary concern per document: overview, one phase, roadmap/backlog, or risks/metrics.
- Phase documents should include at least: objective, scope, deliverables, risks, and acceptance criteria.
- Documentation must reflect the real repository state and must not assume files, commands, or bootstrap artifacts exist unless verified.
- When scope or architecture changes, update the relevant document instead of duplicating the same decision in multiple files.
