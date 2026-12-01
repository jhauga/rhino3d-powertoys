# PowerRename for Layers

![PowerRename for Layers icon](../assets/modules/powerrename-for-layers.svg)

**Tier: Supported.** On until turned off.

Renames many layers at once, with a preview of every new name.

![PowerRename for Layers renaming four layers](../assets/powerrename-for-layers.gif)

## Using it

Run `PowerRenameLayers`. The window lists the layers in their tree, with the
new name of each one next to it, updated as you type.

- **Search for** and **Replace with** take plain text, or regular expressions
  with **Use regular expressions** on (`$1` and the other groups work in the
  replacement).
- **Match all occurrences** replaces every match in a name, not only the
  first. **Case sensitive** tells `Wall` from `wall`.
- **Enumerate items** numbers the renamed layers: `${}` in the replacement
  becomes 0, 1, 2, and `${start=10;increment=5;padding=3}` sets where the
  numbers start, the step and the width.
- **Random string values** fills `${rstringalnum=4}`, `${rstringalpha=4}`,
  `${rstringdigit=4}` and `${ruuidv4}`.
- The date and time of the rename: `$YYYY $YY $MM $DD $hh $mm $ss`.
- The layer itself: `$PARENT` (its parent's name), `$DEPTH`, `$OBJECTS`
  (how many objects it holds), `$COLOR` (as `#RRGGBB`) and `$LINETYPE`.
- **lowercase**, **UPPERCASE**, **Title Case** and **Capitalize Every Word**
  change the case of the new names.
- **Include** chooses the layers: **Parent layers** (layers with sublayers),
  **Child layers** (layers without sublayers) and **Sublayers of selected
  layers**.
- **Layers**: the layers selected in the Layers panel, or all layers.

Clear a row's Include box to leave that layer out. Click the Renamed header
to show only the layers that change.

A new name that is empty, not a valid layer name, or already used by another
layer at the same level is flagged in the Problem column. **Apply** stays off
until every flagged row is fixed or left out.

**Apply** renames and closes, as one undo step. **Apply without closing**
renames and keeps the window open, one undo step per click. Swapped names
(`A` to `B` and `B` to `A`) work too.

## For macros

`-PowerRenameLayers` takes the same options at the command line:

```text
_-PowerRenameLayers _Search "Wall" _Replace "Fence" _Scope=_All _Enter
_-PowerRenameLayers _Search "^(.*)$" _Replace "$1 ${start=1;padding=2}" _Regex=_Yes _Enumerate=_Yes _Enter
```

The options are `Search`, `Replace`, `Regex`, `MatchAll`, `CaseSensitive`,
`Enumerate`, `Random`, `Format` (`None`, `Lower`, `Upper`, `Title`,
`Capitalize`), `IncludeParents`, `IncludeChildren`, `IncludeSublayers` and
`Scope` (`Selected`, `All`). It renames every layer it can and lists each
flagged one it skipped, with the reason.

## Settings

| Setting | Default |
| --- | --- |
| Restore search, replace and options when the window opens | Off |
| Autocomplete the search and replace boxes | On |
| Show recently used texts | On |
| Maximum number of recent items | 10 |

[Back to the overview](../index.md)
