# -*- coding: utf-8 -*-
"""
Regression cases for Plugin Modules, with 44 View and the contract 2 fixture
plugin loaded from the folders run-tests.ps1 adds to RHINO_PACKAGE_DIRS.

44 View's load protection is the person's setting in Rhino; the first case
remembers it and a teardown puts it back when the run ends.
"""

import json

import System
import Rhino

import rpt_harness as h

SUITE = h.Suite("regression: plugin modules", "other plug-ins hosted as modules")

FFV = "6a5e29e1-b3a2-4b20-8f9a-d2489db3ed76"
FIXTURE = "9f39b06c-166e-4c0b-9af1-30a8e64e78a5"
FFV_OPTION = "FourFourView"
FIXTURE_OPTION = "PowerToysContractTwoFixture"


def protection(guid):
    """What the three APIs Options > Plug-ins reads say: (loaded, protected) and whether they agree."""
    exists, loaded, protected = Rhino.PlugIns.PlugIn.PlugInExists(System.Guid(guid))
    rc, silently = Rhino.PlugIns.PlugIn.GetLoadProtection(System.Guid(guid))
    info = Rhino.PlugIns.PlugIn.GetPlugInInfo(System.Guid(guid))
    rc2, silently2 = info.IsLoadProtected()
    agree = bool(protected) == (not bool(silently)) == (not bool(silently2))
    return bool(loaded), bool(protected), agree


def need(ctx, guid, what):
    exists, loaded, protected = Rhino.PlugIns.PlugIn.PlugInExists(System.Guid(guid))
    h.ok(bool(exists), what + " is installed in this Rhino (run-tests.ps1 adds its folder)")


@SUITE.case("44 View's load protection is remembered for the end of the run")
def remember(ctx):
    need(ctx, FFV, "44 View")
    loaded, protected, agree = protection(FFV)
    ask = bool(Rhino.PlugIns.PlugIn.AskOnLoadProtection)

    def restore():
        Rhino.PlugIns.PlugIn.SetLoadProtection(System.Guid(FFV), not protected)
        Rhino.PlugIns.PlugIn.AskOnLoadProtection = ask

    ctx.state["teardown"].append(restore)
    ctx.log("        44 View at the start: loaded %s, protected %s" % (loaded, protected))


@SUITE.case("the catalog finds 44 View as a module and the contract 2 fixture as incompatible")
def discovered(ctx):
    need(ctx, FIXTURE, "the contract 2 fixture")
    ctx.plugin.Catalog.Scan()
    modules = ctx.modules()
    h.contains(modules.keys(), FFV, "ListModules")
    h.equal(modules[FFV]["tier"], "External", "44 View tier")
    h.equal(modules[FFV]["name"], "FourFourView", "44 View name")
    h.ok(modules[FFV]["state"] in ("On", "Off"), "44 View state: %r" % modules[FFV]["state"])
    h.contains(modules.keys(), FIXTURE, "ListModules")
    h.equal(modules[FIXTURE]["state"], "Incompatible", "fixture state")
    h.equal(modules[FIXTURE]["reason"], "Incompatible: module contract 2; this version reads 1", "fixture reason")
    visible = [str(e.Id) for e in ctx.host.Visible]
    h.ok(visible.index(FFV) > visible.index("AdvancedPaste"), "external modules come after the built-in ones")


@SUITE.case("a rescan adds nothing twice and reads no file again")
def rescan(ctx):
    before = ctx.plugin.Catalog.FilesRead
    added = ctx.plugin.Catalog.Scan()
    h.equal(added, 0, "modules added by a second scan")
    h.equal(ctx.plugin.Catalog.FilesRead, before, "plugin files read again")
    run = ctx.run("_-PowerToys _List _Enter")
    h.ok(any(line.startswith("Power Toys: FourFourView (External): ") for line in run["printed"].splitlines()), "List names 44 View")


@SUITE.case("On allows and loads 44 View at once, and 44View runs")
def turn_on(ctx):
    # Off first while it is not loaded yet (it loads on demand), then On.
    ctx.run("_-PowerToys _%s=_Off _Enter" % FFV_OPTION)
    loaded, protected, agree = protection(FFV)
    h.ok(protected and not loaded, "off and not loaded before turning it on")
    h.equal(str(ctx.entry(FFV).State), "Off", "a plugin not loaded yet turns off at once")
    run = ctx.run("_-PowerToys _%s=_On _Enter" % FFV_OPTION)
    loaded, protected, agree = protection(FFV)
    h.ok(not protected, "not load protected")
    h.ok(agree, "the three load protection readings agree")
    h.ok(loaded and Rhino.PlugIns.PlugIn.Find(System.Guid(FFV)) is not None, "44 View is loaded")
    h.equal(str(ctx.entry(FFV).State), "On", "state")
    h.ok(bool(ctx.api.IsModuleEnabled(FFV)), "IsModuleEnabled")
    run = ctx.run("_44View")
    h.ok("turned off in Power Toys" not in run["printed"], "44View runs: %r" % run["printed"])


@SUITE.case("Off protects 44 View, waits for a restart, and 44View stops at once")
def turn_off(ctx):
    ctx.run("_-PowerToys _%s=_On _Enter" % FFV_OPTION)
    run = ctx.run("_-PowerToys _%s=_Off _Enter" % FFV_OPTION)
    loaded, protected, agree = protection(FFV)
    h.ok(protected, "load protected, as the Plug-ins page shows it")
    h.ok(agree, "the three load protection readings agree")
    entry = ctx.entry(FFV)
    h.equal(str(entry.State), "RestartRequired", "state while still loaded")
    h.contains(run["printed"], "Power Toys: FourFourView: Turns off after Rhino restarts", "printed")
    h.ok(not bool(ctx.api.IsModuleEnabled(FFV)), "IsModuleEnabled is false")
    run = ctx.run("_44View")
    h.equal(run["result"], "Cancel", "44View result")
    h.contains(run["printed"], "44View: turned off in Power Toys. Turn it on in the PowerToys command.", "44View says so")

    # The dashboard shows the same.
    item = ctx.modules()[FFV]
    h.equal(item["state"], "RestartRequired", "ListModules state")
    h.ok(not item["enabled"], "ListModules switch")


@SUITE.case("On again clears the protection, and 44View runs again")
def turn_on_again(ctx):
    ctx.run("_-PowerToys _%s=_On _Enter" % FFV_OPTION)
    loaded, protected, agree = protection(FFV)
    h.ok(not protected and agree, "load protection cleared")
    h.equal(str(ctx.entry(FFV).State), "On", "state")
    run = ctx.run("_44View")
    h.ok("turned off in Power Toys" not in run["printed"], "44View runs again")


@SUITE.case("a change made outside Power Toys shows up on the dashboard")
def outside_change(ctx):
    Rhino.PlugIns.PlugIn.SetLoadProtection(System.Guid(FFV), False)
    ctx.host.RefreshOwned()
    h.equal(str(ctx.entry(FFV).State), "RestartRequired", "state after protection set elsewhere")
    Rhino.PlugIns.PlugIn.SetLoadProtection(System.Guid(FFV), True)
    ctx.host.RefreshOwned()
    h.equal(str(ctx.entry(FFV).State), "On", "state after it was cleared elsewhere")


@SUITE.case("the incompatible fixture cannot be switched, and its load protection is left alone")
def incompatible(ctx):
    loaded, protected, agree = protection(FIXTURE)
    ctx.run("_-PowerToys _%s=_On _Enter" % FIXTURE_OPTION)
    h.equal(str(ctx.entry(FIXTURE).State), "Incompatible", "state")
    after = protection(FIXTURE)
    h.equal(after[1], protected, "load protection unchanged")


@SUITE.case("the dashboard shows an external module with its tier, state and Rescan button")
def dashboard_page(ctx):
    ctx.run("_PowerToys")
    yield 2
    window = h.not_none(h.static_property(ctx, "RhinoPowerToys.Views.DashboardWindow", "Current"), "the window")
    try:
        view = window.View
        view.Select(FFV)
        yield 2
        state = json.loads(str(view.DescribeState()))
        h.equal(state["selected"], FFV, "selected entry")
        h.equal(state["title"], "FourFourView", "title")
        h.equal(state["status"], "Status: On", "status line")
        h.capture_window(ctx, window, "dashboard-external-%s.png" % ctx.runtime, "the dashboard showing 44 View as an External module")
    finally:
        window.View.Select("General")
        window.Close()
    yield 2
