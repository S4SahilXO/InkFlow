# InkFlow design concepts

The previews are design concepts, not screenshots. Pocket Dock has now been implemented in the native WPF application as the default layout, following the user's request to continue with a compact appearance. The Classic full toolbar remains selectable in Settings. Slim Bar and Mini Palette are still alternatives for future selection. The preview is a conversation-only design exploration; the application continues to use WPF, with no embedded browser or web UI.

## Pocket Dock — recommended

A narrow floating vertical rail, about 56–64 logical pixels wide depending on input size. Main tools use clear local line icons, one restrained accent and a visible selected state. Pen thickness, opacity, palettes and secondary functions open in a small contextual panel. Interaction mode is a first-class control; Escape returns to the desktop. This design keeps most of the screen clear.

Native implementation: a 64-DIP content rail at normal scale, top logo/drag grip and interaction toggle, pen/highlighter/eraser/shape/text tools, color control, undo and More. Menus expose all remaining commands. Active icons use a white foreground on the accent. Auto-collapse retains the grip/mode control and does not collapse an open dock menu. Basic native interaction was checked on the previous build; the rounded update has offscreen visual checks, with native sizing and live hover checks pending.

## Slim Bar

A low horizontal toolbar with the same essential tools, intended for placement at a screen edge. Compact tool options open above it. This keeps vertical document edges free and suits a wide monitor. It reflows in the conversation preview on narrow displays; the eventual native app can offer an orientation/edge preference.

## Mini Palette

A small floating panel with a labeled tool grid, visible favorite colors and thickness control. It occupies more space than the rail but is easier to discover without tooltips. Secondary options remain behind More.

## Shared visual direction

The 1.4.0 rail adds a local vector trash icon between eye and undo. A single click clears the document; undo remains available. Floating InkFlow controls are excluded from drawing and pointer capture ends before crossing them, allowing pen users to select toolbar buttons directly. The same protections cover native InkFlow menus/popups without widening the 52-DIP rail.

The 1.3.2 refinement removes the fixed rail width. The panel fits its 44-DIP controls and margins, producing a 52-DIP visible width at normal scale. An open/crossed-out eye sits between color and undo for one-click hide/show of all writing. The Classic view also uses the eye icon. Offscreen renders cover light/dark and hidden states; live session interaction is left untouched.

The 1.3.0 native update follows the requested softer style: a 28-DIP outer radius with no outline, pill-shaped selected tool backgrounds, transparent idle buttons, rounded flat menus and tooltips, and a minimal lavender nib/flow logo. The existing compact layout and tool behavior are retained. Hover hints show configured shortcuts and help. Actual offscreen WPF renders are in `artifacts/rounded/tests/data/toolbar-dark.png` and `toolbar-light.png`; the earlier interactive concept preview does not represent every current styling detail.

Segoe UI/system typography, opaque light/dark surfaces, rounded borderless chrome, one editable accent, accessible selected/focus states and compact controls. No decorative images, gradients, accounts, subscription surfaces or unnecessary dashboard panels. Light/dark appearance is selectable in settings.

The local preview supports tool selection, input-mode indication, pen thickness/opacity/color, sample text editing, secondary menus and a remembered preferred design. Its Save/Export/Freeze actions are clearly preview-only; it does not invoke the native app or capture the desktop. Only design appearance/choice is saved to preview state; typed sample annotation text is excluded.

## Suggested additions for selection

- **Three pen presets:** one-click favorite combinations of style, color, thickness and opacity.
- **Hold-to-draw shortcut:** temporarily annotate while a configurable key chord is held, then return to desktop interaction.
- **Blank whiteboard/blackboard:** a local background for explaining without capturing other apps.
- **Region export:** explicitly select a rectangle instead of exporting every monitor.
- **Shape correction on hold:** pause at the end of a freehand shape to convert it to a clean line/circle/rectangle.
- **Small radial menu:** optional shortcut menu around the pointer for switching tools with less travel.

These additions remain suggestions and were not silently implemented. Pocket Dock was selected as the reversible default when the user asked to continue; Classic remains available. The user can choose other layouts or specific additions later.

## Checks and limits

The 1.3.1 refinement left-aligns the visible panel within any extra native window allocation. Pocket Dock remains 64 DIPs at normal scale; edge pinning and screen clamping use this visible width. An offscreen regression assertion covers a 136-DIP allocation. Live interaction of this refinement was deferred while the user kept using the running app.

`node build/CheckDesign.cjs` validates script syntax, required targets, three variants, fragment format and absence of network APIs. The official visualization wrapper accepted the fragment and served it locally. Browser inspection was unavailable because the browser access host reported unavailable. No visual or interaction pass is claimed. The temporary preview server is stopped after preparation.
