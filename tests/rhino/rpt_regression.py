# -*- coding: utf-8 -*-
"""
Regression suite for the framework: modules switched by macro, live toggling,
failure isolation, the two dashboard views agreeing, and undo records made
outside a command.

The modules under test are FaultInjection and FaultInjectionPeer, which exist
only when Rhino starts with _RHINO_POWERTOYS_TEST_MODULES=1. They count Idle
ticks while on and throw on request.
"""

import json

import System
import Rhino

import rpt_harness as h

SUITE = h.Suite("regression", "the framework under real Rhino events")

FAULT = "FaultInjection"
PEER = "FaultInjectionPeer"


def reset(ctx):
    for module_id in (FAULT, PEER):
        ctx.module(module_id).Reset()
        ctx.host.SetEnabled(module_id, False)


def saved_switch(ctx, module_id):
    found, child = ctx.plugin.Settings.TryGetChild("Module." + module_id)
    if not found:
        return None
    present, value = child.TryGetBool("Enabled")
    return value if present else None


@SUITE.case("the test modules are registered and off")
def test_modules_registered(ctx):
    h.ok(bool(ctx.plugin.TestModulesEnabled), "the test switch was read")
    reset(ctx)
    modules = ctx.modules()
    for module_id in (FAULT, PEER):
        h.contains(modules.keys(), module_id, "ListModules")
        h.equal(modules[module_id]["state"], "Off", module_id + " state")
        h.ok(modules[module_id]["hidden"], module_id + " is hidden")


@SUITE.case("-PowerToys turns a module on and off from a macro")
def toggle_by_macro(ctx):
    reset(ctx)
    run = ctx.switch(FAULT, True)
    h.equal(run["result"], "Success", "macro result")
    h.equal(str(ctx.entry(FAULT).State), "On", "state after On")
    h.equal(saved_switch(ctx, FAULT), True, "saved switch after On")
    h.contains(run["printed"], "Power Toys: Fault Injection: On", "printed change")
    h.equal(ctx.modules()[FAULT]["state"], "On", "ListModules after On")
    h.ok(not bool(ctx.api.IsModuleEnabled(PEER)), "IsModuleEnabled is false for a module that is off")
    h.ok(bool(ctx.api.IsModuleEnabled(FAULT)), "IsModuleEnabled is true for a module that is on")

    run = ctx.switch(FAULT, False)
    h.equal(str(ctx.entry(FAULT).State), "Off", "state after Off")
    h.equal(saved_switch(ctx, FAULT), False, "saved switch after Off")
    h.contains(run["printed"], "Power Toys: Fault Injection: Off", "printed change")


@SUITE.case("-PowerToys with no change says so, and List names every module")
def no_change_and_list(ctx):
    reset(ctx)
    run = ctx.run("_-PowerToys _Enter")
    h.contains(run["printed"], "Power Toys: No changes.", "no change line")
    run = ctx.run("_-PowerToys _List _Enter")
    h.contains(run["printed"], "Power Toys: Fault Injection (Supported): Off", "List line")
    h.contains(run["printed"], "Power Toys: Fault Injection Peer (Supported): Off", "List line")


@SUITE.case("a module's handlers run while it is on and are gone when it is off")
def live_toggle(ctx):
    reset(ctx)
    module = ctx.module(FAULT)
    ctx.switch(FAULT, True)
    h.ok(bool(module.Attached), "the Idle handler is attached")
    yield h.until(lambda: module.IdleTicks >= 3, 10, "Idle ticks while on")

    ctx.switch(FAULT, False)
    h.ok(not bool(module.Attached), "the Idle handler is detached")
    ticks = module.IdleTicks
    yield 10
    h.equal(module.IdleTicks, ticks, "Idle ticks after turning off")


@SUITE.case("a module that throws in Enable is stopped; Rhino and the other module carry on")
def failure_in_enable(ctx):
    reset(ctx)
    peer = ctx.module(PEER)
    ctx.switch(PEER, True)
    module = ctx.module(FAULT)
    module.ThrowInEnable = True
    run = ctx.switch(FAULT, True)

    entry = ctx.entry(FAULT)
    h.equal(str(entry.State), "Failed", "state")
    h.equal(str(entry.Reason), "InvalidOperationException: fault injected in Enable", "reason")
    h.contains(run["printed"], "Power Toys: Fault Injection stopped: InvalidOperationException: fault injected in Enable", "printed")
    h.ok(not bool(module.Attached), "Disable detached the handler Enable attached")
    h.equal(saved_switch(ctx, FAULT), True, "the saved switch is kept")
    item = ctx.modules()[FAULT]
    h.equal(item["state"], "Failed", "ListModules state")
    h.equal(item["reason"], "InvalidOperationException: fault injected in Enable", "ListModules reason")
    h.ok(not item["switchedOn"], "ListModules switchedOn")

    ticks = peer.IdleTicks
    yield h.until(lambda: peer.IdleTicks > ticks + 2, 10, "the peer keeps running")
    h.equal(str(ctx.entry(PEER).State), "On", "peer state")

    module.ThrowInEnable = False
    ctx.switch(FAULT, True)
    h.equal(str(ctx.entry(FAULT).State), "On", "state after turning it on again")
    h.equal(str(ctx.entry(FAULT).Reason), "", "reason after turning it on again")
    reset(ctx)


@SUITE.case("a module that throws in an Idle handler is stopped; the peer carries on")
def failure_in_idle(ctx):
    reset(ctx)
    peer = ctx.module(PEER)
    module = ctx.module(FAULT)
    ctx.switch(PEER, True)
    ctx.switch(FAULT, True)
    module.ThrowInIdle = True
    yield h.until(lambda: str(ctx.entry(FAULT).State) == "Failed", 10, "the module to stop")

    h.equal(str(ctx.entry(FAULT).Reason), "InvalidOperationException: fault injected in an Idle handler", "reason")
    h.ok(not bool(module.Attached), "the handler is detached")
    ticks = module.IdleTicks
    peer_ticks = peer.IdleTicks
    yield 10
    h.equal(module.IdleTicks, ticks, "no more ticks after the failure")
    h.ok(peer.IdleTicks > peer_ticks, "the peer keeps counting")
    reset(ctx)


@SUITE.case("a command body that throws fails cleanly and stops its module")
def failure_in_command(ctx):
    reset(ctx)
    module = ctx.module(FAULT)
    ctx.switch(FAULT, True)
    ctx.switch(PEER, True)
    module.ThrowInCommand = True
    mark = h.printed_mark()
    result = module.RunCommand(ctx.host)
    Rhino.RhinoApp.Wait()
    printed = h.printed_since(mark)

    h.ok(not bool(result), "the guarded body reports failure")
    h.equal(str(ctx.entry(FAULT).State), "Failed", "state")
    h.equal(str(ctx.entry(FAULT).Reason), "InvalidOperationException: fault injected in a command", "reason")
    h.contains(printed, "Power Toys: Fault Injection stopped: InvalidOperationException: fault injected in a command", "printed")
    h.equal(str(ctx.entry(PEER).State), "On", "peer state")
    reset(ctx)


@SUITE.case("a module that also throws in Disable is still stopped, and the second error is printed")
def failure_in_disable(ctx):
    reset(ctx)
    module = ctx.module(FAULT)
    ctx.switch(FAULT, True)
    module.ThrowInDisable = True
    mark = h.printed_mark()
    module.ThrowInIdle = True
    yield h.until(lambda: str(ctx.entry(FAULT).State) == "Failed", 10, "the module to stop")
    printed = h.printed_since(mark)
    h.contains(printed, "Power Toys: Fault Injection could not turn off cleanly: InvalidOperationException: fault injected in Disable", "printed")
    h.equal(str(ctx.entry(FAULT).Reason), "InvalidOperationException: fault injected in an Idle handler", "the first error is the reason")
    module.ThrowInDisable = False
    reset(ctx)


@SUITE.case("the Options page and the window show the same state")
def views_agree(ctx):
    reset(ctx)
    window_type = "RhinoPowerToys.Views.DashboardWindow"
    ctx.run("_PowerToys")
    yield 2
    window = h.not_none(h.static_property(ctx, window_type, "Current"), "the window")
    window_view = window.View

    import rpt_smoke
    page = [p for p in rpt_smoke.options_pages(ctx) if str(p.EnglishPageTitle) == "Power Toys"][0]
    page_view = page.PageControl

    def states():
        return json.loads(str(window_view.DescribeState())), json.loads(str(page_view.DescribeState()))

    try:
        ctx.switch(FAULT, True)
        yield 3
        a, b = states()
        h.equal(a["switches"], b["switches"], "switches after a macro")
        h.equal(a["switches"].get(FAULT), True, "window switch after a macro")

        # A click on the window's switch shows up on the Options page.
        h.ok(bool(window_view.SetSwitch(FAULT, False)), "the window has the switch")
        yield 3
        h.equal(str(ctx.entry(FAULT).State), "Off", "state after the window's switch")
        a, b = states()
        h.equal(b["switches"].get(FAULT), False, "Options page switch after the window's switch")

        window_view.Select(FAULT)
        page_view.Select(FAULT)
        ctx.module(FAULT).ThrowInEnable = True
        ctx.switch(FAULT, True)
        yield 3
        a, b = states()
        h.equal(a["status"], b["status"], "status line in both views")
        h.equal(a["status"], "Status: Stopped after an error: InvalidOperationException: fault injected in Enable", "status line")
        h.capture_window(ctx, window, "dashboard-failed-%s.png" % ctx.runtime, "the dashboard with a stopped module")
    finally:
        ctx.module(FAULT).ThrowInEnable = False
        page_view.StopListening()
        window_view.Select("General")
        window.Close()
        reset(ctx)
    yield 2


@SUITE.case("the dashboard fits a host as narrow as the Options page")
def narrow_host(ctx):
    import clr
    import Eto.Forms
    import Eto.Drawing
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Views import DashboardView
    reset(ctx)
    view = DashboardView(ctx.host)
    form = Eto.Forms.Form()
    form.Title = "Power Toys narrow test"
    form.ClientSize = Eto.Drawing.Size(540, 620)
    form.Content = view
    form.Show()
    try:
        yield 3
        view.Select("General")
        yield 3
        h.capture_window(ctx, form, "dashboard-narrow-general-%s.png" % ctx.runtime, "the dashboard at the Options page width, General")
        view.Select(FAULT)
        ctx.module(FAULT).ThrowInEnable = True
        ctx.switch(FAULT, True)
        yield 3
        h.capture_window(ctx, form, "dashboard-narrow-failed-%s.png" % ctx.runtime, "the dashboard at the Options page width, a stopped module")
        state = json.loads(str(view.DescribeState()))
        h.ok(state["status"].startswith("Status: Stopped after an error"), "status line: %r" % state["status"])
    finally:
        ctx.module(FAULT).ThrowInEnable = False
        view.StopListening()
        form.Close()
        reset(ctx)
    yield 2


@SUITE.case("an UndoScope outside a command is one undo step, and redoes")
def undo_scope_outside_command(ctx):
    import clr
    clr.AddReference(ctx.plugin.GetType().Assembly)
    from RhinoPowerToys.Core.Runtime import UndoScope
    doc = ctx.doc
    names = ["RptUndoA", "RptUndoB"]
    h.ok(not bool(doc.UndoRecordingIsActive), "no record is open between ticks")

    scope = UndoScope.Begin(doc, "Power Toys: test")
    try:
        h.ok(not bool(scope.Nested), "the scope opened its own record")
        inner = UndoScope.Begin(doc, "Power Toys: inner")
        h.ok(bool(inner.Nested), "a scope inside a scope joins it")
        inner.Dispose()
        for name in names:
            doc.Layers.Add(name, System.Drawing.Color.Black)
    finally:
        scope.Dispose()
    h.ok(not bool(doc.UndoRecordingIsActive), "the record is closed")
    yield

    ctx.run("_Undo")
    yield
    for name in names:
        h.equal(doc.Layers.FindName(name), None, name + " after one Undo")
    ctx.run("_Redo")
    yield
    for name in names:
        h.ok(doc.Layers.FindName(name) is not None, name + " after Redo")
