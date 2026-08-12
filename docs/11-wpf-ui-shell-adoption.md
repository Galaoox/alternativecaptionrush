# WPF UI shell adoption

## Scope

The main WPF application shell now uses WPF UI resources and buttons while preserving the existing `MainWindowViewModel` bindings and commands.

## Exclusions

- No overlay redesign in this phase.
- No pipeline, audio, speech, or overlay behavior changes.
- No custom design system or navigation framework.

## Rollback

Revert these files as one unit:

- `Captions.App/Captions.App.csproj`
- `Captions.App/App.xaml`
- `Captions.App/MainWindow.xaml`
- `docs/11-wpf-ui-shell-adoption.md`
