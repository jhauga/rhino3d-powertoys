# Custom Toolbar

![Custom Toolbar icon](../assets/modules/custom-toolbar.svg)

**Tier: Supported.** On until turned off.

A toolbar named Custom for your own tools.

## What it does

The plug-in ships an empty toolbar named Custom, in `RhinoPowerToys.rui`
beside `RhinoPowerToys.rhp`. Rhino opens that file when the plug-in loads.
With **Show the Custom tab when Rhino starts** on, the module shows the tab
on every start. The first time, Rhino puts the tab in a container of its own,
which you can dock or drag into another container. A tip on filling it is
printed once.

## Filling it

- Ctrl+drag a button from any toolbar onto the Custom tab to copy it there.
- Shift+drag a button on the Custom tab to move it.
- Shift+drag a button off the Custom tab to remove it.
- Shift+right-click a button to edit it.

Rhino keeps your changes when it closes and puts them back when it starts.

## Command

`PowerToysCustomToolbar` shows the Custom tab at any time. It works in
macros too.

## Settings

| Setting | Default | What it does |
| --- | --- | --- |
| Show the Custom tab when Rhino starts | On | Shows the tab on every start. Turn it off to keep the tab closed. |

The dashboard also has a **Show the Custom tab** button.

## Limits

There is no capture mode that adds a button by clicking it on another
toolbar: Rhino cannot stop a clicked command before it runs. Use Ctrl+drag.
See [Known limits](../known-limits.md).

[Back to the overview](../index.md)
