# -*- coding: utf-8 -*-
"""
Test framework for the suites that run inside Rhino.

RhinoCommon only exists inside a running Rhino, so these suites cannot use a
normal .NET test runner. Rhino Power Toys also does most of its work outside
commands: on RhinoApp.Idle, and in undo records of its own. A script started
with -_RunPythonScript is itself a command, Idle does not fire while it runs,
and an Undo inside it cannot undo anything. So the runner here starts after
the entry script returns: an Eto UITimer steps through the cases, one step
per tick, only while no command is running. Between ticks Rhino goes idle and
the plugin's Idle handlers run, as they do for a person.

A case is a function that takes the shared context. It may be a generator:

    yield           waits one tick (Rhino goes idle in between)
    yield 5         waits five ticks
    yield until(lambda: condition, 10)
                    waits until the condition holds, failing after 10 s

Written for IronPython 2.7 (what -_RunPythonScript hosts), so ASCII only.
"""

import json
import os
import time
import traceback
import types

import clr
import System
import Rhino

try:
    clr.AddReference("System.Drawing")
except Exception:
    pass

PLUGIN_ID = "8c34a4b4-9264-4637-9e3a-0a29aa8c2970"
CASE_TIMEOUT_SECONDS = 90
TICK_SECONDS = 0.05
COMMAND_WATCHDOG_SECONDS = 15


# ---- Assertions -------------------------------------------------------------


class Failure(AssertionError):
    """Raised by the assertions below. Carries the message shown in the report."""
    pass


def ok(condition, message):
    if not condition:
        raise Failure(message)


def equal(actual, expected, message):
    if actual != expected:
        raise Failure("%s: expected %r, got %r" % (message, expected, actual))


def contains(container, item, message):
    if item not in container:
        raise Failure("%s: %r not found in %r" % (message, item, container))


def not_none(value, message):
    if value is None:
        raise Failure(message + ": got None")
    return value


# ---- Waiting ----------------------------------------------------------------


class until(object):
    """Yielded by a case: wait until predicate() is true, at most timeout seconds."""

    def __init__(self, predicate, timeout=10.0, message="condition"):
        self.predicate = predicate
        self.timeout = timeout
        self.message = message
        self.deadline = None


# ---- Suites -----------------------------------------------------------------


class Suite(object):
    """A named list of cases that run in order. Each case takes the shared context."""

    def __init__(self, name, description=""):
        self.name = name
        self.description = description
        self.cases = []

    def case(self, title):
        def register(function):
            self.cases.append((title, function))
            return function
        return register


# ---- The runner -------------------------------------------------------------


class Runner(object):
    """
    Runs cases from an Eto UITimer, outside any command, and calls done(report)
    after the last one.
    """

    def __init__(self, context, done):
        self.context = context
        self.done = done
        self.results = []
        self.queue = []
        self.current = None
        self.busy = False
        self.timer = None
        self.finished = False
        self.command_since = None
        self.watchdog = None

    def add(self, suite):
        self.queue.append(("suite", suite.name, None))
        for title, function in suite.cases:
            self.queue.append(("case", suite.name, (title, function)))

    def start(self):
        import Eto.Forms
        clr.AddReference("System.Windows.Forms")
        import System.Windows.Forms as WF
        self.timer = Eto.Forms.UITimer()
        self.timer.Interval = TICK_SECONDS
        self.timer.Elapsed += self._tick
        self.timer.Start()
        # The step timer cannot fire while a step is still inside RunScript, so a macro
        # that leaves a command waiting at a prompt is watched by a second timer, which
        # Rhino's command loop keeps running.
        self.watchdog = WF.Timer()
        self.watchdog.Interval = 1000
        self.watchdog.Tick += self._watch
        self.watchdog.Start()

    def _watch(self, sender, args):
        if self.finished:
            self.watchdog.Stop()
            return
        if not Rhino.Commands.Command.InCommand():
            self.command_since = None
            return
        if self.command_since is None:
            self.command_since = time.time()
            self.cancels = 0
        elif time.time() - self.command_since > COMMAND_WATCHDOG_SECONDS:
            self.cancels = getattr(self, "cancels", 0) + 1
            if self.cancels <= 2:
                self.context.log("        a command waited for input for %d s; cancelled it" % COMMAND_WATCHDOG_SECONDS)
                Rhino.RhinoApp.PostCancelEvent(self.context.doc.RuntimeSerialNumber)
            else:
                # A cancel cannot close a dialog. Close Rhino's own dialogs (never another
                # application's window) and say which ones they were.
                titles = close_own_dialogs()
                self.context.log("        a command still waited; closed Rhino's own dialogs: %r" % titles)
            self.command_since = time.time()

    def _tick(self, sender, args):
        if self.busy or self.finished:
            return
        if Rhino.Commands.Command.InCommand():
            return
        self.busy = True
        try:
            self._step()
        except Exception:
            self.context.log("runner error: " + traceback.format_exc())
        finally:
            self.busy = False

    def _step(self):
        if self.current is None:
            if not self.queue:
                self._finish()
                return
            kind, suite_name, payload = self.queue.pop(0)
            if kind == "suite":
                self.context.log("")
                self.context.log("== suite: %s ==" % suite_name)
                return
            title, function = payload
            self.current = {"suite": suite_name, "case": title, "started": time.time(),
                            "generator": None, "wait": 0, "until": None}
            try:
                result = function(self.context)
            except Exception:
                self._record_exception()
                return
            if isinstance(result, types.GeneratorType):
                self.current["generator"] = result
                self._advance(None)
            else:
                self._record("passed", "")
            return

        if time.time() - self.current["started"] > CASE_TIMEOUT_SECONDS:
            self._record("error", "the case did not finish within %d s" % CASE_TIMEOUT_SECONDS)
            return
        if self.current["wait"] > 0:
            self.current["wait"] -= 1
            return
        waiting = self.current["until"]
        if waiting is not None:
            try:
                satisfied = bool(waiting.predicate())
            except Exception:
                self._record_exception()
                return
            if not satisfied:
                if time.time() > waiting.deadline:
                    self._record("failed", "timed out after %s s waiting for %s" % (waiting.timeout, waiting.message))
                return
            self.current["until"] = None
        self._advance(None)

    def _advance(self, value):
        generator = self.current["generator"]
        try:
            yielded = generator.send(value)
        except StopIteration:
            self._record("passed", "")
            return
        except Exception:
            self._record_exception()
            return
        if isinstance(yielded, until):
            yielded.deadline = time.time() + yielded.timeout
            self.current["until"] = yielded
        elif isinstance(yielded, int):
            self.current["wait"] = max(0, yielded - 1)
        else:
            self.current["wait"] = 0

    def _record_exception(self):
        info = _current_exception()
        if isinstance(info, Failure):
            self._record("failed", str(info))
        else:
            self._record("error", traceback.format_exc())

    def _record(self, status, message):
        record = {"suite": self.current["suite"], "case": self.current["case"],
                  "status": status, "message": message,
                  "seconds": round(time.time() - self.current["started"], 2)}
        generator = self.current.get("generator")
        if generator is not None:
            try:
                generator.close()
            except Exception:
                pass
        self.results.append(record)
        self.current = None
        marker = {"passed": "PASS", "failed": "FAIL", "error": "ERROR"}[status]
        self.context.log("%-5s %s / %s" % (marker, record["suite"], record["case"]))
        if message:
            for line in message.strip().splitlines():
                self.context.log("        " + line)

    def _finish(self):
        self.finished = True
        if self.timer is not None:
            self.timer.Stop()
        self.done(self.report())

    def counts(self):
        summary = {"passed": 0, "failed": 0, "error": 0}
        for record in self.results:
            summary[record["status"]] = summary[record["status"]] + 1
        return summary

    def report(self):
        counts = self.counts()
        return {
            "ok": counts["failed"] == 0 and counts["error"] == 0 and len(self.results) > 0,
            "counts": counts,
            "total": len(self.results),
            "results": self.results,
            "artifacts": self.context.artifacts,
        }


def _current_exception():
    import sys
    return sys.exc_info()[1]


# ---- Shared context ---------------------------------------------------------


class Context(object):
    """Everything the cases share: the document, the plugin, paths, logging and state."""

    def __init__(self, doc, plugin, plugin_object, tests_dir, log_path, runtime):
        self.doc = doc
        self.plugin = plugin
        self.api = plugin_object
        self.host = plugin.Host
        self.tests_dir = tests_dir
        self.root = os.path.dirname(tests_dir)
        self.artifacts_dir = os.path.join(tests_dir, "artifacts")
        self.log_path = log_path
        self.runtime = runtime
        self.artifacts = []
        self.state = {}
        if not os.path.isdir(self.artifacts_dir):
            os.makedirs(self.artifacts_dir)

    def log(self, message):
        text = "%s" % message
        handle = open(self.log_path, "a")
        try:
            handle.write(text + "\n")
        finally:
            handle.close()
        Rhino.RhinoApp.WriteLine(text)

    def artifact(self, name, description):
        self.artifacts.append({"path": name, "description": description})

    def artifact_path(self, name):
        return os.path.join(self.artifacts_dir, name)

    def run(self, macro):
        """
        Runs a command macro now, as a toolbar button or a typed macro does; returns
        whether it ran, the result, and what it printed. Echo stays on: with echo off,
        Rhino 8.37 drops a plain option that comes first after a plugin command
        (_-PowerToys _List), which a person's macro never meets.
        """
        mark = printed_mark()
        ran = Rhino.RhinoApp.RunScript(macro, True)
        Rhino.RhinoApp.Wait()
        return {"ran": bool(ran),
                "result": str(Rhino.Commands.Command.LastCommandResult),
                "printed": printed_since(mark)}

    def entry(self, module_id):
        return not_none(self.host.Find(module_id), "module " + module_id)

    def module(self, module_id):
        return self.entry(module_id).Module

    def modules(self):
        """ListModules as a dictionary of id -> entry."""
        result = {}
        for item in json.loads(str(self.api.ListModules())):
            result[item["id"]] = item
        return result

    def switch(self, module_id, on):
        """Turns a module on or off with -PowerToys, as a macro would."""
        value = "_On" if on else "_Off"
        return self.run("_-PowerToys _%s=%s _Enter" % (module_id, value))


def history():
    text = Rhino.RhinoApp.CommandHistoryWindowText
    return str(text) if text is not None else ""


def printed_mark():
    """
    Starts collecting printed lines. Rhino keeps only so much command history,
    so a long run cannot slice it by length; the history is cleared instead,
    and the log file keeps the record of the run.
    """
    Rhino.RhinoApp.ClearCommandHistoryWindow()
    return 0


def printed_since(mark):
    return history()[mark:]


def read_text(path):
    handle = open(path, "r")
    try:
        return handle.read()
    finally:
        handle.close()


def plugin_type(context, full_name):
    """A type from the plugin's own assembly, such as RhinoPowerToys.Views.DashboardWindow."""
    return context.plugin.GetType().Assembly.GetType(full_name)


def static_property(context, full_name, name):
    cls = not_none(plugin_type(context, full_name), full_name)
    return cls.GetProperty(name).GetValue(None, None)


# ---- Saved settings ---------------------------------------------------------


def _try_get(method, key, placeholder):
    try:
        result = method(key)
    except TypeError:
        result = method(key, placeholder)
    return result[1] if result[0] else None


def _snapshot(settings):
    values = {}
    for key in list(settings.Keys):
        key = str(key)
        for kind, method, placeholder in (
                ("bool", settings.TryGetBool, False),
                ("int", settings.TryGetInteger, 0),
                ("double", settings.TryGetDouble, 0.0),
                ("list", settings.TryGetStringList, None),
                ("string", settings.TryGetString, "")):
            try:
                value = _try_get(method, key, placeholder)
            except Exception:
                value = None
            if value is not None:
                if kind == "list":
                    value = [str(v) for v in value]
                values[key] = (kind, value)
                break
    children = {}
    for name in list(settings.ChildKeys):
        name = str(name)
        children[name] = _snapshot(settings.GetChild(name))
    return {"values": values, "children": children}


def _clear(settings):
    for key in list(settings.Keys):
        settings.DeleteItem(key)
    for name in list(settings.ChildKeys):
        settings.DeleteChild(name)


def _restore(settings, snapshot):
    for key, pair in snapshot["values"].items():
        kind, value = pair
        if kind == "bool":
            settings.SetBool(key, value)
        elif kind == "int":
            settings.SetInteger(key, value)
        elif kind == "double":
            settings.SetDouble(key, value)
        elif kind == "list":
            settings.SetStringList(key, System.Array[System.String](value))
        else:
            settings.SetString(key, value)
    for name, child in snapshot["children"].items():
        _restore(settings.AddChild(name), child)


class SettingsGuard(object):
    """
    Keeps the plugin's saved settings as they were before the run: a snapshot at
    the start, everything put back at the end. Reads only through Keys,
    ChildKeys and the TryGet methods, because a Get call with a default stores
    that default.
    """

    def __init__(self, settings):
        self.settings = settings
        self.saved = _snapshot(settings)

    def restore(self):
        _clear(self.settings)
        _restore(self.settings, self.saved)


# ---- Main window ------------------------------------------------------------


class WindowGuard(object):
    """Maximizes Rhino's main window for the run and puts it back afterwards."""

    def __init__(self, context):
        self.context = context
        self.window = None
        self.previous = None

    def maximize(self):
        try:
            import Rhino.UI
            import Eto.Forms
            window = Rhino.UI.RhinoEtoApp.MainWindow
            self.previous = window.WindowState
            window.WindowState = Eto.Forms.WindowState.Maximized
            self.window = window
        except Exception:
            self.context.log("window not maximized: " + traceback.format_exc().strip().splitlines()[-1])

    def restore(self):
        if self.window is None:
            return
        try:
            self.window.WindowState = self.previous
        finally:
            self.window = None


# ---- Rhino's own windows ----------------------------------------------------


def close_own_dialogs():
    """
    Posts WM_CLOSE to every visible top-level window of this Rhino process except
    the main window, and returns their titles. Only Rhino's own windows are ever
    touched; nothing is sent to another application, and no keys or clicks are sent.
    """
    import ctypes
    pid = System.Diagnostics.Process.GetCurrentProcess().Id
    main = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle.ToInt64()
    user32 = ctypes.windll.user32
    found = []
    WNDENUMPROC = ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)

    def callback(hwnd, lparam):
        owner = ctypes.c_ulong()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and user32.IsWindowVisible(hwnd) and (hwnd or 0) != main:
            buffer = ctypes.create_unicode_buffer(256)
            user32.GetWindowTextW(hwnd, buffer, 256)
            found.append((hwnd, buffer.value))
        return True

    user32.EnumWindows(WNDENUMPROC(callback), 0)
    for hwnd, title in found:
        user32.PostMessageW(hwnd, 0x0010, 0, 0)
    return [title for hwnd, title in found]


# ---- Clipboard --------------------------------------------------------------


def set_clipboard_text(text, tries=20):
    """
    Puts text on the Windows clipboard and reads it back, retrying while another program
    holds the clipboard. Returns the text read back (empty when it never took).
    """
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF
    got = ""
    for attempt in range(tries):
        try:
            WF.Clipboard.SetDataObject(WF.DataObject(WF.DataFormats.UnicodeText, text), True, 5, 50)
            got = str(WF.Clipboard.GetText() or "").replace("\r\n", "\n")
            if got == text:
                return got
        except Exception:
            pass
        time.sleep(0.1)
    return got


def clipboard_formats():
    """The formats on the Windows clipboard now, to tell whether something else copied."""
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF
    try:
        data = WF.Clipboard.GetDataObject()
        return sorted(str(f) for f in data.GetFormats(False)) if data is not None else []
    except Exception:
        return []


# ---- Clipboard save and restore ---------------------------------------------


def save_clipboard():
    """
    A copy of everything on the Windows clipboard, so a case that copies and
    pastes can put the person's clipboard back afterwards. Best effort: formats
    that cannot be read are left out.
    """
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF
    saved = WF.DataObject()
    try:
        data = WF.Clipboard.GetDataObject()
        if data is not None:
            for fmt in data.GetFormats(False):
                try:
                    value = data.GetData(fmt, False)
                    if value is not None:
                        saved.SetData(fmt, value)
                except Exception:
                    pass
    except Exception:
        pass
    return saved


def restore_clipboard(saved):
    clr.AddReference("System.Windows.Forms")
    import System.Windows.Forms as WF
    try:
        if saved is not None and len(list(saved.GetFormats(False))) > 0:
            WF.Clipboard.SetDataObject(saved, True)
        else:
            WF.Clipboard.Clear()
    except Exception:
        pass


# ---- Captures ---------------------------------------------------------------


def capture_window(context, window, file_name, description):
    """
    Renders an Eto window's own content to a PNG in tests/artifacts. The window
    is drawn offscreen through WPF, not copied from the screen, so nothing that
    happens to cover it (another application, a dialog) can end up in the
    picture. Best effort: logs and returns None when the window cannot be drawn.
    """
    try:
        clr.AddReference("PresentationCore")
        clr.AddReference("PresentationFramework")
        clr.AddReference("WindowsBase")
        import System.IO
        from System.Windows.Media import PixelFormats
        from System.Windows.Media.Imaging import RenderTargetBitmap, PngBitmapEncoder, BitmapFrame
        native = window.ControlObject
        element = getattr(native, "Content", None) or native
        width = int(element.ActualWidth)
        height = int(element.ActualHeight)
        if width <= 0 or height <= 0:
            raise RuntimeError("the window has no size yet")
        bitmap = RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32)
        bitmap.Render(element)
        encoder = PngBitmapEncoder()
        encoder.Frames.Add(BitmapFrame.Create(bitmap))
        stream = System.IO.File.Create(context.artifact_path(file_name))
        try:
            encoder.Save(stream)
        finally:
            stream.Close()
        context.artifact(file_name, description)
        return file_name
    except Exception:
        context.log("        capture skipped: " + traceback.format_exc().strip().splitlines()[-1])
        return None
