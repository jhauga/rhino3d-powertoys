# Changelog

All notable changes to Rhino Power Toys are documented in this file. The format
is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and
versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0-alpha.0.0.0] - 2026-11-30

### Added

- The repository: README with Getting Started, MIT license, roadmap in
  TODO.md, documentation site and its Pages workflow, logo and icon.
- A Known limits page: what the plugin cannot do in Rhino 8, and why.
- The documentation site: installation (including a yak package), one page
  per module, the module contract for plug-in authors, and known limits.
- A banner, an icon for every module on the dashboard and in the docs, a
  plug-in icon drawn for 16 and 24 px, and demo animations of PowerRename
  for Layers and Rhino Run.
- `manifest.yml` for the Rhino package server, and a build workflow that
  builds the plug-in and runs the unit tests on every push, and attaches
  the yak package to the release of a version tag.
- The plugin, which loads when Rhino 8 starts and hosts small modules that
  each turn on or off by themselves, at once.
- The dashboard: a Power Toys window, opened by the `PowerToys` command,
  and a Power Toys page in Rhino Options, showing the same state, with each
  module's tier, status and switch.
- `-PowerToys` for macros: one Off/On option per module, and `List`.
- A module that throws is turned off with its reason shown, while Rhino and
  the other modules carry on.
- The scripting object `rs.GetPlugInObject("RhinoPowerToys")` with
  `Version`, `ListModules` and `IsModuleEnabled`.
- Unit, smoke and regression test suites, run in Rhino on .NET 8 and .NET 10.
- Preserve Parent Layer Color: a new sublayer takes its parent's color, in
  an undo step of its own. Layers from Open, Import, Insert, Paste and
  worksessions, layers brought back by Undo or Redo, and sublayers with a
  color of their own keep their colors. Settings: also copy the print color,
  and override random colors.
- PowerRename for Layers: `PowerRenameLayers` renames many layers at once
  with a live preview, PowerRename's search, replace, options, placeholders
  and text formatting, and flags for empty, invalid and duplicate names.
  Apply is one undo step, Apply without closing one step per click.
  `-PowerRenameLayers` takes the same options for macros and lists the rows
  it skipped.
- Rhino Run: `RhinoRun` opens a search box at the cursor for commands,
  aliases, layers, named views and CPlanes, blocks, display modes and
  Power Toys modules, with prefixes, a calculator, Shift+Enter and Ctrl+Enter
  on layers, and ranking by use. `-RhinoRun` acts on the top result for
  macros. The first run offers a short alias that is not already in use.
- Advanced Paste: `PasteAs` turns clipboard text into points, a polyline, an
  interpolated curve, a Text object, a layer color or layers, after a
  preview of the detected format, the count, the first rows and the skipped
  lines. Each paste undoes in one step. `-PasteAs` takes the format for
  macros.
- Layer Color Double-Click (Experimental, off until turned on): a
  double-click on a layer's color or print color swatch in the Layers panel
  opens Rhino's color picker, and the color goes to that layer or to every
  selected layer it belongs to, in one undo step. It waits while the Layers
  panel has never been shown and attaches again whenever the panel is shown.
- Drag and Drop Panel Icons: a dashboard card and a one-time tip that
  explain Rhino's own gestures for moving, copying, removing and editing
  toolbar buttons, the sidebar on the left included.
- Custom Toolbar: a toolbar named Custom, shipped empty in
  `RhinoPowerToys.rui` beside the plug-in, shown when Rhino starts (a
  setting), with a one-time tip on filling it and the
  `PowerToysCustomToolbar` command.
- Plugin Modules: installed plug-ins marked with
  `[assembly: AssemblyMetadata("RhinoPowerToys.Module", "1")]` appear on
  the dashboard as External modules. Their switch is Rhino's own load
  protection; a plug-in marked for another contract is listed as
  incompatible. **Rescan plug-ins** looks again.
