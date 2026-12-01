# -*- coding: utf-8 -*-
"""
Entry point Rhino runs for the in-Rhino test suites.

Launched by tests/run-tests.ps1 as:

    Rhino.exe "<copy of a template>.3dm" /nosplash /netcore-8 /runscript="-_RunPythonScript <this file>"

It finds the plugin (it loads at startup), sets the plugin's saved settings
aside, maximizes Rhino's window and hands the suites to a timer-driven runner,
then returns so the cases run outside any command. When the last case is done
the runner writes tests/artifacts/rhino-report-<runtime>.json and a readable
log beside it, puts the window and the saved settings back, and closes Rhino.
Rhino's exit code says nothing about the results, so the launcher reads the
report.

Environment variables (set by the launcher for its own Rhino only):
    _RPT_TESTS_DIR   the tests folder (falls back to this file's location)
    _RPT_RHP         the .rhp to load when the plugin is not registered yet
    _RPT_SUITES      comma separated: smoke, regression (default both)
    _RPT_RUNTIME     net8, net10 or default; names the report and is checked
    _RHINO_POWERTOYS_TEST_MODULES=1  registers the hidden test modules
"""

import json
import os
import sys
import traceback

import Rhino
import System
import scriptcontext


def tests_dir():
    from_env = os.environ.get("_RPT_TESTS_DIR")
    if from_env and os.path.isdir(from_env):
        return from_env
    return os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


TESTS = tests_dir()
RUNTIME = os.environ.get("_RPT_RUNTIME", "default")
ARTIFACTS = os.path.join(TESTS, "artifacts")
REPORT_PATH = os.path.join(ARTIFACTS, "rhino-report-%s.json" % RUNTIME)
LOG_PATH = os.path.join(ARTIFACTS, "rhino-tests-%s.log" % RUNTIME)

sys.path.insert(0, os.path.join(TESTS, "rhino"))


def write_report(report):
    handle = open(REPORT_PATH, "w")
    try:
        handle.write(json.dumps(report, indent=1, sort_keys=True))
    finally:
        handle.close()


def append_log(text):
    try:
        handle = open(LOG_PATH, "a")
        handle.write(text + "\n")
        handle.close()
    except Exception:
        pass


def find_plugin(plugin_id):
    guid = System.Guid(plugin_id)
    plugin = Rhino.PlugIns.PlugIn.Find(guid)
    if plugin is None:
        rhp = os.environ.get("_RPT_RHP")
        if rhp and os.path.exists(rhp):
            Rhino.PlugIns.PlugIn.LoadPlugIn(rhp)
        plugin = Rhino.PlugIns.PlugIn.Find(guid)
    if plugin is None:
        raise RuntimeError("the RhinoPowerToys plugin could not be found or loaded")
    plugin_object = Rhino.RhinoApp.GetPlugInObject("RhinoPowerToys")
    if plugin_object is None:
        raise RuntimeError("the RhinoPowerToys plugin exposed no scripting object")
    return plugin, plugin_object


def selected_suites():
    requested = os.environ.get("_RPT_SUITES", "smoke,regression")
    return [name.strip() for name in requested.split(",") if name.strip()]


def close_rhino():
    """
    Closes Rhino without a save prompt. A worksession attached and detached during
    the run still asks to be saved at exit, so a new empty document replaces the
    test model first.
    """
    try:
        scriptcontext.doc.Modified = False
    except Exception:
        pass
    try:
        if not Rhino.Commands.Command.InCommand():
            Rhino.RhinoApp.RunScript("_-New _None", True)
            Rhino.RhinoDoc.ActiveDoc.Modified = False
    except Exception:
        append_log("could not start a new document before closing:\n" + traceback.format_exc())
    Rhino.RhinoApp.Exit(False)


def main():
    if not os.path.isdir(ARTIFACTS):
        os.makedirs(ARTIFACTS)
    handle = open(LOG_PATH, "w")
    handle.close()
    if os.path.exists(REPORT_PATH):
        os.remove(REPORT_PATH)

    state = {"guard": None, "window": None}

    def done(report):
        try:
            context.log("")
            context.log("%d passed, %d failed, %d errored out of %d"
                        % (report["counts"]["passed"], report["counts"]["failed"],
                           report["counts"]["error"], report["total"]))
        except Exception:
            pass
        try:
            for teardown in context.state.get("teardown", []):
                try:
                    teardown()
                except Exception:
                    append_log("teardown failed:\n" + traceback.format_exc())
            if state["window"] is not None:
                state["window"].restore()
        except Exception:
            append_log("could not put the window back:\n" + traceback.format_exc())
        try:
            if state["guard"] is not None:
                state["guard"].restore()
        except Exception:
            append_log("could not put the saved settings back:\n" + traceback.format_exc())
        write_report(report)
        close_rhino()

    try:
        import rpt_harness as h

        doc = scriptcontext.doc
        plugin, plugin_object = find_plugin(h.PLUGIN_ID)
        state["guard"] = h.SettingsGuard(plugin.Settings)

        context = h.Context(doc, plugin, plugin_object, TESTS, LOG_PATH, RUNTIME)
        context.state["teardown"] = []
        state["window"] = h.WindowGuard(context)
        state["window"].maximize()
        context.log("Rhino PowerToys in-Rhino tests")
        context.log("rhino          : %s" % Rhino.RhinoApp.Version)
        context.log("runtime        : %s (%s)" % (
            System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, RUNTIME))
        context.log("plugin version : %s" % plugin_object.Version)
        context.log("plugin path    : %s" % Rhino.PlugIns.PlugIn.PathFromId(System.Guid(h.PLUGIN_ID)))
        context.log("test modules   : %s" % plugin.TestModulesEnabled)
        context.log("suites         : %s" % ", ".join(selected_suites()))

        runner = h.Runner(context, done)
        import rpt_smoke
        import rpt_regression
        import rpt_parent_color
        import rpt_powerrename
        import rpt_rhinorun
        import rpt_advanced_paste
        import rpt_plugin_modules
        import rpt_custom_toolbar
        # Each module adds its own regression file; they run as one suite, in this order.
        suites = {"smoke": [rpt_smoke.SUITE],
                  "regression": [rpt_regression.SUITE, rpt_parent_color.SUITE, rpt_powerrename.SUITE, rpt_rhinorun.SUITE, rpt_advanced_paste.SUITE, rpt_plugin_modules.SUITE, rpt_custom_toolbar.SUITE]}
        for name in selected_suites():
            if name not in suites:
                context.log("unknown suite %r, skipping" % name)
                continue
            for suite in suites[name]:
                runner.add(suite)
        runner.start()

    except Exception:
        report = {"ok": False, "counts": {"passed": 0, "failed": 0, "error": 1}, "total": 1,
                  "results": [{"suite": "harness", "case": "start up", "status": "error",
                               "message": traceback.format_exc()}],
                  "artifacts": []}
        append_log(traceback.format_exc())
        try:
            if state["window"] is not None:
                state["window"].restore()
            if state["guard"] is not None:
                state["guard"].restore()
        except Exception:
            append_log(traceback.format_exc())
        write_report(report)
        close_rhino()


main()
