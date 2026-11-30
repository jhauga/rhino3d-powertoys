# -*- coding: utf-8 -*-
"""
Regression cases for Preserve Parent Layer Color: each way a sublayer is made,
each skip rule, the two settings, the module switched off, and undo and redo.

Every case works on layers whose names start with "Rpt" and removes them at
the end. The parent RptPC is red with a green print color; Rhino's default
new-layer color and print color are black.
"""

import os
import time

import System
import System.Drawing
import Rhino

import rpt_harness as h
import rpt_model as m

SUITE = h.Suite("regression: parent layer color", "new sublayers and their parents' colors")

MODULE = "ParentLayerColor"
PARENT = "RptPC"
RED = "#FF0000"
GREEN = "#008000"
ORANGE = "#FFA500"
SECTION = "Module." + MODULE


def module(ctx):
    return ctx.module(MODULE)


def set_option(ctx, key, value):
    ctx.plugin.Settings.AddChild(SECTION).SetBool(key, value)


def default_hex():
    c = Rhino.DocObjects.Layer.GetDefaultLayerProperties().Color
    return "#%02X%02X%02X" % (c.R, c.G, c.B)


def begin(ctx):
    """Module on, both options off, no test layers, and the red parent."""
    m.remove_layers_starting(ctx.doc, "Rpt")
    ctx.switch(MODULE, True)
    set_option(ctx, "CopyPrintColor", False)
    set_option(ctx, "OverrideRandomColors", False)
    layer = Rhino.DocObjects.Layer()
    layer.Name = PARENT
    layer.Color = System.Drawing.Color.Red
    layer.PlotColor = System.Drawing.Color.Green
    h.ok(ctx.doc.Layers.Add(layer) >= 0, "the parent layer was added")


def end(ctx):
    m.remove_layers_starting(ctx.doc, "Rpt")
    set_option(ctx, "CopyPrintColor", False)
    set_option(ctx, "OverrideRandomColors", False)
    ctx.switch(MODULE, True)


def settled(ctx):
    """Waits until the module has applied what it queued, plus a couple of idle ticks."""
    return h.until(lambda: module(ctx).Pending == 0, 10, "the queue to drain")


def add_child(ctx, name, color=None):
    layer = Rhino.DocObjects.Layer()
    layer.Name = name
    if color is not None:
        layer.Color = color
    layer.ParentLayerId = ctx.doc.Layers[ctx.doc.Layers.FindByFullPath(PARENT, -1)].Id
    return ctx.doc.Layers.Add(layer)


def fixture_path(ctx, name):
    return ctx.artifact_path(name)


@SUITE.case("the module is registered, Supported, and on by default")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "Preserve Parent Layer Color", "name")
    h.ok(not item["hidden"], "shown on the dashboard")
    h.ok(bool(module(ctx).DefaultEnabled), "on by default")


@SUITE.case("-Layer _New makes a sublayer that takes its parent's color, in an undo step of its own")
def via_dash_layer(ctx):
    begin(ctx)
    try:
        path = PARENT + "::RptA"
        run = ctx.run('_-Layer _New "%s" _Enter' % path)
        h.equal(run["result"], "Success", "-Layer result")
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, path), RED, "color after the Idle pass")
        # Rhino 8 keeps a layer's print color with its display color until the print
        # color is set on its own, so only the parent's own print color must not arrive.
        h.ok(m.print_color_of(ctx.doc, path) != GREEN, "the parent's print color is not copied with the option off")

        ctx.run("_Undo")
        yield 2
        h.equal(m.color_of(ctx.doc, path), default_hex(), "one Undo restores the default color")
        ctx.run("_Undo")
        yield 2
        h.equal(m.color_of(ctx.doc, path), None, "a second Undo removes the layer")
        ctx.run("_Redo")
        yield 2
        h.equal(m.color_of(ctx.doc, path), default_hex(), "one Redo brings the layer back")
        ctx.run("_Redo")
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, path), RED, "a second Redo brings the parent color back")
    finally:
        end(ctx)


@SUITE.case("a sublayer a script adds takes its parent's color")
def via_layers_add(ctx):
    begin(ctx)
    try:
        add_child(ctx, "RptB")
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, PARENT + "::RptB"), RED, "color")
    finally:
        end(ctx)


@SUITE.case("AddPath: a new middle layer and its child both follow the parent")
def via_add_path(ctx):
    begin(ctx)
    try:
        ctx.doc.Layers.AddPath(PARENT + "::RptMid::RptLeaf")
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, PARENT + "::RptMid"), RED, "middle layer")
        h.equal(m.color_of(ctx.doc, PARENT + "::RptMid::RptLeaf"), RED, "leaf layer")
    finally:
        end(ctx)


@SUITE.case("a sublayer with a color of its own keeps it; Override random colors changes it")
def own_colors(ctx):
    begin(ctx)
    try:
        add_child(ctx, "RptOwn", System.Drawing.Color.Orange)
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, PARENT + "::RptOwn"), ORANGE, "kept without override")

        set_option(ctx, "OverrideRandomColors", True)
        add_child(ctx, "RptOwn2", System.Drawing.Color.Orange)
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, PARENT + "::RptOwn2"), RED, "replaced with override")
        h.equal(m.color_of(ctx.doc, PARENT + "::RptOwn"), ORANGE, "the earlier layer is not touched again")
    finally:
        end(ctx)


@SUITE.case("Also copy the print color gives the sublayer the parent's print color")
def print_color(ctx):
    begin(ctx)
    try:
        set_option(ctx, "CopyPrintColor", True)
        add_child(ctx, "RptPrint")
        yield settled(ctx)
        yield 2
        h.equal(m.color_of(ctx.doc, PARENT + "::RptPrint"), RED, "color")
        h.equal(m.print_color_of(ctx.doc, PARENT + "::RptPrint"), GREEN, "print color")
    finally:
        end(ctx)


@SUITE.case("with the module off, a new sublayer keeps the default color")
def module_off(ctx):
    begin(ctx)
    try:
        ctx.switch(MODULE, False)
        h.equal(str(ctx.entry(MODULE).State), "Off", "state")
        ctx.run('_-Layer _New "%s::RptOff" _Enter' % PARENT)
        add_child(ctx, "RptOff2")
        yield 10
        h.equal(m.color_of(ctx.doc, PARENT + "::RptOff"), default_hex(), "-Layer sublayer")
        h.equal(m.color_of(ctx.doc, PARENT + "::RptOff2"), default_hex(), "script sublayer")
    finally:
        end(ctx)


@SUITE.case("Import of a file with sublayers keeps their colors")
def skip_import(ctx):
    begin(ctx)
    path = fixture_path(ctx, "fixture-import.3dm")
    try:
        children = m.write_fixture(path, 1, 1)
        run = ctx.run('_-Import "%s" _Enter' % path)
        h.equal(run["result"], "Success", "-Import result")
        yield 10
        h.equal(m.color_of(ctx.doc, "RptSrc"), RED, "imported parent")
        h.equal(m.color_of(ctx.doc, children[0]), default_hex(), "imported child keeps the default color")
    finally:
        end(ctx)


@SUITE.case("Insert of a file as objects keeps the colors of its sublayers")
def skip_insert(ctx):
    begin(ctx)
    path = fixture_path(ctx, "fixture-insert.3dm")
    try:
        children = m.write_fixture(path, 1, 1)
        # -Insert asks for the insertion point, the scale factor and the rotation angle.
        run = ctx.run('_-Insert _File=_Yes "%s" _Objects 0,0,0 1 0' % path)
        yield 10
        h.ok(m.color_of(ctx.doc, children[0]) is not None,
             "Insert made the sublayer (%s): %s" % (run["result"], run["printed"]))
        h.equal(m.color_of(ctx.doc, children[0]), default_hex(), "inserted child keeps the default color")
    finally:
        end(ctx)


@SUITE.case("Paste keeps the colors of the layers it brings in")
def skip_paste(ctx):
    begin(ctx)
    saved = h.save_clipboard()
    try:
        parent = ctx.doc.Layers.Add("RptCopy", System.Drawing.Color.Purple)
        layer = Rhino.DocObjects.Layer()
        layer.Name = "RptCopyChild"
        layer.ParentLayerId = ctx.doc.Layers[parent].Id
        layer.Color = Rhino.DocObjects.Layer.GetDefaultLayerProperties().Color
        # Made while the module is off, so it keeps the default color to start with.
        ctx.switch(MODULE, False)
        child = ctx.doc.Layers.Add(layer)
        attributes = Rhino.DocObjects.ObjectAttributes()
        attributes.LayerIndex = child
        point = ctx.doc.Objects.AddPoint(Rhino.Geometry.Point3d(5, 5, 0), attributes)
        ctx.switch(MODULE, True)
        yield 3
        h.equal(m.color_of(ctx.doc, "RptCopy::RptCopyChild"), default_hex(), "the child starts with the default color")

        ctx.doc.Objects.UnselectAll()
        ctx.doc.Objects.Select(point)
        h.equal(ctx.run("_CopyToClipboard")["result"], "Success", "copy")
        copied = h.clipboard_formats()
        m.remove_layers_starting(ctx.doc, "RptCopy")
        yield 2
        h.equal(m.color_of(ctx.doc, "RptCopy::RptCopyChild"), None, "the layers are gone before the paste")
        # Someone working on this machine may copy something in between; then the paste
        # would bring in their content, so the case stops instead.
        h.equal(h.clipboard_formats(), copied, "the clipboard still holds what the case copied")
        h.equal(ctx.run("_Paste")["result"], "Success", "paste")
        yield 10
        h.equal(m.color_of(ctx.doc, "RptCopy::RptCopyChild"), default_hex(), "the pasted child keeps the default color")
    finally:
        h.restore_clipboard(saved)
        end(ctx)


@SUITE.case("a worksession's reference layers keep their colors")
def skip_worksession(ctx):
    begin(ctx)
    path = fixture_path(ctx, "fixture-worksession.3dm")
    attached = False
    try:
        m.write_fixture(path, 1, 1)
        run = ctx.run('_-Worksession _Attach "%s" _Enter' % path)
        attached = run["result"] == "Success"
        yield 10
        found = []
        for layer in ctx.doc.Layers:
            if not layer.IsDeleted and str(layer.FullPath).endswith("RptSrc::RptSrcChild"):
                found.append(layer)
        h.ok(len(found) == 1, "the reference child is in the document")
        h.ok(bool(found[0].IsReference), "it is a reference layer")
        c = found[0].Color
        h.equal("#%02X%02X%02X" % (c.R, c.G, c.B), default_hex(), "reference child keeps the default color")
    finally:
        if attached:
            ctx.run('_-Worksession _Detach "%s" _Enter' % path)
        end(ctx)


@SUITE.case("Undo of a layer delete brings the layer back as it was")
def skip_undo_of_delete(ctx):
    begin(ctx)
    try:
        path = PARENT + "::RptUndone"
        ctx.switch(MODULE, False)
        ctx.run('_-Layer _New "%s" _Enter' % path)
        ctx.switch(MODULE, True)
        h.equal(m.color_of(ctx.doc, path), default_hex(), "made with the default color while off")
        ctx.run('_-Layer _Delete "%s" _Enter' % path)
        h.equal(m.color_of(ctx.doc, path), None, "deleted")
        applied = module(ctx).AppliedCount
        ctx.run("_Undo")
        yield 10
        h.equal(m.color_of(ctx.doc, path), default_hex(), "back with its own color")
        h.equal(module(ctx).AppliedCount, applied, "the module changed nothing")
    finally:
        end(ctx)


@SUITE.case("a large import adds little time and changes no color")
def large_import(ctx):
    begin(ctx)
    path = fixture_path(ctx, "fixture-large.3dm")
    try:
        children = m.write_fixture(path, 20, 20, prefix="RptBig")
        timings = {}
        for state in (True, False):
            ctx.switch(MODULE, state)
            m.remove_layers_starting(ctx.doc, "RptBig")
            yield 2
            started = time.time()
            ctx.run('_-Import "%s" _Enter' % path)
            yield settled(ctx)
            timings[state] = time.time() - started
            h.equal(m.color_of(ctx.doc, children[-1]), default_hex(), "a child keeps its color (module %s)" % state)
        ctx.log("        import of %d sublayers: %.2f s with the module on, %.2f s off" % (len(children), timings[True], timings[False]))
        h.ok(timings[True] <= timings[False] * 1.5 + 1.0,
             "the module adds little time: %.2f s on, %.2f s off" % (timings[True], timings[False]))
    finally:
        end(ctx)
