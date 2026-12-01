# Preserve Parent Layer Color

![Preserve Parent Layer Color icon](../assets/modules/preserve-parent-layer-color.svg)

**Tier: Supported.** On until turned off.

A new sublayer takes its parent's color, as it did before Rhino 8.

## What it does

When a sublayer is added (with the New Sublayer button of the Layers panel,
`-Layer _New`, a script, or any other way), the module gives it its parent's
color right after Rhino adds it. The change is an undo step of its own: Undo
once puts back the color Rhino gave the layer, and Undo again removes the
layer.

These layers keep their own colors:

- layers that come from a file: Open, Import, Insert, Paste and worksessions;
- layers brought back by Undo or Redo;
- reference layers (worksession and linked-block layers);
- a sublayer that already has a color other than Rhino's default new-layer
  color, such as the random color Rhino 8 gives with right-click New
  Sublayer, unless **Override random colors** is on.

Layers that Advanced Paste makes from a list of paths follow the same rule,
inside the paste's own undo step.

## Settings

| Setting | Default | What it does |
| --- | --- | --- |
| Also copy the print color | Off | Copies the parent's print color too. |
| Override random colors | Off | Gives a new sublayer its parent's color even when Rhino gave it a random color. |

## Example

1. Make a layer named Walls and give it a red color.
2. With Walls selected in the Layers panel, click New Sublayer.
3. The new sublayer under Walls is red.

[Back to the overview](../index.md)
