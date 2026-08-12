# Phase 5: Overlay

## Objective

Render captions in a transparent overlay window that stays visible above normal desktop applications and games running in borderless or windowed fullscreen.

## Scope

- Transparent WPF overlay window.
- Always-on-top behavior.
- Passive binding to the existing live caption text.
- MVP move support through a visible drag handle.
- MVP resize support through the window resize grip.
- Click-through mode remains a later backlog item.
- No-focus behavior remains a later backlog item.
- Basic persistence of size and position remains a later backlog item.

## Expected Components

- `Captions.Overlay/OverlayWindow.xaml`
- `Captions.Overlay/OverlayWindow.xaml.cs`

## Functional Goals

- Show live caption text.
- Reuse the existing live caption state instead of creating a second pipeline.
- Keep overlay interaction simple: drag handle for movement and resize grip for sizing.

## Acceptance Criteria

- Captions are visible above Discord, browsers, and borderless games.
- The overlay opens with the app and closes during app shutdown.
- The overlay displays the same incremental `TranscriptionText` shown in the main window.
- Empty caption text renders without placeholder state.
- The overlay can be moved by dragging its visible handle.
- The overlay can be resized from its resize grip.

## Constraints

- Fullscreen exclusive games are not a supported target for this MVP.
- This implementation must remain a normal Windows overlay and avoid game injection.
- Real Win32 click-through, animation, theme tuning, persisted placement, and multi-monitor placement are excluded from the first live overlay slice.

## Risks

- Overlay visibility differs across graphics stacks and apps.
- Click-through behavior can interfere with repositioning.
- WPF transparency and native window styles may require careful interop handling.
