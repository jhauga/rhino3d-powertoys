# Plugin Modules

**Tier: External.** Each plug-in keeps the state Rhino already has for it.

Other installed plug-ins, hosted on the dashboard with their own switch.

## What it does

A plug-in that marks itself as a Power Toys module appears on the dashboard
after the built-in modules, by name, with the External tier. Its switch is
Rhino's own load protection: the Enabled box of that plug-in in Options >
Plug-ins. The dashboard and Options always agree, and a plug-in turned off in
Options shows as off on the dashboard.

- **Turning it off** stops Rhino from loading the plug-in. If the plug-in is
  already loaded, it stays loaded until Rhino restarts, and the dashboard
  says so. A plug-in that checks Power Toys at the start of its commands stops
  at once instead.
- **Turning it on** allows Rhino to load it again, and loads it at once.
  When Rhino already refused to load it in this session, it loads after
  Rhino restarts, and the dashboard says so.
- A plug-in marked for a newer module contract is listed as incompatible,
  with its switch disabled.

Power Toys looks for modules when Rhino starts and whenever the dashboard
opens. **Rescan plug-ins** on the dashboard looks again. A module plug-in
installed from the Package Manager appears after Rhino restarts, because
Rhino loads new packages only when it starts.

## Making a plug-in a module

See the [module contract](../module-contract-v1.md).

[Back to the overview](../index.md)
