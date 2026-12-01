# -*- coding: utf-8 -*-
"""
Regression cases for Custom Toolbar: the toolbar file is open after startup,
the Custom tab is shown when the setting is on and not when it is off,
PowerToysCustomToolbar shows it, the tip shows once, and the module off.

Whether the tab shows is read from Rhino's own -Containers List, which names
every toolbar in every container. Whether a button added by hand survives a
restart needs a person's drag and is a manual check in TODO.md.
"""

import clr
import System
import Rhino

import rpt_harness as h

SUITE = h.Suite("regression: custom toolbar", "the Custom tab")

MODULE = "CustomToolbar"
SECTION = "Module." + MODULE


def store(ctx):
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Core.Runtime import ToolbarStore
    return ToolbarStore


def custom_listed(ctx):
    # -Containers does not end on Enter after List; it waits until cancelled. The list is
    # printed by then, so a one-second timer cancels it.
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF
    timer = WF.Timer()
    timer.Interval = 1000

    def cancel(sender, args):
        timer.Stop()
        if Rhino.Commands.Command.InCommand():
            Rhino.RhinoApp.PostCancelEvent(ctx.doc.RuntimeSerialNumber)

    timer.Tick += cancel
    timer.Start()
    run = ctx.run("_-Containers _List _Enter")
    timer.Stop()
    return any(line.strip() == "Toolbar:\tCustom" or line.strip().replace("\t", " ") == "Toolbar: Custom"
               for line in run["printed"].splitlines())


@SUITE.case("the module and its command are registered")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "Custom Toolbar", "name")
    h.ok(bool(Rhino.Commands.Command.IsCommand("PowerToysCustomToolbar")), "the command exists")


@SUITE.case("RhinoPowerToys.rui beside the plugin is open after startup, with the toolbar Custom")
def file_open(ctx):
    s = store(ctx)
    f = h.not_none(s.File, "the toolbar file")
    h.equal(str(f.Name), "RhinoPowerToys", "file name")
    h.equal(str(f.Id), "591c13db-8dc4-4dc3-8277-4e981d0a95fa", "file id")
    h.equal(str(f.Path).lower(), str(s.ExpectedPath).lower(), "opened from beside the plugin")
    h.equal(f.ToolbarCount, 1, "toolbars in the file")
    bar = f.GetToolbar(0)
    h.equal(str(bar.Name), "Custom", "toolbar name")
    h.equal(str(bar.Id), "8be30991-c56c-45ef-81ee-d603f0988b76", "toolbar id")
    h.equal(f.GroupCount, 0, "Rhino 8 turns toolbar groups into containers")


@SUITE.case("with the setting on, the Custom tab was shown at startup")
def shown_at_startup(ctx):
    module = ctx.module(MODULE)
    h.ok(module.StartupRuns >= 1, "the startup routine ran")
    h.ok(bool(module.ShowAtStartup), "the setting is on by default")
    h.ok(store(ctx).ShowCount >= 1, "the tab was shown")
    h.ok(custom_listed(ctx), "-Containers List names the Custom toolbar")


@SUITE.case("with the setting off, the startup routine does not show the tab")
def not_shown_when_off(ctx):
    module = ctx.module(MODULE)
    settings = ctx.plugin.Settings.AddChild(SECTION)
    try:
        settings.SetBool("ShowAtStartup", False)
        before = store(ctx).ShowCount
        module.Startup()
        h.equal(store(ctx).ShowCount, before, "times shown")
    finally:
        settings.SetBool("ShowAtStartup", True)


@SUITE.case("PowerToysCustomToolbar shows the tab")
def command_shows(ctx):
    before = store(ctx).ShowCount
    run = ctx.run("_PowerToysCustomToolbar")
    h.equal(run["result"], "Success", "result")
    h.contains(run["printed"], "Power Toys: The Custom tab is shown.", "printed")
    h.equal(store(ctx).ShowCount, before + 1, "times shown")
    h.ok(custom_listed(ctx), "-Containers List names the Custom toolbar")


@SUITE.case("the tip is printed once")
def tip_once(ctx):
    found, value = ctx.plugin.Settings.TryGetBool("TipShown.CustomToolbar")
    h.ok(bool(found) and bool(value), "the tip was marked as shown")
    mark = h.printed_mark()
    ctx.module(MODULE).Startup()
    printed = h.printed_since(mark)
    h.ok("Ctrl+drag tools onto the Custom tab" not in printed, "not printed a second time: %r" % printed)


@SUITE.case("with the module off, PowerToysCustomToolbar says so and cancels")
def module_off(ctx):
    try:
        ctx.switch(MODULE, False)
        run = ctx.run("_PowerToysCustomToolbar")
        h.equal(run["result"], "Cancel", "result")
        h.contains(run["printed"], "Power Toys: Custom Toolbar is turned off. Turn it on in the PowerToys command.", "printed")
    finally:
        ctx.switch(MODULE, True)
