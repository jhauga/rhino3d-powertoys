# -*- coding: utf-8 -*-
"""
Smoke suite: the plugin loads at startup, its commands exist, the scripting
object answers, the dashboard opens and closes, and the Options page is
registered.
"""

import json
import os
import re

import clr
import System
import Rhino

import rpt_harness as h

SUITE = h.Suite("smoke", "the plugin loads and registers")

COMMANDS = ["PowerToys", "PowerToysCustomToolbar", "PowerRenameLayers", "RhinoRun", "PasteAs"]
VERSION_RE = re.compile(r'AssemblyInformationalVersion\("([^"]+)"\)')


@SUITE.case("the plugin loaded at startup")
def loaded_at_startup(ctx):
    info = h.not_none(Rhino.PlugIns.PlugIn.GetPlugInInfo(System.Guid(h.PLUGIN_ID)), "plugin info")
    h.ok(bool(info.IsLoaded), "the plugin is loaded")
    h.equal(str(info.PlugInLoadTime), "AtStartup", "load time")
    h.equal(str(info.Name), "RhinoPowerToys", "plugin name")
    h.ok(ctx.host is not None, "the module host started")


@SUITE.case("Rhino runs on the requested .NET runtime")
def runtime_matches(ctx):
    framework = str(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription)
    expected = {"net8": ".NET 8.", "net10": ".NET 10."}.get(ctx.runtime)
    if expected is not None:
        h.ok(framework.startswith(expected), "runtime %s is %s" % (framework, ctx.runtime))


@SUITE.case("every command exists")
def commands_exist(ctx):
    for name in COMMANDS:
        h.ok(bool(Rhino.Commands.Command.IsCommand(name)), "command " + name)


BUILT_IN = [("ParentLayerColor", "Supported", True), ("CustomToolbar", "Supported", True), ("PowerRenameLayers", "Supported", True), ("RhinoRun", "Supported", True), ("AdvancedPaste", "Supported", True)]


@SUITE.case("the built-in modules are registered with their tiers")
def built_in_modules(ctx):
    modules = json.loads(str(ctx.api.ListModules()))
    by_id = dict((item["id"], item) for item in modules)
    for module_id, tier, default_on in BUILT_IN:
        h.contains(by_id.keys(), module_id, "ListModules ids")
        h.equal(by_id[module_id]["tier"], tier, module_id + " tier")
        h.equal(bool(ctx.module(module_id).DefaultEnabled), default_on, module_id + " default")


@SUITE.case("the scripting object answers")
def script_object(ctx):
    h.equal(str(ctx.api.Version), assembly_version(ctx), "Version")
    modules = json.loads(str(ctx.api.ListModules()))
    h.ok(isinstance(modules, list), "ListModules is a JSON array")
    ids = [item["id"] for item in modules]
    h.contains(ids, "FaultInjection", "ListModules ids")
    for item in modules:
        for field in ("id", "name", "tier", "state", "enabled", "reason"):
            h.contains(item.keys(), field, "ListModules field")
    h.ok(bool(ctx.api.IsModuleEnabled("NoSuchModule")), "IsModuleEnabled is true for an unknown id")
    h.ok(bool(ctx.api.IsModuleEnabled("00000000-0000-0000-0000-000000000001")), "IsModuleEnabled is true for an unknown GUID")


@SUITE.case("the version is the same in every place it is written")
def version_everywhere(ctx):
    expected = assembly_version(ctx)
    found = {}
    readme = h.read_text(os.path.join(ctx.root, "README.md"))
    found["README.md"] = first(r"Current version: `([^`]+)`", readme)
    changelog = h.read_text(os.path.join(ctx.root, "CHANGELOG.md"))
    found["CHANGELOG.md"] = first(r"^## \[([^\]]+)\]", changelog)
    index = h.read_text(os.path.join(ctx.root, "docs", "index.md"))
    found["docs/index.md"] = first(r"Current version: `([^`]+)`", index)
    manifest = os.path.join(ctx.root, "manifest.yml")
    if os.path.exists(manifest):
        found["manifest.yml"] = first(r"^version:\s*['\"]?([^'\"\s]+)", h.read_text(manifest))
    for place, value in sorted(found.items()):
        h.equal(value, expected, "version in " + place)


@SUITE.case("PowerToys opens one dashboard window and prints the version")
def dashboard_window(ctx):
    window_type = "RhinoPowerToys.Views.DashboardWindow"
    h.equal(h.static_property(ctx, window_type, "Current"), None, "no window before the command")
    run = ctx.run("_PowerToys")
    h.equal(run["result"], "Success", "PowerToys result")
    h.contains(run["printed"], "PowerToys: Rhino PowerToys %s" % assembly_version(ctx), "printed line")
    yield 2
    window = h.not_none(h.static_property(ctx, window_type, "Current"), "the window")
    h.ok(bool(window.Visible), "the window is visible")
    h.equal(str(window.Title), "PowerToys", "window title")
    window.View.Select("General")
    yield 2
    h.equal(str(window.View.SelectedId), "General", "selected entry")
    h.capture_window(ctx, window, "dashboard-%s.png" % ctx.runtime, "the dashboard window, General selected")
    for module_id, tier, default_on in BUILT_IN:
        window.View.Select(module_id)
        yield 2
        h.equal(str(window.View.SelectedId), module_id, "selected entry")
        h.capture_window(ctx, window, "dashboard-%s-%s.png" % (module_id, ctx.runtime), "the dashboard window, %s selected" % module_id)
    window.View.Select("General")
    yield 1

    ctx.run("_PowerToys")
    yield 2
    h.ok(h.static_property(ctx, window_type, "Current") is window, "running PowerToys again keeps one window")
    titles = [str(w.Title) for w in list(Eto_windows()) if str(w.Title) == "PowerToys"]
    h.equal(len(titles), 1, "PowerToys windows open")

    window.Close()
    yield 2
    h.equal(h.static_property(ctx, window_type, "Current"), None, "no window after closing it")


@SUITE.case("the Options page is registered")
def options_page(ctx):
    pages = options_pages(ctx)
    titles = [str(page.EnglishPageTitle) for page in pages]
    h.contains(titles, "PowerToys", "Options page titles")
    page = [p for p in pages if str(p.EnglishPageTitle) == "PowerToys"][0]
    control = h.not_none(page.PageControl, "the page control")
    h.equal(control.GetType().FullName, "RhinoPowerToys.Views.DashboardView", "page control type")
    control.StopListening()


@SUITE.case("every line -PowerToys prints starts with the prefix")
def printed_prefix(ctx):
    run = ctx.run("_-PowerToys _List _Enter")
    lines = [line for line in run["printed"].splitlines() if line.strip()]
    # Rhino's own echo of the prompt ("Command", the option prompt) is not ours.
    ours = [line for line in lines
            if not line.startswith("Module to turn on or off") and not line.startswith("Command")]
    h.ok(len(ours) > 0, "something was printed")
    for line in ours:
        h.ok(line.startswith("PowerToys: "), "line starts with the prefix: %r" % line)


# ---- helpers ----------------------------------------------------------------


def assembly_version(ctx):
    path = os.path.join(ctx.root, "src", "RhinoPowerToys", "Properties", "AssemblyInfo.cs")
    match = VERSION_RE.search(h.read_text(path))
    return h.not_none(match, "AssemblyInformationalVersion").group(1)


def first(pattern, text):
    match = re.search(pattern, text, re.MULTILINE)
    return match.group(1) if match else None


def Eto_windows():
    import Eto.Forms
    return Eto.Forms.Application.Instance.Windows


def options_pages(ctx):
    """Calls the plugin's protected OptionsDialogPages, as Rhino does when Options opens."""
    import System.Reflection
    import Rhino.UI
    flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    method = ctx.plugin.GetType().GetMethod("OptionsDialogPages", flags)
    pages = System.Collections.Generic.List[Rhino.UI.OptionsDialogPage]()
    method.Invoke(ctx.plugin, System.Array[System.Object]([pages]))
    return list(pages)
