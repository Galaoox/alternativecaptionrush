# Phase 5: Overlay

## Objective

Render captions in a transparent overlay window that stays visible above normal desktop applications and games running in borderless or windowed fullscreen.

## Scope

- Transparent WPF overlay window.
- Always-on-top behavior.
- Optional click-through mode.
- No-focus behavior.
- Movable overlay in edit mode.
- Basic persistence of size and position.

## Expected Components

- `Captions.Overlay/OverlayWindow.xaml`
- `Captions.Overlay/OverlayWindow.xaml.cs`
- `Captions.Overlay/NativeWindowStyles.cs`

## Functional Goals

- Show live caption text.
- Do not steal focus from the active application.
- Allow the overlay to be repositioned.
- Allow click-through when not editing.

## Acceptance Criteria

- Captions are visible above Discord, browsers, and borderless games.
- The overlay does not steal focus during normal use.
- Click-through can be toggled.
- Position is saved and restored.

## Constraints

- Fullscreen exclusive games are not a supported target for this MVP.
- This implementation must remain a normal Windows overlay and avoid game injection.

## Risks

- Overlay visibility differs across graphics stacks and apps.
- Click-through behavior can interfere with repositioning.
- WPF transparency and native window styles may require careful interop handling.
