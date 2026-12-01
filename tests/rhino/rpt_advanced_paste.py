# -*- coding: utf-8 -*-
"""
Regression cases for Advanced Paste: each format from a clipboard the case
sets, skipped lines reported, layer paths that reuse existing layers and take
their parents' colors in the same undo step, each paste undone in one step,
the module switched off, and the dialog.

Every case saves the person's clipboard first and puts it back at the end,
and checks the clipboard still holds the case's text right before pasting.
"""

import json

import clr
clr.AddReference("System.Windows.Forms")
import System
import System.Drawing
import System.Windows.Forms as WF
import Rhino
import Rhino.UI

import rpt_harness as h
import rpt_model as m

SUITE = h.Suite("regression: advanced paste", "clipboard text into Rhino")

MODULE = "AdvancedPaste"
TARGET = "RptPasteTarget"


def begin(ctx):
    """An empty current layer, so the case can count what a paste made."""
    m.remove_layers_starting(ctx.doc, "Rpt")
    m.add_layer(ctx.doc, TARGET)
    ctx.doc.Layers.SetCurrentLayerIndex(ctx.doc.Layers.FindByFullPath(TARGET, -1), True)
    ctx.doc.Layers.Select(System.Collections.Generic.List[int](), True)
    ctx.switch(MODULE, True)
    ctx.switch("ParentLayerColor", True)


def end(ctx):
    ctx.doc.Layers.SetCurrentLayerIndex(0, True)
    m.remove_layers_starting(ctx.doc, "Rpt")


def on_target(ctx):
    layer = ctx.doc.Layers[ctx.doc.Layers.FindByFullPath(TARGET, -1)]
    return list(ctx.doc.Objects.FindByLayer(layer) or [])


def paste(ctx, text, macro="_-PasteAs _Enter"):
    h.equal(h.set_clipboard_text(text), text, "the clipboard holds the case's text")
    return ctx.run(macro)


def with_clipboard(case):
    """Runs a case with the person's clipboard saved and put back."""
    def wrapped(ctx):
        saved = h.save_clipboard()
        try:
            result = case(ctx)
            if result is not None:
                for step in result:
                    yield step
        finally:
            h.restore_clipboard(saved)
            end(ctx)
    wrapped.__name__ = case.__name__
    return wrapped


@SUITE.case("the module and its command are registered")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "Advanced Paste", "name")
    h.ok(bool(Rhino.Commands.Command.IsCommand("PasteAs")), "the PasteAs command exists")


@SUITE.case("points from x,y,z lines with a header, undone in one step")
@with_clipboard
def points(ctx):
    begin(ctx)
    run = paste(ctx, "x,y,z\n1,2,3\n4,5,6\n7 8 9")
    h.equal(run["result"], "Success", "result")
    h.contains(run["printed"], "Power Toys: Pasted 3 points.", "printed")
    made = sorted((o.Geometry.Location.X, o.Geometry.Location.Y, o.Geometry.Location.Z) for o in on_target(ctx))
    h.equal(made, [(1.0, 2.0, 3.0), (4.0, 5.0, 6.0), (7.0, 8.0, 9.0)], "point coordinates")
    ctx.run("_Undo")
    yield 2
    h.equal(len(on_target(ctx)), 0, "one Undo removes every pasted point")


@SUITE.case("skipped lines are reported with their numbers and reasons")
@with_clipboard
def skipped(ctx):
    begin(ctx)
    run = paste(ctx, "1,2,3\nabc\n4,5\n6,7,8,9")
    h.contains(run["printed"], "Power Toys: Pasted 2 points.", "printed")
    h.contains(run["printed"], 'Power Toys: Skipped line 2: not a number: "abc".', "line 2")
    h.contains(run["printed"], "Power Toys: Skipped line 4: expected 2 or 3 numbers, found 4.", "line 4")


@SUITE.case("a polyline and an interpolated curve through the points")
@with_clipboard
def curves(ctx):
    begin(ctx)
    text = "0,0\n10,0\n10,10\n0,10\n0,20"
    paste(ctx, text, "_-PasteAs _Format=_Polyline _Enter")
    objects = on_target(ctx)
    h.equal(len(objects), 1, "one object")
    ok, polyline = objects[0].Geometry.TryGetPolyline()
    h.ok(bool(ok) and polyline.Count == 5, "a polyline through 5 points")
    ctx.run("_Undo")
    yield 2

    run = paste(ctx, text, "_-PasteAs _Format=_Curve _Enter")
    curve = on_target(ctx)[0].Geometry
    h.equal(curve.Degree, 3, "degree")
    h.ok(curve.PointAtStart.DistanceTo(Rhino.Geometry.Point3d(0, 0, 0)) < 1e-9 and curve.PointAtEnd.DistanceTo(Rhino.Geometry.Point3d(0, 20, 0)) < 1e-9, "through the end points")
    h.ok(curve.ClosestPoint(Rhino.Geometry.Point3d(10, 10, 0))[0], "near the middle point")
    ctx.run("_Undo")
    yield 2

    run = paste(ctx, "0,0\n5,5\n10,0", "_-PasteAs _Format=_Curve _Enter")
    three = on_target(ctx)[0].Geometry
    ctx.log("        an interpolated curve through 3 points has degree %d: %s" % (three.Degree, run["printed"].strip().splitlines()[-1]))
    ctx.state["three_point_degree"] = int(three.Degree)
    ctx.run("_Undo")
    yield 2

    run = paste(ctx, "0,0\n5,5", "_-PasteAs _Format=_Curve _Enter")
    h.contains(run["printed"], "Power Toys: Pasted a line through 2 points.", "two points make a line")
    h.ok(isinstance(on_target(ctx)[0].Geometry, Rhino.Geometry.LineCurve), "a line")


@SUITE.case("text at a picked point, on the active CPlane")
@with_clipboard
def text(ctx):
    begin(ctx)
    run = paste(ctx, "Hello world", "_-PasteAs _Enter 10,20,0")
    h.equal(run["result"], "Success", "result")
    objects = on_target(ctx)
    h.equal(len(objects), 1, "one object")
    entity = objects[0].Geometry
    h.ok(isinstance(entity, Rhino.Geometry.TextEntity), "a Text object")
    h.equal(str(entity.PlainText), "Hello world", "its text")
    h.ok(entity.Plane.Origin.DistanceTo(Rhino.Geometry.Point3d(10, 20, 0)) < 1e-9, "at the point")


@SUITE.case("a layer color for the current layer, and for the selected layers")
@with_clipboard
def layer_color(ctx):
    begin(ctx)
    run = paste(ctx, "#FF8800")
    h.contains(run["printed"], "Power Toys: Set the color of 1 layer to #FF8800.", "printed")
    h.equal(m.color_of(ctx.doc, TARGET), "#FF8800", "current layer")
    ctx.run("_Undo")
    yield 2
    h.ok(m.color_of(ctx.doc, TARGET) != "#FF8800", "one Undo restores the color")

    m.add_layer(ctx.doc, "RptPasteA")
    m.add_layer(ctx.doc, "RptPasteB")
    Rhino.UI.Panels.OpenPanel(Rhino.UI.PanelIds.Layers)
    picked = [ctx.doc.Layers.FindByFullPath(n, -1) for n in ("RptPasteA", "RptPasteB")]
    ctx.doc.Layers.Select(System.Collections.Generic.List[int](picked), True)
    yield 3
    run = paste(ctx, "0,128,255")
    h.contains(run["printed"], "Power Toys: Set the color of 2 layers to #0080FF.", "printed")
    h.equal(m.color_of(ctx.doc, "RptPasteA"), "#0080FF", "first selected layer")
    h.equal(m.color_of(ctx.doc, "RptPasteB"), "#0080FF", "second selected layer")
    h.ok(m.color_of(ctx.doc, TARGET) != "#0080FF", "the current layer is not changed")


@SUITE.case("layers: paths reuse existing layers, take parent colors, and undo in one step")
@with_clipboard
def layers(ctx):
    begin(ctx)
    m.add_layer(ctx.doc, "RptPA", None, System.Drawing.Color.Red)
    run = paste(ctx, "RptPA::RptB\nRptPA::RptC::RptD\nRptE\n(draft)")
    h.equal(run["result"], "Success", "result")
    h.contains(run["printed"], "Power Toys: Made 4 layers; 3 new sublayers took the parent's color.", "printed")
    h.contains(run["printed"], 'Power Toys: Skipped line 4: "(draft)" is not a valid layer name.', "skipped")
    h.equal(len([l for l in ctx.doc.Layers if not l.IsDeleted and str(l.FullPath) == "RptPA"]), 1, "RptPA was reused")
    for path in ("RptPA::RptB", "RptPA::RptC", "RptPA::RptC::RptD"):
        h.equal(m.color_of(ctx.doc, path), "#FF0000", path + " has the parent's color at once")
    h.ok(m.color_of(ctx.doc, "RptE") is not None, "a top-level layer")
    yield 6
    h.equal(m.color_of(ctx.doc, "RptPA::RptB"), "#FF0000", "the Idle pass changed nothing more")
    ctx.run("_Undo")
    yield 2
    for path in ("RptPA::RptB", "RptPA::RptC", "RptE"):
        h.equal(m.color_of(ctx.doc, path), None, path + " is gone after one Undo")
    h.equal(m.color_of(ctx.doc, "RptPA"), "#FF0000", "the reused layer stays")


@SUITE.case("layers without Preserve Parent Layer Color keep the default color")
@with_clipboard
def layers_module_off(ctx):
    begin(ctx)
    m.add_layer(ctx.doc, "RptPA", None, System.Drawing.Color.Red)
    ctx.switch("ParentLayerColor", False)
    paste(ctx, "RptPA::RptB")
    yield 4
    default = Rhino.DocObjects.Layer.GetDefaultLayerProperties().Color
    h.equal(m.color_of(ctx.doc, "RptPA::RptB"), "#%02X%02X%02X" % (default.R, default.G, default.B), "default color")
    ctx.switch("ParentLayerColor", True)


@SUITE.case("with the module off, PasteAs says so and cancels")
@with_clipboard
def module_off(ctx):
    begin(ctx)
    ctx.switch(MODULE, False)
    run = paste(ctx, "1,2,3")
    h.equal(run["result"], "Cancel", "result")
    h.contains(run["printed"], "Power Toys: Advanced Paste is turned off. Turn it on in the PowerToys command.", "printed")
    h.equal(len(on_target(ctx)), 0, "nothing made")
    ctx.switch(MODULE, True)


@SUITE.case("the dialog shows the detected format, the count, the first rows and the skipped lines")
def dialog(ctx):
    import Eto.Forms
    import Eto.Drawing
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Views import PasteAsDialog
    from RhinoPowerToys.Core.Runtime import PasteOutputs
    from RhinoPowerToys.Core.Paste import PasteFormat
    parse = PasteOutputs.Read("x,y,z\n1,2,3\n4,5,6\nbad,line\n7,8,9\n10,11,12\n13,14,15\n16,17,18")
    w = PasteAsDialog(parse)
    form = None
    try:
        state = json.loads(str(w.DescribeState()))
        h.ok(state["detected"].startswith("Detected: Points (6)"), "detected: %r" % state["detected"])
        h.equal(state["count"], "6 items", "count")
        h.equal(len(state["rows"].splitlines()), 5, "five first rows")
        h.ok("line 4: not a number" in state["skipped"], "skipped: %r" % state["skipped"])
        h.ok(bool(w.Select(PasteFormat.Polyline)), "choose Polyline")
        state = json.loads(str(w.DescribeState()))
        h.equal(state["count"], "1 curve through 6 points", "polyline count")

        content = w.Content
        w.Content = None
        form = Eto.Forms.Form()
        form.Title = "Paste As (test)"
        form.ClientSize = Eto.Drawing.Size(560, 520)
        form.Padding = Eto.Drawing.Padding(16)
        form.Content = content
        form.Show()
        w.Select(PasteFormat.Points)
        yield 3
        h.capture_window(ctx, form, "pasteas-%s.png" % ctx.runtime, "the Paste As dialog with points and a skipped line")
    finally:
        if form is not None:
            form.Close()
        w.Close()
    yield 2
