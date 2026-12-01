# Layer Color Double-Click

![Layer Color Double-Click icon](../assets/modules/layer-color-double-click.svg)

**Tier: Experimental.** Off until turned on.

A double-click on a layer's color or print color swatch in the Layers panel
opens Rhino's color picker.

## What it does

The picked color goes to the layer whose swatch was double-clicked. When that
layer is one of several selected layers, every selected layer gets the color.
Either way the change is one undo step, named `Power Toys: layer color`.

Rhino 8 already opens its own color picker from a single click on a swatch.
That picker takes the second click of a double-click, so most of the time the
module has nothing to do. It answers a double-click that reaches the panel
without Rhino's picker opening, such as the first click after a column of the
Layers panel was resized.

A double-click on a layer's name is left to Rhino, which makes the layer
current.

## Turning it on

Open the Power Toys window, select Layer Color Double-Click and turn it on. If
the Layers panel has not been shown since Rhino started, the status reads
"Waiting for the Layers panel to open", and the module turns on by itself
when the panel opens. It follows the panel when it is floated, docked again,
or closed and opened again.

## When a Rhino update breaks it

The module reaches into the Layers panel, which is not part of Rhino's public
SDK. Before it turns on, it checks that it can find the layer grid and its
color and print color columns. When it cannot, the dashboard shows "Not
supported in this Rhino build" with what is missing, and the module stays
off. See [Known limits](../known-limits.md).

[Back to the overview](../index.md)
