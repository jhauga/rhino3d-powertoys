# Tests

Three suites, in the order they should fail in:

| Suite | Runs in | Covers |
| --- | --- | --- |
| `unit` | `dotnet test`, no Rhino needed | the module host and the other plain C# under `src/RhinoPowerToys/Core` |
| `smoke` | Rhino 8 | the plugin loads at startup, its commands exist, the scripting object answers, the dashboard opens, the Options page is registered |
| `regression` | Rhino 8 | modules switched by macro, live toggling, failure isolation, the two dashboard views agreeing, undo records |

## Running them

From the repository folder:

```shell
powershell -File tests\run-tests.ps1
powershell -File tests\run-tests.ps1 -Suite unit
powershell -File tests\run-tests.ps1 -Suite regression -Runtime net8 -SkipBuild
```

| Parameter | Values |
| --- | --- |
| `-Suite` | `all` (default), `unit`, `rhino` (smoke and regression), `smoke`, `regression`; comma separated values work |
| `-Runtime` | `both` (default), `net8`, `net10`, `default` |
| `-SkipBuild` | skips the Release build before the in-Rhino suites |
| `-Template` | the `.3dm` to start from; Rhino opens a copy of it |
| `-ModuleDirs` | folders of other plug-ins to load beside Power Toys, separated by `;`; by default the contract 2 fixture and, when the 44 View repository sits next to this one, its build output |

Rhino 8 can host .NET 8 and .NET 10. The in-Rhino suites run once per runtime,
picked per launch with Rhino's `/netcore-8` and `/netcore-10` switches, so the
runtime chosen in Rhino's own options is left alone.

## How the in-Rhino suites work

`run-tests.ps1` builds the plugin, copies a template to
`tests/artifacts/test-model-<runtime>.3dm`, and starts Rhino with:

- `RHINO_PACKAGE_DIRS` set to the build output, so Rhino loads the fresh build
  with no install step;
- `_RHINO_POWERTOYS_TEST_MODULES=1`, which registers two hidden test modules,
  `FaultInjection` and `FaultInjectionPeer`. They count Idle ticks while on and
  throw on request. No other Rhino sees the variable;
- `/runscript` running `tests/rhino/run_in_rhino.py`.

Rhino Power Toys does most of its work outside commands: on `RhinoApp.Idle`, and
in undo records of its own. A script started with `-_RunPythonScript` is itself
a command, Idle does not fire while it runs, and an Undo inside it cannot undo
anything. So `run_in_rhino.py` only sets things up and returns. An Eto
`UITimer` in `rpt_harness.py` then steps through the cases, one step per tick,
while no command is running, the way a person works between commands.

A case is a Python function that takes the shared context. It may be a
generator that yields to let Rhino go idle:

```python
@SUITE.case("a module's handlers stop when it is turned off")
def live_toggle(ctx):
    ctx.switch("FaultInjection", True)
    yield h.until(lambda: ctx.module("FaultInjection").IdleTicks >= 3, 10, "Idle ticks")
    ctx.switch("FaultInjection", False)
    yield 10
```

No case sends keys or mouse clicks: another program may be in front of Rhino.
A case that needs a click on one of Rhino's own controls calls that control's
handler (`OnMouseDoubleClick`, for example) through reflection with Eto event
arguments, and a case that opens a dialog closes it by its title.

When the last case is done the runner writes
`tests/artifacts/rhino-report-<runtime>.json` and `rhino-tests-<runtime>.log`,
puts the plugin's saved settings and the window back as they were, and closes
Rhino. Rhino's exit code says nothing about the results, so `run-tests.ps1`
reads the report.

## Files

| File | Holds |
| --- | --- |
| `run-tests.ps1` | the launcher |
| `RhinoPowerToys.Core.Tests/` | the unit suite (xUnit); it compiles the plain folders of `Core` directly |
| `rhino/run_in_rhino.py` | the entry script Rhino runs |
| `rhino/rpt_harness.py` | the timer-driven runner, assertions, settings guard, and window captures (drawn offscreen, so nothing that covers the window can appear in them) |
| `rhino/rpt_smoke.py`, `rhino/rpt_regression.py` | the in-Rhino suites |
| `rhino/rpt_parent_color.py`, `rpt_layer_color.py`, `rpt_powerrename.py` and the other `rpt_*.py` files | each module's regression cases, run as part of the regression suite |
| `rhino/rpt_model.py` | builders for a generic layer tree and objects in a fresh document |
| `fixtures/` | `MarkerV1` and `NoMarker` (class libraries) and `MarkerV2` (a minimal plug-in marked for contract 2) for the module marker cases |
| `artifacts/` | reports, logs and screenshots of the last run (not committed) |

The in-Rhino scripts run under IronPython 2.7, so they stay ASCII.
