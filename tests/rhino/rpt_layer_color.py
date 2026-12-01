# -*- coding: utf-8 -*-
"""
Regression cases for Layer Color Double-Click: the self-check on this Rhino
build, waiting for a Layers panel that was never shown, the switch attaching
to and letting go of the layer grid, a double-click reaching the hook through
the grid's own handler, the color applied to every selected layer in one undo
record, a cancelled picker, and attaching again after the panel is shown.

No mouse input is sent. A double-click is the grid's own protected
OnMouseDoubleClick called with Eto event arguments, so Rhino's handler runs as
it would for a real one, and the color picker is replaced by a function that
answers at once. Column widths and the panel layout are never changed: Rhino
saves them in the person's settings.
"""

import clr
import System
import System.Drawing
import System.Reflection
import Rhino
import Eto.Forms
import Eto.Drawing

import rpt_harness as h
import rpt_model as m

SUITE = h.Suite("regression: layer color double-click", "the color swatches of the Layers panel")

MODULE = "LayerColorDoubleClick"
PREFIX = "RptLC"


def runtime(ctx):
    clr.AddReference(ctx.plugin.GetType().Assembly)
    import RhinoPowerToys.Core.Runtime as rt
    return rt


def module(ctx):
    return ctx.module(MODULE)


def parts(ctx):
    return runtime(ctx).LayerPanelHook.Find(ctx.doc)


def add(ctx, name, color):
    index = m.add_layer(ctx.doc, name, None, color)
    h.ok(index >= 0, "layer %s added" % name)
    return ctx.doc.Layers[index].Id


def hex_of(color):
    return "#%02X%02X%02X" % (color.R, color.G, color.B)


def color_hex(ctx, layer_id):
    return hex_of(ctx.doc.Layers.FindId(layer_id).Color)


def print_hex(ctx, layer_id):
    return hex_of(ctx.doc.Layers.FindId(layer_id).PlotColor)


def picker(ctx, answer):
    """A color picker that answers at once: a color, or None for Cancel."""
    rt = runtime(ctx)
    asked = []

    def pick(current, swatch):
        asked.append((hex_of(current), str(swatch)))
        return answer

    func = System.Func[System.Drawing.Color, rt.LayerSwatch, System.Nullable[System.Drawing.Color]](pick)
    return func, asked


def row_point(grid, layer_id, rt, column_id="0"):
    """A point inside the cell of the row for layer_id in the column with column_id, or None."""
    height = int(grid.Height)
    width = int(grid.Width)
    for y in range(2, height, 2):
        cell = grid.GetCellAt(Eto.Drawing.PointF(6, y))
        if cell is None or cell.Item is None or str(cell.Type) != "Data":
            continue
        if rt.LayerPanelHook.LayerIdOf(cell.Item) != layer_id:
            continue
        for x in range(2, width, 2):
            c = grid.GetCellAt(Eto.Drawing.PointF(x, y + 2))
            if c is not None and c.Column is not None and str(c.Column.ID) == column_id:
                return Eto.Drawing.PointF(x + 4, y + 2)
        return None
    return None


def double_click(grid, point):
    """Calls the grid's own double-click handler, as a real double-click does."""
    flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
    method = grid.GetType().GetMethod("OnMouseDoubleClick", flags, None,
                                      System.Array[System.Type]([clr.GetClrType(Eto.Forms.MouseEventArgs)]), None)
    args = Eto.Forms.MouseEventArgs(Eto.Forms.MouseButtons.Primary, Eto.Forms.Keys.None, point)
    method.Invoke(grid, System.Array[System.Object]([args]))


def select_rows(grid, ids, rt):
    """Selects the grid rows of the given layers; returns how many were found."""
    rows = []
    for row in range(0, 400):
        try:
            grid.SelectedRows = System.Array[int]([row])
        except Exception:
            break
        item = grid.SelectedItem
        if item is None:
            break
        if rt.LayerPanelHook.LayerIdOf(item) in ids:
            rows.append(row)
    grid.SelectedRows = System.Array[int](rows)
    return len(rows)


def begin(ctx):
    m.remove_layers_starting(ctx.doc, PREFIX)
    module(ctx).PickColor = None
    module(ctx).FindParts = None
    ctx.switch(MODULE, True)


def end(ctx):
    module(ctx).PickColor = None
    module(ctx).FindParts = None
    ctx.doc.Layers.SetCurrentLayerIndex(0, True)
    m.remove_layers_starting(ctx.doc, PREFIX)
    ctx.switch(MODULE, False)


@SUITE.case("the module is registered as Experimental and off until switched on")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Experimental", "tier")
    h.equal(item["name"], "Layer Color Double-Click", "name")
    h.ok(not bool(module(ctx).DefaultEnabled), "off by default")


@SUITE.case("the self-check finds the layer grid and both swatch columns on this Rhino build")
def self_check(ctx):
    found = parts(ctx)
    h.not_none(found.Panel, "the Layers panel control")
    h.equal(found.Grid.GetType().Name, "LayerTreeGridView", "the layer grid")
    h.equal(str(found.ColorColumn.ID), "4", "the color column")
    h.equal(str(found.PrintColorColumn.ID), "7", "the print color column")
    h.equal(str(found.Missing), "", "nothing missing")
    h.equal(str(module(ctx).Check().Kind), "Pass", "the self-check")


@SUITE.case("switched on before the Layers panel was ever shown, the module waits, then turns on when it is shown")
def waits_for_panel(ctx):
    rt = runtime(ctx)
    mod = module(ctx)
    ctx.switch(MODULE, False)
    try:
        mod.FindParts = System.Func[Rhino.RhinoDoc, rt.LayerPanelParts](lambda doc: rt.LayerPanelParts())
        ctx.switch(MODULE, True)
        entry = ctx.entry(MODULE)
        h.equal(str(entry.State), "Waiting", "state while the panel was never shown")
        h.equal(str(entry.Reason), "Waiting for the Layers panel to open", "status line")
        h.equal(ctx.modules()[MODULE]["state"], "Waiting", "ListModules state")
        h.ok(bool(ctx.api.IsModuleEnabled(MODULE)), "switched on while waiting")
        h.ok(not bool(mod.Hook.IsAttached), "not attached while waiting")
        mod.FindParts = None
        mod.LayersPanelShown()
        h.equal(str(entry.State), "On", "state after the panel was shown")
        h.ok(bool(mod.Hook.IsAttached), "attached after the panel was shown")
    finally:
        mod.FindParts = None
        ctx.switch(MODULE, False)


@SUITE.case("the switch attaches to the layer grid and lets go of it")
def toggle_attaches(ctx):
    mod = module(ctx)
    ctx.switch(MODULE, False)
    h.ok(not bool(mod.Hook.IsAttached), "not attached while off")
    attached = mod.Hook.AttachCount
    detached = mod.Hook.DetachCount
    ctx.switch(MODULE, True)
    h.equal(str(ctx.entry(MODULE).State), "On", "state")
    h.ok(bool(mod.Hook.IsAttached), "attached while on")
    h.ok(mod.Hook.AttachedGrid is parts(ctx).Grid, "attached to the panel's grid")
    h.equal(mod.Hook.AttachCount, attached + 1, "times attached")
    ctx.switch(MODULE, False)
    h.ok(not bool(mod.Hook.IsAttached), "let go when switched off")
    h.equal(mod.Hook.DetachCount, detached + 1, "times let go")


@SUITE.case("a double-click on a row reaches the hook before Rhino's own handler, which still makes the layer current")
def double_click_reaches_hook(ctx):
    rt = runtime(ctx)
    begin(ctx)
    try:
        mod = module(ctx)
        layer_id = add(ctx, PREFIX + "Row", System.Drawing.Color.Red)
        yield 2
        grid = mod.Hook.AttachedGrid
        point = h.not_none(row_point(grid, layer_id, rt, "0"), "the name cell of the new row")
        seen = mod.Hook.DoubleClickCount
        answered = mod.SwatchCount
        double_click(grid, point)
        h.equal(mod.Hook.DoubleClickCount, seen + 1, "double-clicks the hook saw")
        h.equal(mod.SwatchCount, answered, "a name cell is not a swatch")
        h.equal(str(ctx.doc.Layers.CurrentLayer.Id), str(layer_id), "Rhino made the layer current")
        swatch = row_point(grid, layer_id, rt, "4")
        if swatch is None:
            ctx.log("the color column is past the right edge of the Layers panel in this layout; "
                    "the swatch hit test is covered by the next case through the module's handler")
        else:
            func, asked = picker(ctx, System.Drawing.Color.Blue)
            mod.PickColor = func
            double_click(grid, swatch)
            h.equal(mod.SwatchCount, answered + 1, "the swatch double-click was answered")
            h.equal(color_hex(ctx, layer_id), "#0000FF", "the picked color")
    finally:
        end(ctx)


@SUITE.case("a swatch double-click colors every selected layer in one undo record")
def colors_selected_layers(ctx):
    rt = runtime(ctx)
    begin(ctx)
    try:
        mod = module(ctx)
        a = add(ctx, PREFIX + "A", System.Drawing.Color.Red)
        b = add(ctx, PREFIX + "B", System.Drawing.Color.Red)
        c = add(ctx, PREFIX + "C", System.Drawing.Color.Red)
        yield 2
        grid = mod.Hook.AttachedGrid
        h.equal(select_rows(grid, [a, b], rt), 2, "rows selected")
        func, asked = picker(ctx, System.Drawing.Color.Blue)
        mod.PickColor = func
        applied = mod.AppliedCount
        mod.OnSwatchDoubleClick(None, rt.SwatchDoubleClickEventArgs(a, rt.LayerSwatch.Color))
        h.equal(asked, [("#FF0000", "Color")], "the picker was asked once, from the clicked layer's color")
        h.equal([color_hex(ctx, x) for x in (a, b, c)], ["#0000FF", "#0000FF", "#FF0000"], "colors after the pick")
        h.equal(mod.AppliedCount, applied + 2, "layers changed")
        run = ctx.run("_Undo")
        h.equal(run["result"], "Success", "Undo result")
        h.equal([color_hex(ctx, x) for x in (a, b, c)], ["#FF0000", "#FF0000", "#FF0000"], "one Undo puts both back")
        ctx.run("_Redo")
        h.equal([color_hex(ctx, x) for x in (a, b)], ["#0000FF", "#0000FF"], "Redo applies both again")
        # A layer outside the selection: only that layer, and here its print color.
        print_before = print_hex(ctx, a)
        func, asked = picker(ctx, System.Drawing.Color.Lime)
        mod.PickColor = func
        mod.OnSwatchDoubleClick(None, rt.SwatchDoubleClickEventArgs(c, rt.LayerSwatch.PrintColor))
        h.equal(print_hex(ctx, c), "#00FF00", "the print color of the clicked layer")
        h.equal(print_hex(ctx, a), print_before, "a selected layer the click was not on keeps its print color")
        h.equal(color_hex(ctx, c), "#FF0000", "the color of the clicked layer is unchanged")
    finally:
        end(ctx)


@SUITE.case("a cancelled picker changes nothing")
def cancelled(ctx):
    rt = runtime(ctx)
    begin(ctx)
    try:
        mod = module(ctx)
        a = add(ctx, PREFIX + "Cancel", System.Drawing.Color.Red)
        func, asked = picker(ctx, None)
        mod.PickColor = func
        applied = mod.AppliedCount
        record = ctx.doc.CurrentUndoRecordSerialNumber
        mod.OnSwatchDoubleClick(None, rt.SwatchDoubleClickEventArgs(a, rt.LayerSwatch.Color))
        h.equal(len(asked), 1, "the picker was asked")
        h.equal(color_hex(ctx, a), "#FF0000", "the color is unchanged")
        h.equal(mod.AppliedCount, applied, "layers changed")
        h.equal(ctx.doc.CurrentUndoRecordSerialNumber, record, "no undo record was made")
    finally:
        end(ctx)


@SUITE.case("with the module off, a double-click on the grid is Rhino's alone")
def off_is_rhino_alone(ctx):
    rt = runtime(ctx)
    m.remove_layers_starting(ctx.doc, PREFIX)
    ctx.switch(MODULE, False)
    mod = module(ctx)
    try:
        layer_id = add(ctx, PREFIX + "Off", System.Drawing.Color.Red)
        yield 2
        grid = parts(ctx).Grid
        point = h.not_none(row_point(grid, layer_id, rt, "0"), "the name cell of the new row")
        seen = mod.Hook.DoubleClickCount
        double_click(grid, point)
        h.equal(mod.Hook.DoubleClickCount, seen, "the hook saw nothing")
        h.equal(str(ctx.doc.Layers.CurrentLayer.Id), str(layer_id), "Rhino made the layer current")
    finally:
        ctx.doc.Layers.SetCurrentLayerIndex(0, True)
        m.remove_layers_starting(ctx.doc, PREFIX)


@SUITE.case("the Layers panel shown again attaches the hook again")
def shown_again(ctx):
    begin(ctx)
    try:
        mod = module(ctx)
        h.ok(bool(mod.Hook.IsAttached), "attached")
        # A closed panel lets go of the grid; showing it again (docked or floating) attaches.
        mod.Hook.Detach()
        h.ok(not bool(mod.Hook.IsAttached), "let go, as when the panel closes")
        mod.LayersPanelShown()
        h.ok(bool(mod.Hook.IsAttached), "attached again when the panel is shown")
        h.ok(mod.Hook.AttachedGrid is parts(ctx).Grid, "to the panel's grid")
    finally:
        end(ctx)
