# -*- coding: utf-8 -*-
"""
Regression cases for Drag and Drop Panel Icons: the module is registered, the
card lists Rhino's toolbar gestures, the tip is printed once, the dashboard
button prints every gesture, and with the module off nothing is printed at
startup.

The gestures themselves are Rhino's: Shift+drag, Ctrl+drag and Shift+drag off
a toolbar need a person's mouse, so whether they work on the sidebar on the
left is a manual check in TODO.md.
"""

import Rhino

import rpt_harness as h

SUITE = h.Suite("regression: drag and drop panel icons", "Rhino's toolbar gestures, explained")

MODULE = "DragDropIcons"
TIP_KEY = "TipShown.DragDropIcons"
TIP_START = "Shift+drag a toolbar button to move it"


def module(ctx):
    return ctx.module(MODULE)


@SUITE.case("the module is registered as Supported and on by default")
def registered(ctx):
    item = ctx.modules()[MODULE]
    h.equal(item["tier"], "Supported", "tier")
    h.equal(item["name"], "Drag and Drop Panel Icons", "name")
    h.ok(bool(module(ctx).DefaultEnabled), "on by default")


@SUITE.case("the card lists the move, copy, remove and edit gestures")
def card(ctx):
    names = [str(n) for n in module(ctx).GestureNames]
    h.equal(names, ["Shift+drag", "Ctrl+drag", "Shift+drag off the toolbar", "Shift+right-click"], "gestures")
    h.equal(str(module(ctx).SettingsHeading), "Gestures", "the card's heading on the dashboard")
    control = h.not_none(module(ctx).CreateSettingsControl(), "the card's control")
    h.ok(control is not module(ctx).CreateSettingsControl(), "every call builds a new control")
    actions = [str(a.Text) for a in module(ctx).GetActions()]
    h.equal(actions, ["Print the gestures"], "dashboard buttons")


@SUITE.case("the tip is printed once")
def tip_once(ctx):
    found, value = ctx.plugin.Settings.TryGetBool(TIP_KEY)
    h.ok(bool(found) and bool(value), "the tip was marked as shown at startup")
    h.ok(module(ctx).StartupRuns >= 1, "the startup routine ran")
    mark = h.printed_mark()
    module(ctx).Startup()
    printed = h.printed_since(mark)
    h.ok(TIP_START not in printed, "not printed a second time: %r" % printed)


@SUITE.case("Print the gestures prints one line per gesture")
def print_gestures(ctx):
    mark = h.printed_mark()
    action = [a for a in module(ctx).GetActions() if str(a.Text) == "Print the gestures"][0]
    action.Run()
    printed = h.printed_since(mark)
    h.contains(printed, "Power Toys: Shift+drag: moves a button", "move")
    h.contains(printed, "Power Toys: Ctrl+drag: copies a button", "copy")
    h.contains(printed, "Power Toys: Shift+drag off the toolbar: removes the button", "remove")
    h.contains(printed, "Power Toys: Shift+right-click: opens the Button Editor", "edit")


@SUITE.case("switched on with the tip not yet shown, the tip prints on the next Idle; off, nothing prints")
def tip_after_switch(ctx):
    settings = ctx.plugin.Settings
    try:
        ctx.switch(MODULE, False)
        settings.SetBool(TIP_KEY, False)
        runs = module(ctx).StartupRuns
        yield 3
        h.equal(module(ctx).StartupRuns, runs, "nothing ran while off")
        mark = h.printed_mark()
        ctx.switch(MODULE, True)
        yield h.until(lambda: module(ctx).StartupRuns > runs, 10, "the startup routine")
        h.contains(h.printed_since(mark), "Power Toys: " + TIP_START, "the tip")
        found, value = settings.TryGetBool(TIP_KEY)
        h.ok(bool(found) and bool(value), "the tip is marked as shown")
    finally:
        settings.SetBool(TIP_KEY, True)
        ctx.switch(MODULE, True)
