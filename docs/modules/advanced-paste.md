# Advanced Paste

![Advanced Paste icon](../assets/modules/advanced-paste.svg)

**Tier: Supported.** On until turned off.

Text on the clipboard pasted as points, curves, text, a layer color or
layers.

## Using it

Copy text, from a spreadsheet, a text editor or anywhere else, then run
`PasteAs`. A dialog shows what the text can become before anything is made:
the detected format, how many items it holds, the first five rows, and every
line it would skip, with the reason. Pick a format and click **Paste**.

| Format | Reads | Makes |
| --- | --- | --- |
| Points | One point per line: `x,y,z`, `x y z`, tab-separated or CSV, with an optional header row. Two values mean z = 0. The decimal separator is always a point. | A point for each line. |
| Polyline | The same lines. | One polyline through the points. |
| Curve | The same lines. | One degree 3 curve through the points. |
| Text | Any text. | A Text object at a point you pick. |
| Layer color | `#FF8800`, `#F80` or `255,136,0`. | The color of the layers selected in the Layers panel, or of the current layer. |
| Layers | One layer path per line, with `::` between levels, such as `Building::Walls::Interior`. | The layers. Layers that already exist are reused. |

When Preserve Parent Layer Color is on, new sublayers from Layers get their
parent's color. Each paste is one undo step.

## Example

These lines, copied from a spreadsheet, become three points or a polyline
through them:

```text
x,y,z
0,0,0
10,0,0
10,5,2.5
```

## For macros

`-PasteAs` takes the format at the command line, from the formats the
clipboard text allows:

```text
_-PasteAs _Format=_Polyline _Enter
```

[Back to the overview](../index.md)
