# Rhino Power Toys TODO

## Current

- [x] Preserve Parent Layer Color: a new sublayer takes its parent's color
  - From: Modules
- [x] Layer Color Double-Click: a double-click on a layer's color swatch opens the color picker
  - From: Modules
- [x] Drag and Drop Panel Icons: move, copy and remove sidebar buttons by dragging
  - From: Modules
- [x] Custom Toolbar: a Custom tab for a person's own tools
  - From: Modules
- [x] Plugin Modules: other installed plug-ins hosted as modules with their own switch
  - From: Modules

## Modules

Next version: minor.

- [x] PowerRename for Layers: rename many layers at once with search, replace and a preview
- [x] Rhino Run: a search box that runs commands and finds layers, views, blocks and display modes
- [x] Advanced Paste: clipboard text pasted as points, curves, text, a layer color or layers

## Found Issues

Next version: patch.

- [ ] Uninstalling the yak package leaves Rhino's record of the plug-in pointing at the removed package folder until the plug-in is loaded from somewhere else

## Improvements

Next version: minor.

- [ ] Rhino Run: show each result's icon (command, layer color, view, block)
- [ ] PowerRename for Layers: a dark mode check of the Problem column colors
- [ ] Dashboard: module icons for External modules, read from the plug-in's own icon

## New Ideas

Next version: minor.

- [ ] A PowerRename for Layers button in the Layers panel toolbar, as an Experimental module
- [ ] Limit the toolbar drag gestures to the Custom tab: not possible without a mouse hook in Rhino's own toolbar windows, since Rhino reports no event when a button is moved or removed. Revisit if Rhino adds one
- [ ] Custom Toolbar capture mode (click buttons on other toolbars to add them to the Custom tab): not built. Rhino cannot stop a command from its start event, so commands that run without a prompt (Delete or Hide on selected objects, SelAll) do their work and leave an undo step, and buttons starting with `!` end a waiting command. See docs/known-limits.md. Revisit if Rhino adds a way to cancel a command before it runs

## Testing

Next version: patch.

- [ ] Manual check: the dashboard window and the Power Toys page in Rhino Options read well in Rhino's dark mode
- [ ] Manual check: the Power Toys page in Rhino Options wraps its text with no horizontal scroll bar
- [ ] Manual check: the module icons on the dashboard are sharp at 100, 125, 150 and 200 percent display scale, in light and dark mode
- [ ] Manual check: the plug-in icon shows in Options > Plug-ins and in the Package Manager
- [ ] Manual check: a sublayer made with the New Sublayer button of the Layers panel gets its parent's color (or keeps Rhino's random color with Override random colors off)
- [ ] Manual check: a sublayer made with right-click New Sublayer in the Layers panel behaves the same way
- [ ] Manual check: in the PowerRenameLayers window, typing in Search for and Replace with updates the preview, the lists offer recent texts, Enter applies, and the window reads well in dark mode
- [ ] Manual check: RhinoRun opens at the cursor on the screen that holds it (two screens too), typing and Up, Down, Enter, Shift+Enter, Ctrl+Enter and Esc work, and it reads well in dark mode
- [ ] Manual check: after RhinoRun runs a command, pressing Enter at the command line repeats that command, not RhinoRun
- [ ] Manual check: the first RhinoRun offers the alias in a message box, and Yes adds it
- [ ] Manual check: PasteAs with cells copied from a spreadsheet (tab separated) and from a text editor, and the Paste As dialog in dark mode
- [ ] Manual check: a click on a module plug-in's Enabled box in Options > Plug-ins shows on the dashboard after it opens again, and the other way round
- [ ] Manual check: with Ask to load disabled plug-ins on, typing a command of a plug-in switched off in Power Toys asks before loading it
- [ ] Manual check: a module plug-in installed from the Package Manager appears on the dashboard after Rhino restarts
- [ ] Manual check: a button Ctrl+dragged onto the Custom tab is still there after Rhino restarts, and one Shift+dragged off stays gone
- [ ] Manual check: the Custom tab docked into another container stays there after Rhino restarts, and showing it at startup does not open a second container
- [ ] Manual check: with Layer Color Double-Click on, a single click on a layer's color swatch opens Rhino's color picker once, and a double-click on it opens a picker only once
- [ ] Manual check: with Layer Color Double-Click on and several layers selected, a double-click on one of their swatches that reaches the panel (the first click after resizing a column) colors all of them in one undo step
- [ ] Manual check: with Layer Color Double-Click on, the Layers panel floated, docked again, and closed and opened again still answers a double-click on a swatch
- [ ] Manual check: a double-click on a layer's name in the Layers panel still makes it current with Layer Color Double-Click on
- [x] Manual check: Shift+drag moves a button of the sidebar on the left to another place on it, and onto another toolbar, and the move is still there after Rhino restarts
- [x] Manual check: Ctrl+drag copies a button of the sidebar on the left to another toolbar and leaves the original in place
- [x] Manual check: Shift+drag off the toolbar removes a button of the sidebar on the left after Rhino asks to confirm, and it stays gone after Rhino restarts
- [ ] Manual check: the Drag and Drop Panel Icons card on the dashboard reads well in Rhino's dark mode, and its tip prints once on the first start

## Packaging and Release

Next version: patch.

- [x] A yak package built from `dist/` installs and loads, with the Custom tab, without any development setting
- [x] Choose the public product and package name before publishing: Rhino Power Toys, package `rhino-powertoys`
- [x] Publish the repository and its documentation site
- [ ] Move the build workflow to versions of actions/checkout, actions/setup-dotnet and actions/upload-artifact that run on Node.js 24 (GitHub warns that the current ones target Node.js 20)
- [x] Push a `v1.0.0-alpha.0.0.0` tag so the build workflow attaches the package to a release
- [ ] Push the package to the Rhino package server
- [ ] Submit the plug-in to Food4Rhino

## Rhino 9

Next version: major.

- [ ] Build and test against Rhino 9 once it is released; Rhino 9 edits toolbar files again, so the Custom toolbar store may need changes
- [ ] Check the Layers panel controls Layer Color Double-Click looks for

## Mac

Next version: minor.

- [ ] Test every module on Rhino 8 for Mac
- [ ] Check that the Custom toolbar and the dashboard work in Rhino for Mac's own window layout
