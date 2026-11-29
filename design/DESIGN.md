# Interface design

## Pocket Dock

The default layout is a floating vertical rail that fits its controls: 44-DIP buttons and small margins produce a 52-DIP visible width at normal scale. A logo/grip moves the dock. Interaction mode, drawing tools, color, visibility, clear, undo, and More are directly accessible. Tool options open contextually instead of widening the dock.

The surface uses rounded corners without an outline, restrained lavender accents, Segoe UI typography, and local vector icons. Light/dark themes share clear selected and keyboard-focus states. Hover hints show names, current shortcuts, conflicts, and help. Auto-collapse retains the grip and interaction button and waits while a menu is open.

The eye hides or restores annotations. The bin clears the document with undo. Drawing and pointer capture stop before floating controls, keeping toolbar buttons accessible during pen use.

## Other layouts

Classic is a wider labeled toolbar, selectable in Settings. `inkflow-design-options.html` contains standalone Pocket Dock, Slim Bar, and Mini Palette concepts. These are design previews, not application screenshots; Slim Bar and Mini Palette are not native app layouts.

## Possible additions

- Favorite pen presets combining style, color, thickness, and opacity
- A hold-to-draw shortcut
- A blank whiteboard/blackboard background
- Region-based image export
- Shape correction after holding a stroke
- An optional radial tool menu

These are ideas, not implemented features. Check the preview's syntax and structure with `node build/CheckDesign.cjs`; this does not verify browser rendering or native interaction.
