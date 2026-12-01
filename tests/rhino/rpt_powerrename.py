# -*- coding: utf-8 -*-
"""
Regression cases for PowerRename for Layers: the scripted command, the
selection and include options, a swap of two sibling names, the flags that
keep Apply off, one undo step per Apply without closing, skipped rows in the
scripted form, the module switched off, and the window's layout.

The test tree, rebuilt for every case:

    RptRen
        RptWallA
        RptWallB
        RptGate
        RptPQ
        RptQP
        RptGroup
            RptInner
"""

import json

import clr
import System
import System.Drawing
import Rhino
import Rhino.UI

import rpt_harness as h
import rpt_model as m

SUITE = h.Suite("regression: powerrename", "renaming layers")

MODULE = "PowerRenameLayers"
TOP = "RptRen"


def build(ctx):
    m.remove_layers_starting(ctx.doc, "Rpt")
    m.add_layer(ctx.doc, TOP)
    for name in ("RptWallA", "RptWallB", "RptGate", "RptPQ", "RptQP", "RptGroup"):
        m.add_layer(ctx.doc, name, TOP)
    m.add_layer(ctx.doc, "RptInner", TOP + "::RptGroup")
    ctx.doc.Layers.Select(System.Collections.Generic.List[int](), True)


def path(name):
    if name == TOP:
        return TOP
    if name == "RptInner":
        return TOP + "::RptGroup::RptInner"
    return TOP + "::" + name


def exists(ctx, full_path):
    return ctx.doc.Layers.FindByFullPath(full_path, -1) >= 0


def children(ctx):
    index = ctx.doc.Layers.FindByFullPath(TOP, -1)
    parent = ctx.doc.Layers[index].Id
    return sorted(str(l.Name) for l in ctx.doc.Layers if not l.IsDeleted and l.ParentLayerId == parent)


def end(ctx):
    m.remove_layers_starting(ctx.doc, "Rpt")
    ctx.switch(MODULE, True)


def window(ctx):
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Views import PowerRenameWindow
    from RhinoPowerToys.Core.Runtime import LayerRename
    return PowerRenameWindow(ctx.doc, ctx.module(MODULE), LayerRename.NewEngine(), LayerRename.SelectedIds(ctx.doc), False)


def options(ctx, **values):
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Core.Rename import RenameOptions, RenameScope, TextFormat
    o = RenameOptions()
    o.Scope = RenameScope.All
    for key, value in values.items():
        if key == "Format":
            value = getattr(TextFormat, value)
        if key == "Scope":
            value = getattr(RenameScope, value)
        setattr(o, key, value)
    return o


@SUITE.case("the module and its command are registered")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "PowerRename for Layers", "name")
    h.ok(bool(Rhino.Commands.Command.IsCommand("PowerRenameLayers")), "the PowerRenameLayers command exists")


@SUITE.case("-PowerRenameLayers renames every match in one undo step; Undo and Redo")
def scripted_all(ctx):
    build(ctx)
    try:
        run = ctx.run('_-PowerRenameLayers _Search "RptWall" _Replace "RptFence" _Scope=_All _Enter')
        h.equal(run["result"], "Success", "result")
        h.contains(run["printed"], "Power Toys: Renamed 2 layers.", "printed")
        h.equal(children(ctx), sorted(["RptFenceA", "RptFenceB", "RptGate", "RptPQ", "RptQP", "RptGroup"]), "children after the rename")
        h.ok(exists(ctx, TOP + "::RptGroup::RptInner"), "other layers untouched")

        ctx.run("_Undo")
        yield 2
        h.equal(children(ctx), sorted(["RptWallA", "RptWallB", "RptGate", "RptPQ", "RptQP", "RptGroup"]), "one Undo restores every name")
        ctx.run("_Redo")
        yield 2
        h.ok(exists(ctx, path("RptFenceA")) and exists(ctx, path("RptFenceB")), "Redo renames again")
    finally:
        end(ctx)


@SUITE.case("Selected scope renames the selected layers and, with sublayers on, everything beneath them")
def scripted_selected(ctx):
    build(ctx)
    try:
        Rhino.UI.Panels.OpenPanel(Rhino.UI.PanelIds.Layers)
        group = ctx.doc.Layers.FindByFullPath(path("RptGroup"), -1)
        ctx.doc.Layers.Select(System.Collections.Generic.List[int]([group]), True)
        yield 3
        ok, picked = ctx.doc.Layers.GetSelected()
        h.ok(bool(ok) and group in list(picked), "the Layers panel reports the selection")

        ctx.run('_-PowerRenameLayers _Search "Rpt" _Replace "Sel" _Scope=_Selected _Enter')
        h.ok(exists(ctx, TOP + "::SelGroup"), "the selected layer is renamed")
        h.ok(exists(ctx, TOP + "::SelGroup::SelInner"), "its sublayer is renamed too")
        h.ok(exists(ctx, path("RptWallA")), "an unselected layer is not")
        ctx.run("_Undo")
        yield 2

        group = ctx.doc.Layers.FindByFullPath(path("RptGroup"), -1)
        ctx.doc.Layers.Select(System.Collections.Generic.List[int]([group]), True)
        yield 3
        ctx.run('_-PowerRenameLayers _Search "Rpt" _Replace "Sel" _IncludeSublayers=_No _Scope=_Selected _Enter')
        h.ok(exists(ctx, TOP + "::SelGroup"), "the selected layer is renamed")
        h.ok(exists(ctx, TOP + "::SelGroup::RptInner"), "its sublayer is not, with sublayers off")
    finally:
        end(ctx)


@SUITE.case("Include parent layers and Include child layers choose which layers are renamed")
def include_options(ctx):
    build(ctx)
    try:
        ctx.run('_-PowerRenameLayers _Search "^Rpt" _Replace "X" _Regex=_Yes _IncludeParents=_No _Scope=_All _Enter')
        h.ok(exists(ctx, TOP), "a layer with sublayers keeps its name")
        h.ok(exists(ctx, TOP + "::RptGroup"), "the inner parent keeps its name")
        h.ok(exists(ctx, TOP + "::XWallA"), "a layer without sublayers is renamed")
        h.ok(exists(ctx, TOP + "::RptGroup::XInner"), "the deepest layer is renamed")
        ctx.run("_Undo")
        yield 2

        ctx.run('_-PowerRenameLayers _Search "^Rpt" _Replace "X" _Regex=_Yes _IncludeChildren=_No _Scope=_All _Enter')
        h.ok(exists(ctx, "XRen"), "the top layer is renamed")
        h.ok(exists(ctx, "XRen::XGroup"), "the inner parent is renamed")
        h.ok(exists(ctx, "XRen::RptWallA"), "a layer without sublayers keeps its name")
    finally:
        m.remove_layers_starting(ctx.doc, "XRen")
        end(ctx)


@SUITE.case("a swap of two sibling names works and undoes in one step")
def swap(ctx):
    build(ctx)
    try:
        pq = ctx.doc.Layers.FindByFullPath(path("RptPQ"), -1)
        pq_id = ctx.doc.Layers[pq].Id
        run = ctx.run(r'_-PowerRenameLayers _Search "^Rpt(P|Q)(P|Q)$" _Replace "Rpt$2$1" _Regex=_Yes _Scope=_All _Enter')
        h.contains(run["printed"], "Power Toys: Renamed 2 layers.", "printed")
        h.equal(str(ctx.doc.Layers.FindId(pq_id).Name), "RptQP", "the first layer has the second's name")
        h.ok(exists(ctx, path("RptPQ")), "and the second has the first's")
        h.ok(not any(str(l.Name).startswith("PowerToysRename") for l in ctx.doc.Layers if not l.IsDeleted), "no temporary name is left")
        ctx.run("_Undo")
        yield 2
        h.equal(str(ctx.doc.Layers.FindId(pq_id).Name), "RptPQ", "one Undo swaps them back")
    finally:
        end(ctx)


@SUITE.case("an invalid, an empty and a duplicate name are flagged and keep Apply off")
def flags(ctx):
    build(ctx)
    w = window(ctx)
    try:
        cases = [
            ("Invalid", options(ctx, Search="RptGate", Replace="(Gate")),
            ("Empty", options(ctx, Search="^RptGate$", Replace="", UseRegex=True)),
            ("Duplicate", options(ctx, Search="RptWallA", Replace="RptWallB")),
        ]
        for flag, o in cases:
            w.SetOptions(o)
            state = json.loads(str(w.DescribeState()))
            h.equal([f["flag"] for f in state["flagged"]], [flag], flag + ": flags")
            h.ok(not state["applyEnabled"], flag + ": Apply is off")
            h.ok(len(state["flagged"][0]["reason"]) > 0, flag + ": a reason is shown")

        # One flagged row and one good row: clearing the flagged row's Include box turns Apply on.
        w.SetOptions(options(ctx, Search="^Rpt(Wall)A$|^Rpt(Gate)$", Replace="Rpt$1$2B", UseRegex=True))
        state = json.loads(str(w.DescribeState()))
        h.equal(len(state["flagged"]), 1, "one row flagged")
        h.ok(not state["applyEnabled"], "Apply is off while it is included")
        wall = ctx.doc.Layers[ctx.doc.Layers.FindByFullPath(path("RptWallA"), -1)].Id
        w.SetExcluded(wall, True)
        state = json.loads(str(w.DescribeState()))
        h.ok(state["applyEnabled"], "Apply is on once the flagged row is left out")
        h.equal(state["renames"], 1, "one layer will be renamed")
    finally:
        w.Close()
        end(ctx)


@SUITE.case("Apply without closing makes one undo step per click")
def apply_without_closing(ctx):
    build(ctx)
    w = window(ctx)
    try:
        w.SetOptions(options(ctx, Search="RptGate", Replace="RptDoor"))
        h.equal(w.ApplyNow(False), 1, "first click renames one layer")
        w.SetOptions(options(ctx, Search="RptDoor", Replace="RptPortal"))
        h.equal(w.ApplyNow(False), 1, "second click renames one layer")
        h.ok(exists(ctx, path("RptPortal")), "after two clicks")
        ctx.run("_Undo")
        yield 2
        h.ok(exists(ctx, path("RptDoor")), "one Undo takes back only the second click")
        ctx.run("_Undo")
        yield 2
        h.ok(exists(ctx, path("RptGate")), "a second Undo takes back the first")
        recent = list(ctx.module(MODULE).RecentSearches)
        h.ok(len(recent) >= 2 and recent[0] == "RptDoor", "the searches are remembered, newest first: %r" % recent)
    finally:
        w.Close()
        end(ctx)


@SUITE.case("the scripted form renames what passes and lists each row it skipped")
def scripted_skips(ctx):
    build(ctx)
    try:
        run = ctx.run(r'_-PowerRenameLayers _Search "^Rpt(Wall)A$|^Rpt(Gate)$" _Replace "Rpt$1$2B" _Regex=_Yes _Scope=_All _Enter')
        h.contains(run["printed"], "Power Toys: Renamed 1 layer.", "printed count")
        h.contains(run["printed"], 'Power Toys: Skipped "RptWallA" -> "RptWallB"', "printed skip")
        h.ok(exists(ctx, path("RptGateB")), "the good row is renamed")
        h.ok(exists(ctx, path("RptWallA")), "the flagged row keeps its name")
    finally:
        end(ctx)


@SUITE.case("with the module off, both commands say so and cancel")
def module_off(ctx):
    build(ctx)
    try:
        run = ctx.switch(MODULE, False)
        h.equal(str(ctx.entry(MODULE).State), "Off", "-PowerToys turns it off (its option is also a command name)")
        run = ctx.run('_-PowerRenameLayers _Search "RptGate" _Replace "RptDoor" _Enter')
        h.equal(run["result"], "Cancel", "result")
        h.contains(run["printed"], "Power Toys: PowerRename for Layers is turned off. Turn it on in the PowerToys command.", "printed")
        h.ok(exists(ctx, path("RptGate")), "nothing renamed")
    finally:
        end(ctx)


@SUITE.case("the window is laid out like PowerRename")
def layout(ctx):
    import Eto.Forms
    import Eto.Drawing
    build(ctx)
    w = window(ctx)
    form = None
    try:
        w.SetOptions(options(ctx, Search="^Rpt", Replace="Site ${start=1;padding=2} ", UseRegex=True, Enumerate=True, Format="Title"))
        # The window is modal; its content is shown in a plain form so the run can go on.
        content = w.Content
        w.Content = None
        form = Eto.Forms.Form()
        form.Title = "PowerRename for Layers (test)"
        form.ClientSize = Eto.Drawing.Size(1180, 660)
        form.Padding = Eto.Drawing.Padding(16)
        form.Content = content
        form.Show()
        yield 4
        h.capture_window(ctx, form, "powerrename-%s.png" % ctx.runtime, "the PowerRename window with a numbered, title-cased rename")
        state = json.loads(str(w.DescribeState()))
        h.ok(state["applyEnabled"], "Apply is on for a clean rename")
        shown = state["rowsShown"]
        w.ToggleOnlyChanges()
        yield 2
        state = json.loads(str(w.DescribeState()))
        h.ok(state["onlyChanges"], "the Renamed header shows only the changes")
        h.ok(state["rowsShown"] <= shown, "fewer or the same rows are shown")
        h.capture_window(ctx, form, "powerrename-changes-%s.png" % ctx.runtime, "the PowerRename window showing only changes")
        w.SetOptions(options(ctx, Search="^Rpt(Wall)A$|^Rpt(Gate)$", Replace="Rpt$1$2B", UseRegex=True))
        yield 2
        state = json.loads(str(w.DescribeState()))
        h.ok(not state["applyEnabled"], "Apply is off with a flagged row")
        h.capture_window(ctx, form, "powerrename-flagged-%s.png" % ctx.runtime, "the PowerRename window with a flagged row")
    finally:
        if form is not None:
            form.Close()
        w.Close()
        end(ctx)
    yield 2
