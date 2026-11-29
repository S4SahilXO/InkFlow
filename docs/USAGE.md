# Usage guide

## Dock and tools

Drag the grip to move the dock. Hover a button for help. Click an active tool again or right-click it for options. Settings offers compact/normal/expanded sizing, light/dark themes, opacity, pinning, auto-collapse, and the wider Classic layout.

Select a drawing tool to annotate. Escape, right-click, or Ctrl+Alt+Escape returns to desktop interaction. The eye hides/restores all annotations without changing history. The bin clears all layers, including hidden/locked layers, and temporary laser trails. Undo restores document annotations, but not expired temporary trails.

Fine pen, bold pen, highlighter, and marker use pressure-aware strokes. Thickness sets their base width. Laser ink fades after its configured duration and is excluded from saves and exports. Ctrl+Alt+L preserves active laser strokes as editable ink.

Eraser offers whole strokes/objects and partial vector erasing on the active visible, unlocked layer. Partial erasing leaves editable stroke fragments and does not erase shapes or text. Shapes include line, arrow, rectangle, circle, ellipse, and triangle, with optional fill. Shift constrains proportions or snaps lines to 45 degrees.

Choose **T**, click the desktop, and type directly at that position. The floating text bar offers colour swatches, custom HEX colour, and sizes from 8 to 200 px. Large labels expand vertically to fit, up to the session's 4,000 px height limit. New labels and their controls stay within the clicked monitor where space permits. Enter starts a new line; Ctrl+Enter, Apply, or a click outside applies one undoable edit. Escape/Cancel leaves the original document untouched. Finish or cancel the text edit before switching tools. Right-click T for local fonts, bold/italic/underline, background, and box defaults. Select moves an annotation; its lower-right handle resizes it. Double-click text with Select to edit it in place.

The shape menu includes illustrated choices, thickness, colour, opacity, and fill options. Fill applies to closed shapes. Short arrows use proportionate heads; thin arrowheads remain selectable. Shapes use the same vector rendering in the overlay and image export. Shift snaps line/arrow directions to 45-degree increments and constrains shape proportions.

The color studio provides HEX/RGBA/HSV, opacity, recent colors, 24 favorites, and 16 named palettes. Layers supports 16 named layers with ordering, visibility, locking, and undoable deletion. Hidden layers remain in sessions but are excluded from image exports.

## Save and export

Save writes an editable `.inkflow` session. Right-click Save for Save as or Quick save. Quick save creates a unique copy in the configured folder, or asks for a destination if none is set; it does not change the main Save destination. Open validates a session before replacing the document. Unsaved work prompts before opening another session or exiting.

Export offers annotations only, desktop only, or desktop plus annotations. PNG preserves annotation transparency; JPEG uses white behind annotations. Desktop export captures all monitors once. When Freeze is active, export uses that still image. Finish a gesture before saving or exporting it.

## Presentation

Freeze captures a still desktop into memory. Zoom then scales the image and annotations. Choose Freeze again or return to desktop interaction to release it. Without Freeze, zoom scales annotations only, from 25% to 400%; reset with 1:1. Spotlight dims around the pointer. Grid provides alignment guides.

## Storage and recovery

Preferences live under `%LOCALAPPDATA%\InkFlow`. Optional recovery writes annotation data to `recovery.inkflow` after changes at 30-second intervals and asks before restoring it at startup. It is off by default. Disabling it does not delete an existing recovery file. Save and export destinations remain under your control.

Windows account protection in Settings uses DPAPI for sessions and recovery. Protected documents retain protection for Save, Save as, Quick save, and recovery even if the default for new documents is off. Protection is tied to the Windows profile and does not encrypt image exports.

For isolated testing, start `InkFlow.exe --data-dir "C:\path\to\test-profile"`. Coordinates use physical pixels; changing monitor arrangements can leave older content offscreen. Strokes start separately on each monitor.
