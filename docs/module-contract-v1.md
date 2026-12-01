# Module contract, version 1

How a Rhino 8 plug-in becomes a Rhino Power Toys module. The examples use a
plug-in named `AcmeTools` with a command named `AcmeCommand`.

## Mark the plug-in

Add one line to `Properties/AssemblyInfo.cs`:

```csharp
[assembly: System.Reflection.AssemblyMetadata("RhinoPowerToys.Module", "1")]
```

Power Toys reads the line from the plug-in file without loading it, and shows
the plug-in on its dashboard with a switch. The switch is Rhino's own load
protection, so turning the module off stops Rhino from loading the plug-in
the next time Rhino starts.

## Stop at once when turned off (optional)

A plug-in that is already loaded stays loaded until Rhino restarts. To stop
at once, a command can ask Power Toys whether the module is switched on. Add
this class to the plug-in:

```csharp
using System;
using Rhino.PlugIns;

static class PowerToysGate
{
  static readonly Guid PowerToysId = new Guid("8c34a4b4-9264-4637-9e3a-0a29aa8c2970");

  // True unless Power Toys is running and reports this plug-in as turned off.
  public static bool IsEnabled(Guid ownId)
  {
    try
    {
      var host = PlugIn.Find(PowerToysId);
      var api = host?.GetPlugInObject();
      var method = api?.GetType().GetMethod("IsModuleEnabled", new[] { typeof(string) });
      if (method == null)
        return true;
      return method.Invoke(api, new object[] { ownId.ToString("D") }) as bool? ?? true;
    }
    catch (Exception)
    {
      return true;
    }
  }
}
```

Then check it at the start of each command:

```csharp
protected override Result RunCommand(RhinoDoc doc, RunMode mode)
{
  if (!PowerToysGate.IsEnabled(PlugIn.Id))
  {
    RhinoApp.WriteLine("AcmeCommand is turned off in Power Toys.");
    return Result.Cancel;
  }
  // ...
}
```

`8c34a4b4-9264-4637-9e3a-0a29aa8c2970` is the id of Rhino Power Toys.
`IsModuleEnabled` returns false only when Power Toys hosts the plug-in and it
is switched off; for anything else, including a plug-in Power Toys does not
know, it returns true.

## Rules

- The plug-in has no reference to any Power Toys assembly, and works the same
  when Power Toys is not installed.
- Modules share no DLLs with each other. Rhino 8 loads every plug-in into one
  shared context, so two copies of the same DLL would resolve to whichever
  loaded first.
- Contract version `1` is the only one this release reads. A plug-in marked
  with another version is listed as incompatible.
- Turning a loaded module off takes effect after Rhino restarts, unless the
  plug-in uses the check above.

[Back to the overview](index.md)
