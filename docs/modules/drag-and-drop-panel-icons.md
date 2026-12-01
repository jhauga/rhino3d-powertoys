# Drag and Drop Panel Icons

![Drag and Drop Panel Icons icon](../assets/modules/drag-and-drop-panel-icons.svg)

**Tier: Supported.** On until turned off.

Rhino's own gestures for arranging toolbar buttons, the sidebar on the left
included.

## The gestures

| Gesture | What it does |
| --- | --- |
| Shift+drag | Moves a button to another place on its toolbar, or onto another toolbar. |
| Ctrl+drag | Copies a button to another place or toolbar, and leaves the original where it was. |
| Shift+drag off the toolbar | Removes the button. Rhino asks first. |
| Shift+right-click | Opens the Button Editor, to change the button's commands, tooltip and image. |

Rhino keeps the changes when it closes: a moved, copied or removed button
stays that way after Rhino restarts. The sidebar on the left shows the
toolbar linked to the tab selected above it, so a button moved or copied
there belongs to that toolbar.

The gestures work on every toolbar, not only on the Custom tab. They belong
to Rhino, and Power Toys cannot limit them to one toolbar (see
[Known limits](../known-limits.md)).

## What the module adds

Nothing in Rhino is changed. The dashboard card lists the gestures,
**Print the gestures** prints them to the command line, and a tip prints them
once, the first time Rhino starts with the module on. Turning the module off
only stops the tip.

[Back to the overview](../index.md)
