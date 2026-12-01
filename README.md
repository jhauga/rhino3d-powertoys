# Rhino Power Toys

> `Ctrl + click` to visit [rhino3d powertoys docs](https://jhauga.github.io/rhino3d-powertoys/)

![Rhino Power Toys](docs/assets/banner.png)

A Rhino 8 plugin that hosts small modules, each one turned on or off by
itself from one dashboard: Rhino behavior from earlier versions brought back,
quality-of-life tools, and other installed plug-ins.

Current version: `1.0.0-alpha.0.0.0` (see [CHANGELOG.md](CHANGELOG.md)).

## Getting Started

1. **Download.** Clone the repository:

   ```shell
   git clone https://github.com/jhauga/rhino3d-powertoys.git
   cd rhino3d-powertoys
   ```

2. **Install.** Install the .NET 8 SDK (or newer) and Rhino 8 for Windows,
   service release 8.20 or later, then build the plugin:

   ```shell
   dotnet build src/RhinoPowerToys/RhinoPowerToys.csproj -c Release
   ```

   The plugin builds to `src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rhp`.

3. **Run.** Drag `RhinoPowerToys.rhp` from the build output onto an open
   Rhino window. Rhino loads it and loads it again every time Rhino starts.
   To try a build without registering it, start Rhino from a command prompt
   with `RHINO_PACKAGE_DIRS` set to the build output:

   ```bat
   set "RHINO_PACKAGE_DIRS=%CD%\src\RhinoPowerToys\bin\Release\net8.0\"
   "C:\Program Files\Rhino 8\System\Rhino.exe"
   ```

4. **Check it works.** Type `PowerToys` at Rhino's command line. The
   Power Toys window opens, and Rhino prints:

   ```text
   Power Toys: Rhino Power Toys 1.0.0-alpha.0.0.0
   ```

To install a yak package instead, see [Installation](docs/installation.md).

Rebuilding while Rhino is open works: a running Rhino keeps the loaded `.rhp`
locked, so the build moves the locked file aside (as
`RhinoPowerToys.rhp.locked-*`) and writes a fresh one next to it. The new
build loads on the next Rhino start.

## The Dashboard

Every module turns on or off by itself, and the change applies at once. The
same dashboard appears in two places:

- the window the `PowerToys` command opens;
- the Power Toys page in Rhino Options.

For macros and toolbar buttons, `-PowerToys` has one Off/On option per
module, and `List` prints every module with its tier and state:

```text
_-PowerToys _ParentLayerColor=_Off _Enter
_-PowerToys _List _Enter
```

Each module carries a tier:

| Tier | Meaning |
| --- | --- |
| Supported | Uses only Rhino's public SDK. |
| Experimental | Reaches into Rhino's own user interface, so a Rhino update may break it. Off until turned on. |
| External | Another installed plug-in. Turning it off stops Rhino from loading it. |

A module that runs into an error is turned off on its own, with the reason
on the dashboard, while Rhino and the other modules carry on. Its switch is
kept, so it tries again the next time Rhino starts, or at once with
**Turn on again**.

## Modules

| Module | Tier | What it does |
| --- | --- | --- |
| [Preserve Parent Layer Color](docs/modules/preserve-parent-layer-color.md) | Supported | A new sublayer takes its parent's color, as it did before Rhino 8, in an undo step of its own. Layers that come from a file (Open, Import, Insert, Paste, a worksession) keep their colors, and so does a sublayer that came with a color of its own unless **Override random colors** is on. **Also copy the print color** copies the parent's print color too. |
| [Layer Color Double-Click](docs/modules/layer-color-double-click.md) | Experimental | A double-click on a layer's color or print color swatch in the Layers panel opens Rhino's color picker. The color goes to that layer, or to every selected layer when it is one of them, in one undo step. Rhino 8 already opens its picker from a single click on the swatch; when it does, the double-click goes to that picker and this module stays out of the way. Off until turned on. |
| [Drag and Drop Panel Icons](docs/modules/drag-and-drop-panel-icons.md) | Supported | Rhino's own gestures for arranging toolbar buttons, the sidebar on the left included: Shift+drag moves a button to another place or toolbar, Ctrl+drag copies it, Shift+drag off the toolbar removes it, and Shift+right-click opens the Button Editor. Rhino keeps the changes. Power Toys adds nothing to Rhino here; the dashboard card lists the gestures, **Print the gestures** prints them, and a tip shows them once. |
| [Custom Toolbar](docs/modules/custom-toolbar.md) | Supported | A toolbar named Custom for your own tools, shown when Rhino starts (a setting, on by default). Ctrl+drag a button from any toolbar onto it to copy it there, Shift+drag a button off it to remove it; Rhino keeps your changes. The first time, Rhino puts the tab in a container of its own, which you can dock or drag into another container. `PowerToysCustomToolbar` shows the tab at any time. |
| [PowerRename for Layers](docs/modules/powerrename-for-layers.md) | Supported | `PowerRenameLayers` renames many layers at once, with a preview of every new name: search and replace with plain text or regular expressions (`$1` groups), numbering (`${start=1;padding=2}`), random text (`${rstringalnum=4}`), the date (`$YYYY $MM $DD`), the layer's parent, depth, object count, color and linetype (`$PARENT $DEPTH $OBJECTS $COLOR $LINETYPE`), and lowercase, UPPERCASE, Title Case or Capitalize Every Word. A name that is empty, not valid, or already used at the same level is flagged and Apply stays off until it is fixed or left out. Every Apply is one undo step. For macros: `_-PowerRenameLayers _Search "Wall" _Replace "Fence" _Scope=_All _Enter` renames what it can and lists what it skipped. |
| [Rhino Run](docs/modules/rhino-run.md) | Supported | `RhinoRun` opens a search box at the cursor. Type a few letters and press Enter to run a command or alias, make a layer current, restore a named view or CPlane, insert a block, set the active viewport's display mode, or turn a Power Toys module on or off. On a layer, Shift+Enter selects its objects and Ctrl+Enter shows or hides it. Prefixes narrow the search: `>` for commands, then `l`, `v`, `b` and `d`, each followed by a space, for layers, named views, blocks and display modes, and `=` for math (`=2*(3+4)`, angles in radians as in Rhino; Enter copies the result). Results used often rank higher. On its first run it offers a short alias, such as `rr`, never one already in use. For macros: `_-RhinoRun "l Walls"`. |
| [Advanced Paste](docs/modules/advanced-paste.md) | Supported | `PasteAs` reads text from the clipboard and shows what it can become before anything is made: points (one per line, `x,y,z`, `x y z`, tab-separated or CSV, with an optional header row; two values mean z = 0; always a decimal point), a polyline or a degree 3 interpolated curve through them, a Text object at a picked point, a layer color (`#FF8800`, `#F80` or `255,136,0`) for the selected layers or else the current one, or layers (one path per line, `::` between levels, existing layers reused, new sublayers given their parent's color when Preserve Parent Layer Color is on). The dialog shows the detected format, the count, the first five rows and every line it would skip, with the reason. Each paste undoes in one step. For macros: `_-PasteAs _Format=_Polyline _Enter`. |
| [Plugin Modules](docs/modules/plugin-modules.md) | External | Another installed plug-in that marks itself as a Power Toys module appears on the dashboard with its own switch. The switch is Rhino's own load protection, the Enabled box in Options > Plug-ins, so the two always agree. Turning off a plug-in that is already loaded takes effect when Rhino restarts, unless the plug-in checks Power Toys at the start of its commands. Power Toys looks for modules when Rhino starts and whenever the dashboard opens, or with **Rescan plug-ins**. |

![PowerRename for Layers renaming four layers](docs/assets/powerrename-for-layers.gif)

![Rhino Run finding a command, a layer and a sum](docs/assets/rhino-run.gif)

## Making a plug-in a module

Add one line to the plug-in's `Properties/AssemblyInfo.cs`:

```csharp
[assembly: System.Reflection.AssemblyMetadata("RhinoPowerToys.Module", "1")]
```

Power Toys reads the line from the plug-in file without loading it. The plug-in needs no
reference to Power Toys and works the same without it. To stop at once when it is
switched off, a command can ask `IsModuleEnabled` on the scripting object below,
with the plug-in's own id. The [module contract](docs/module-contract-v1.md) has
the code and the rules.

## Scripting

```python
import json
import rhinoscriptsyntax as rs

powertoys = rs.GetPlugInObject("RhinoPowerToys")
print(powertoys.Version)
for module in json.loads(powertoys.ListModules()):
    print(module["id"], module["state"])
print(powertoys.IsModuleEnabled("ParentLayerColor"))
```

`IsModuleEnabled` takes a module id or a plug-in GUID. It returns false only
for a module that Power Toys hosts and that is switched off.

## Tests

See [tests/README.md](tests/README.md).

## Documentation

The full documentation is on the [site](https://jhauga.github.io/rhino3d-powertoys/):

- [Installation](docs/installation.md)
- One page per module, linked from the table above
- [Module contract for plug-in authors](docs/module-contract-v1.md)
- [Known limits](docs/known-limits.md)

## License

MIT. See [LICENSE](LICENSE).
