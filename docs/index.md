# Rhino Power Toys

![Rhino Power Toys](assets/banner.png)

A Rhino 8 plugin that hosts small modules, each one turned on or off by
itself from one dashboard: Rhino behavior from earlier versions brought back,
quality-of-life tools, and other installed plug-ins.

Current version: `1.0.0-alpha.0.0.0`.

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

3. **Run.** Drag `src/RhinoPowerToys/bin/Release/net8.0/RhinoPowerToys.rhp`
   onto an open Rhino window. Rhino loads it and loads it again every time
   Rhino starts. [Installation](installation.md) covers the other ways,
   including a yak package.
4. **Check it works.** Type `PowerToys` at Rhino's command line. The
   Power Toys window opens, and Rhino prints:

   ```text
   Power Toys: Rhino Power Toys 1.0.0-alpha.0.0.0
   ```

## The dashboard

Every module turns on or off by itself, and the change applies at once. The
same dashboard appears in the window the `PowerToys` command opens and on the
Power Toys page in Rhino Options. Each module shows its tier, its status and
its settings.

For macros and toolbar buttons, `-PowerToys` has one Off/On option per
module, and `List` prints every module with its tier and state:

```text
_-PowerToys _ParentLayerColor=_Off _Enter
_-PowerToys _List _Enter
```

A module that runs into an error is turned off on its own, with the reason
on the dashboard, while Rhino and the other modules carry on. Its switch is
kept, so it tries again the next time Rhino starts, or at once with
**Turn on again**.

## Tiers

| Tier | Meaning |
| --- | --- |
| Supported | Uses only Rhino's public SDK. |
| Experimental | Reaches into Rhino's own user interface, so a Rhino update may break it. Off until turned on. |
| External | Another installed plug-in. Turning it off stops Rhino from loading it. |

## Modules

| Icon | Module | Tier | What it does |
| --- | --- | --- | --- |
| ![Preserve parent layer color icon](assets/modules/preserve-parent-layer-color.svg) | [Preserve Parent Layer Color](modules/preserve-parent-layer-color.md) | Supported | A new sublayer takes its parent's color, as before Rhino 8. |
| ![Layer color double click icon](assets/modules/layer-color-double-click.svg) | [Layer Color Double-Click](modules/layer-color-double-click.md) | Experimental | A double-click on a layer's color swatch opens the color picker, for every selected layer. |
| ![Drag and drop panel icons icon](assets/modules/drag-and-drop-panel-icons.svg) | [Drag and Drop Panel Icons](modules/drag-and-drop-panel-icons.md) | Supported | Rhino's gestures for moving, copying and removing toolbar buttons, explained. |
| ![Custom toolbar icon](assets/modules/custom-toolbar.svg) | [Custom Toolbar](modules/custom-toolbar.md) | Supported | A toolbar named Custom for your own tools, shown when Rhino starts. |
| ![Powerrename for layers icon](assets/modules/powerrename-for-layers.svg) | [PowerRename for Layers](modules/powerrename-for-layers.md) | Supported | Rename many layers at once, with a preview of every new name. |
| ![Rhino run icon](assets/modules/rhino-run.svg) | [Rhino Run](modules/rhino-run.md) | Supported | A search box that runs commands and finds layers, views, blocks and display modes. |
| ![Advanced paste icon](assets/modules/advanced-paste.svg) | [Advanced Paste](modules/advanced-paste.md) | Supported | Clipboard text pasted as points, curves, text, a layer color or layers. |
| | [Plugin Modules](modules/plugin-modules.md) | External | Other installed plug-ins, hosted with their own switch. |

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

## Pages

- [Installation](installation.md)
- [Module contract for plug-in authors](module-contract-v1.md)
- [Known limits](known-limits.md)
- [Source code](https://github.com/jhauga/rhino3d-powertoys)
- [Changelog](https://github.com/jhauga/rhino3d-powertoys/blob/main/CHANGELOG.md)
