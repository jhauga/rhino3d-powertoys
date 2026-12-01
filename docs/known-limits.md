# Known limits

What Rhino Power Toys cannot do, and why.

## Turning things off

- Rhino cannot unload a plug-in once it is loaded. Turning off an External
  module (another installed plug-in) that is already loaded takes effect
  when Rhino restarts, unless that plug-in checks Power Toys at the start of
  its commands.
- Rhino loads new packages only when it starts. A module plug-in installed
  from the Package Manager appears on the dashboard after Rhino restarts.
- Rhino cannot unregister a command. A built-in module's command stays
  available while the module is off. It prints that the module is turned
  off and cancels.

## Experimental modules

Experimental modules reach into Rhino's own user interface, which is not
part of Rhino's public SDK and can change in any Rhino update. Each one
checks for the controls it needs before it turns on. When a check fails, the
dashboard shows "Not supported in this Rhino build" with the reason, and the
module stays off.

- Layer Color Double-Click works inside the Layers panel. Rhino 8 already
  opens its color picker from a single click on a layer's color swatch, so
  the module only acts on a double-click that reaches the panel without
  Rhino's picker opening.

## Toolbar buttons

- Drag and Drop Panel Icons explains Rhino's own gestures for moving,
  copying and removing toolbar buttons. Power Toys adds no mouse hooks, so it
  cannot add a gesture that Rhino does not have.
- The same gestures work on every toolbar, and cannot be limited to the
  Custom tab. Rhino tells a plug-in nothing when a button is moved, copied
  or removed, so the only way to stop the gesture on other toolbars would be
  a mouse hook in Rhino's own windows, which Power Toys does not add.
- Custom Toolbar has no capture mode, where clicking buttons on other
  toolbars would add them to the Custom tab. Rhino tells a plug-in when a
  command starts, but cannot stop it there. A cancel takes effect only at the
  command's first prompt, so a command that runs without asking anything (on
  objects already selected, or a selection command) has already done its
  work. Two examples are Delete and Hide, which leave an undo step behind. A
  command that waits for the clicked macro sees the text of most buttons. But
  buttons whose macro starts with `!`, which is most of Rhino's own buttons,
  cancel that waiting command first. Use Ctrl+drag to copy a button onto
  the Custom tab instead.

## Platforms

- Rhino Power Toys is built and tested for Rhino 8 for Windows, service
  release 8.20 or later, on .NET 8 and .NET 10.
- Rhino for Mac has not been tested.
- Rhino 9 is not supported yet.
