# Rhino Run

![Rhino Run icon](../assets/modules/rhino-run.svg)

**Tier: Supported.** On until turned off.

A search box at the cursor that runs commands and finds layers, views,
blocks and display modes.

![Rhino Run finding a command, a layer and a sum](../assets/rhino-run.gif)

## Using it

Run `RhinoRun`, or give it an alias. The box opens at the cursor, on the
screen that holds it. Type a few letters; the results narrow as you type.

| Key | What it does |
| --- | --- |
| Enter | Runs the chosen result. |
| Up, Down | Choose another result. |
| Shift+Enter | On a layer: selects its objects. |
| Ctrl+Enter | On a layer: shows or hides it. |
| Esc | Closes the box. |

What Enter does with each kind of result:

| Result | Enter |
| --- | --- |
| A command or alias | Runs it. Pressing Enter at the command line afterwards repeats that command, not Rhino Run. |
| A layer | Makes it current. |
| A named view or named CPlane | Restores it in the active viewport. |
| A block | Starts inserting it. |
| A display mode | Sets it in the active viewport. |
| A Power Toys module | Turns it on or off. |
| A sum | Copies the result to the clipboard. |

## Prefixes

| Prefix | Searches |
| --- | --- |
| `>` | commands and aliases |
| `l` and a space | layers |
| `v` and a space | named views and CPlanes |
| `b` and a space | blocks |
| `d` and a space | display modes |
| `=` | math, such as `=2*(3+4)` or `=sqrt(2)*10`; angles are in radians, as in Rhino's own calculator |

Without a prefix, every kind is searched. Results you use often rank higher.

## The alias

The first time it runs, Rhino Run offers to add a short alias, such as `rr`,
that no command or alias already uses. You can also add one yourself in
Options > Aliases, with the macro `_RhinoRun`.

## For macros

`-RhinoRun` takes the query at the command line and acts on the top result.
`Action=Shift` and `Action=Ctrl` work like Shift+Enter and Ctrl+Enter:

```text
_-RhinoRun "l Walls"
_-RhinoRun _Action=_Shift "l Walls"
```

## Settings

The dashboard shows how many results are remembered for ranking (at most
200), with **Forget usage** to clear them.

[Back to the overview](../index.md)
