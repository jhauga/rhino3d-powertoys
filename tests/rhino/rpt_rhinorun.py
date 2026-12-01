# -*- coding: utf-8 -*-
"""
Regression cases for Rhino Run: each source returns its items, each action
does its thing through -RhinoRun (the same path Enter takes in the window),
Shift+Enter and Ctrl+Enter on a layer, usage counts, the alias offer that
never overwrites, the module switched off, and the window's layout.
"""

import json
import time

import clr
clr.AddReference("System.Windows.Forms")
import System
import System.Drawing
import System.Windows.Forms as WF
import Rhino

import rpt_harness as h
import rpt_model as m

SUITE = h.Suite("regression: rhino run", "the search box and its actions")

MODULE = "RhinoRun"
LAYER = "RptRunLayer"
VIEW = "RptRunView"
PLANE = "RptRunPlane"
BLOCK = "RptRunBlock"
ALIAS = "rptrunalias"


def module(ctx):
    return ctx.module(MODULE)


def actions(ctx):
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Core.Runtime import RhinoRunActions
    return RhinoRunActions


def build(ctx):
    """A layer with two points, a named view, a named CPlane, a block, and an alias."""
    doc = ctx.doc
    m.remove_layers_starting(doc, "Rpt")
    m.add_layer(doc, LAYER)
    m.add_points(doc, LAYER, 2)
    viewport = doc.Views.ActiveView.ActiveViewport
    if doc.NamedViews.FindByName(VIEW) < 0:
        doc.NamedViews.Add(VIEW, viewport.Id)
    if doc.NamedConstructionPlanes.Find(PLANE) < 0:
        doc.NamedConstructionPlanes.Add(PLANE, Rhino.Geometry.Plane(Rhino.Geometry.Point3d(7, 8, 9), Rhino.Geometry.Vector3d.ZAxis))
    block = doc.InstanceDefinitions.Find(BLOCK)
    if block is None or block.IsDeleted:
        geometry = [Rhino.Geometry.Point(Rhino.Geometry.Point3d(0, 0, 0))]
        doc.InstanceDefinitions.Add(BLOCK, "", Rhino.Geometry.Point3d.Origin, geometry)
    if not Rhino.ApplicationSettings.CommandAliasList.IsAlias(ALIAS):
        Rhino.ApplicationSettings.CommandAliasList.Add(ALIAS, "_SelNone")


def end(ctx):
    doc = ctx.doc
    doc.Objects.UnselectAll()
    m.remove_layers_starting(doc, "Rpt")
    index = doc.NamedViews.FindByName(VIEW)
    if index >= 0:
        doc.NamedViews.Delete(index)
    index = doc.NamedConstructionPlanes.Find(PLANE)
    if index >= 0:
        doc.NamedConstructionPlanes.Delete(index)
    # The block stays for the whole run: a deleted block definition stays in the table
    # under its name, and a new one by that name is not found by -Insert.
    if Rhino.ApplicationSettings.CommandAliasList.IsAlias(ALIAS):
        Rhino.ApplicationSettings.CommandAliasList.Delete(ALIAS)
    ctx.switch(MODULE, True)


def run(ctx, query, action=None):
    option = (" _Action=_" + action) if action else ""
    return ctx.run('_-RhinoRun%s "%s"' % (option, query))


@SUITE.case("the module and its command are registered")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "Rhino Run", "name")
    h.ok(bool(Rhino.Commands.Command.IsCommand("RhinoRun")), "the RhinoRun command exists")


@SUITE.case("each source returns its items, and prefixes narrow the search")
def sources(ctx):
    build(ctx)
    try:
        a = actions(ctx)
        items = a.Collect(ctx.doc, ctx.host)
        kinds = set(str(i.Kind) for i in items)
        for kind in ("Command", "Alias", "Layer", "NamedView", "NamedCPlane", "Block", "DisplayMode", "Module"):
            h.contains(kinds, kind, "a source")

        def top(query):
            found = list(a.Search(query, items, None, 5))
            return (str(found[0].Kind), str(found[0].Title)) if found else None

        h.equal(top("l " + LAYER), ("Layer", LAYER), "layer")
        h.equal(top("v " + VIEW), ("NamedView", VIEW), "named view")
        h.equal(top(PLANE), ("NamedCPlane", PLANE), "named CPlane")
        h.equal(top("b " + BLOCK), ("Block", BLOCK), "block")
        h.equal(top("d wireframe"), ("DisplayMode", "Wireframe"), "display mode")
        h.equal(top(">" + ALIAS), ("Alias", ALIAS), "alias")
        h.equal(top(">line"), ("Command", "Line"), "command")
        h.equal(top("preserve parent"), ("Module", "Preserve Parent Layer Color"), "module")
        found = list(a.Search("=2*(3+4)", items, None, 5))
        h.equal(str(found[0].Title), "= 14", "math")
        found = list(a.Search("l line", items, None, 5))
        h.ok(all(str(i.Kind) == "Layer" for i in found), "the l prefix finds layers only")
    finally:
        end(ctx)


@SUITE.case("Enter on a layer makes it current; Shift+Enter selects its objects")
def layer_actions(ctx):
    build(ctx)
    try:
        run(ctx, "l " + LAYER)
        h.equal(ctx.doc.Layers.CurrentLayer.FullPath, LAYER, "current layer")
        ctx.doc.Layers.SetCurrentLayerIndex(0, True)

        ctx.doc.Objects.UnselectAll()
        run(ctx, "l " + LAYER, "Shift")
        selected = list(ctx.doc.Objects.GetSelectedObjects(False, False))
        h.equal(len(selected), 2, "the layer's objects are selected")
    finally:
        end(ctx)


@SUITE.case("Ctrl+Enter on a layer shows or hides it, and undoes in one step")
def layer_visibility(ctx):
    build(ctx)
    try:
        ctx.doc.Layers.SetCurrentLayerIndex(0, True)
        index = ctx.doc.Layers.FindByFullPath(LAYER, -1)
        h.ok(bool(ctx.doc.Layers[index].IsVisible), "visible to start with")
        run(ctx, "l " + LAYER, "Ctrl")
        h.ok(not bool(ctx.doc.Layers[index].IsVisible), "hidden by Ctrl+Enter")
        ctx.run("_Undo")
        yield 2
        h.ok(bool(ctx.doc.Layers[index].IsVisible), "one Undo shows it again")
    finally:
        end(ctx)


@SUITE.case("a named view is restored and a named CPlane is set in the active viewport")
def view_and_cplane(ctx):
    build(ctx)
    try:
        viewport = ctx.doc.Views.ActiveView.ActiveViewport
        saved = ctx.doc.NamedViews[ctx.doc.NamedViews.FindByName(VIEW)].Viewport.CameraLocation
        viewport.SetCameraLocation(Rhino.Geometry.Point3d(saved.X + 500, saved.Y - 300, saved.Z + 200), True)
        run(ctx, "v " + VIEW)
        now = ctx.doc.Views.ActiveView.ActiveViewport.CameraLocation
        h.ok(now.DistanceTo(saved) < 1e-6, "camera back at the named view: %s vs %s" % (now, saved))

        run(ctx, PLANE)
        origin = ctx.doc.Views.ActiveView.ActiveViewport.ConstructionPlane().Origin
        h.ok(origin.DistanceTo(Rhino.Geometry.Point3d(7, 8, 9)) < 1e-9, "CPlane origin: %s" % origin)
        ctx.doc.Views.ActiveView.ActiveViewport.SetConstructionPlane(Rhino.Geometry.Plane.WorldXY)
    finally:
        end(ctx)


@SUITE.case("a display mode is set in the active viewport")
def display_mode(ctx):
    build(ctx)
    viewport = ctx.doc.Views.ActiveView.ActiveViewport
    before = viewport.DisplayMode
    try:
        target = "Ghosted" if str(before.EnglishName) != "Ghosted" else "Wireframe"
        run(ctx, "d " + target)
        h.equal(str(ctx.doc.Views.ActiveView.ActiveViewport.DisplayMode.EnglishName), target, "display mode")
    finally:
        ctx.doc.Views.ActiveView.ActiveViewport.DisplayMode = before
        end(ctx)


@SUITE.case("a module result turns the module off, and on again")
def module_toggle(ctx):
    build(ctx)
    try:
        run(ctx, "Preserve Parent Layer Color")
        h.equal(str(ctx.entry("ParentLayerColor").State), "Off", "turned off")
        run(ctx, "Preserve Parent Layer Color")
        h.equal(str(ctx.entry("ParentLayerColor").State), "On", "turned on again")
    finally:
        ctx.switch("ParentLayerColor", True)
        end(ctx)


@SUITE.case("a command runs after Rhino Run has finished, so it is the one Enter repeats")
def command_hand_off(ctx):
    build(ctx)
    ran = []

    events = []

    def on_begin(sender, e):
        ran.append(str(e.CommandEnglishName))
        events.append("begin " + str(e.CommandEnglishName))

    def on_end(sender, e):
        events.append("end " + str(e.CommandEnglishName))

    Rhino.Commands.Command.BeginCommand += on_begin
    Rhino.Commands.Command.EndCommand += on_end
    try:
        ctx.doc.Objects.UnselectAll()
        run(ctx, ">SelAll")
        h.equal(ran, ["RhinoRun"], "only Rhino Run has run when it returns")
        yield h.until(lambda: "SelAll" in ran, 10, "SelAll to run on the next Idle")
        h.ok(events.index("end RhinoRun") < events.index("begin SelAll"),
             "Rhino Run had finished before SelAll began: %r" % events)
        recent = [str(c.DisplayString) for c in Rhino.Commands.Command.GetMostRecentCommands()]
        ctx.log("        most recent commands: %r" % recent[:6])
        h.contains(recent, "SelAll", "the most recent commands")
        h.ok(len(list(ctx.doc.Objects.GetSelectedObjects(False, False))) >= 2, "SelAll selected the objects")

        del ran[:]
        run(ctx, ">" + ALIAS)
        yield h.until(lambda: "SelNone" in ran, 10, "the alias's macro to run")
    finally:
        Rhino.Commands.Command.BeginCommand -= on_begin
        Rhino.Commands.Command.EndCommand -= on_end
        end(ctx)


@SUITE.case("a block result starts Insert and waits at the insertion point")
def block_insert(ctx):
    build(ctx)
    seen = {}
    watcher = WF.Timer()
    watcher.Interval = 500

    def watch(sender, args):
        # Rhino writes the waiting prompt to the history once it is answered or cancelled.
        if Rhino.Commands.Command.InCommand() and "cancelled" not in seen:
            seen["cancelled"] = True
            Rhino.RhinoApp.PostCancelEvent(ctx.doc.RuntimeSerialNumber)

    watcher.Tick += watch
    try:
        Rhino.RhinoApp.ClearCommandHistoryWindow()
        run(ctx, "b " + BLOCK)
        watcher.Start()
        yield h.until(lambda: "cancelled" in seen and not Rhino.Commands.Command.InCommand(), 15, "Insert to wait for a point")
        history = h.history()
        h.ok("Insertion point" in history, "Insert asked for the insertion point: %r" % history[-300:])
    finally:
        watcher.Stop()
        end(ctx)


@SUITE.case("= copies the result to the clipboard")
def math_copy(ctx):
    saved = h.save_clipboard()
    try:
        result = run(ctx, "=2*(3+4)")
        h.contains(result["printed"], "Power Toys: = 14 (copied)", "printed")
        h.equal(str(WF.Clipboard.GetText()), "14", "clipboard")
    finally:
        h.restore_clipboard(saved)


@SUITE.case("results used more often rank higher")
def usage(ctx):
    build(ctx)
    try:
        m.add_layer(ctx.doc, "RptRunLayerB")
        usage_counts = module(ctx).Usage
        for _ in range(3):
            run(ctx, "l RptRunLayerB")
        a = actions(ctx)
        items = a.Collect(ctx.doc, ctx.host)
        found = list(a.Search("l RptRunLay", items, usage_counts, 5))
        h.equal(str(found[0].Title), "RptRunLayerB", "the used layer comes first")
        h.ok(usage_counts.Get(found[0].Key) >= 3, "its count went up")
    finally:
        end(ctx)


@SUITE.case("the alias offer never overwrites an alias or a command")
def alias_offer(ctx):
    mod = module(ctx)
    aliases = Rhino.ApplicationSettings.CommandAliasList
    made = []
    found, child = ctx.plugin.Settings.TryGetChild("Module." + MODULE)
    try:
        for name in ("rr", "rrun"):
            if not aliases.IsAlias(name) and not Rhino.Commands.Command.IsCommand(name):
                aliases.Add(name, "_SelNone")
                made.append(name)
        taken = [n for n in ("rr", "rrun") if aliases.IsAlias(n) or Rhino.Commands.Command.IsCommand(n)]
        h.equal(taken, ["rr", "rrun"], "rr and rrun are taken for the case")
        macros = dict((n, str(aliases.GetMacro(n))) for n in taken)
        ctx.plugin.Settings.AddChild("Module." + MODULE).DeleteItem("AliasOffered")
        expected = None if (aliases.IsAlias("rru") or Rhino.Commands.Command.IsCommand("rru")) else "rru"
        asked = []
        added = mod.OfferAlias(System.Func[str, bool](lambda name: asked.append(name) or True))
        if added is not None:
            made.append(str(added))
        h.equal(added, expected, "the alias added")
        for name in taken:
            h.equal(str(aliases.GetMacro(name)), macros[name], name + " is unchanged")
        if added is not None:
            h.equal(str(aliases.GetMacro(added)).strip(), "_RhinoRun", "the new alias opens Rhino Run")
        again = mod.OfferAlias(System.Func[str, bool](lambda name: True))
        h.equal(again, None, "the offer is made once")
        h.ok(not mod.AddAlias("rr"), "AddAlias refuses a name in use")
    finally:
        for name in made:
            if aliases.IsAlias(name):
                aliases.Delete(name)


@SUITE.case("with the module off, RhinoRun says so and cancels")
def module_off(ctx):
    try:
        ctx.switch(MODULE, False)
        h.equal(str(ctx.entry(MODULE).State), "Off", "-PowerToys turns it off (its option is also a command name)")
        result = run(ctx, ">Line")
        h.equal(result["result"], "Cancel", "result")
        h.contains(result["printed"], "Power Toys: Rhino Run is turned off. Turn it on in the PowerToys command.", "printed")
    finally:
        ctx.switch(MODULE, True)


@SUITE.case("the search box shows ranked results under the query")
def layout(ctx):
    import Eto.Forms
    import Eto.Drawing
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Views import RhinoRunWindow
    build(ctx)
    w = RhinoRunWindow(ctx.doc, ctx.host, module(ctx))
    form = None
    try:
        content = w.Content
        w.Content = None
        form = Eto.Forms.Form()
        form.Title = "Rhino Run (test)"
        form.ClientSize = w.ClientSize
        form.Content = content
        form.Show()
        w.SetQuery("lin")
        yield 3
        state = json.loads(str(w.DescribeState()))
        h.ok(len(state["results"]) > 3, "several results for lin")
        h.equal(state["selected"], 0, "the top result is chosen")
        h.capture_window(ctx, form, "rhinorun-%s.png" % ctx.runtime, "Rhino Run with the query lin")
        w.MoveSelection(2)
        h.equal(w.SelectedIndex, 2, "Down moves the choice")
        w.SetQuery("=sqrt(2)*10")
        yield 2
        state = json.loads(str(w.DescribeState()))
        h.equal(state["results"][0]["title"], "= 14.142135623731", "math result")
        h.capture_window(ctx, form, "rhinorun-math-%s.png" % ctx.runtime, "Rhino Run with a math query")
    finally:
        if form is not None:
            form.Close()
        w.Close()
        end(ctx)
    yield 2
