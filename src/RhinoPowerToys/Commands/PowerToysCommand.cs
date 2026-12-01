using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// PowerToys opens the dashboard window. -PowerToys turns modules on and off from the
  /// command line, one Off/On option per module, for macros:
  /// <c>_-PowerToys _ParentLayerColor=_Off _Enter</c>.
  /// </summary>
  public class PowerToysCommand : Command
  {
    /// <summary>The option that prints every module with its tier and state.</summary>
    public const string ListOption = "List";

    public override string EnglishName => "PowerToys";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      var host = RhinoPowerToysPlugin.Instance?.Host;
      if (host == null)
      {
        RhinoLog.Instance.WriteLine("Power Toys did not start; see the lines printed when Rhino started.");
        return Result.Failure;
      }

      if (mode == RunMode.Interactive)
      {
        RhinoLog.Instance.WriteLine(RhinoPowerToysPlugin.ProductName + " " + RhinoPowerToysPlugin.ReleaseVersion);
        DashboardWindow.ShowOrActivate(host);
        return Result.Success;
      }
      return RunScripted(host);
    }

    static Result RunScripted(ModuleHost host)
    {
      var entries = host.Entries.ToList();
      var names = CommandLineNames.Assign(entries);
      var wanted = entries.ToDictionary(e => e, e => e.IsSwitchedOn);

      var get = new GetOption();
      get.SetCommandPrompt("Module to turn on or off. Press Enter when done");
      get.AcceptNothing(true);

      while (true)
      {
        get.ClearCommandOptions();
        var toggles = new List<(ModuleEntry Entry, OptionToggle Toggle, int Index)>();
        foreach (var entry in entries)
        {
          var toggle = new OptionToggle(wanted[entry], "Off", "On");
          int index = get.AddOptionToggle(names[entry], ref toggle);
          toggles.Add((entry, toggle, index));
        }
        int listIndex = get.AddOption(ListOption);

        var result = get.Get();
        if (result == GetResult.Option)
        {
          var chosen = get.Option();
          bool isList = get.OptionIndex() == listIndex
            || (chosen != null && string.Equals(chosen.EnglishName, ListOption, System.StringComparison.OrdinalIgnoreCase));
          if (isList)
          {
            PrintList(host, entries);
            continue;
          }
          foreach (var item in toggles)
            wanted[item.Entry] = item.Toggle.CurrentValue;
          continue;
        }
        if (result == GetResult.Nothing)
          break;
        return Result.Cancel;
      }

      int changes = 0;
      foreach (var entry in entries)
      {
        bool on = wanted[entry];
        if (on == entry.IsSwitchedOn)
          continue;
        host.SetEnabled(entry.Id, on);
        changes++;
        RhinoLog.Instance.WriteLine(entry.Name + ": " + ModuleStatus.Line(entry, host.RhinoBuild));
      }
      if (changes == 0)
        RhinoLog.Instance.WriteLine("No changes.");
      return Result.Success;
    }

    static void PrintList(ModuleHost host, IEnumerable<ModuleEntry> entries)
    {
      foreach (var entry in entries)
      {
        var line = entry.Name + " (" + ModuleStatus.TierLabel(entry.Tier) + "): " + ModuleStatus.Line(entry, host.RhinoBuild);
        var detail = ModuleStatus.Detail(entry);
        if (detail.Length > 0)
          line += " - " + detail;
        RhinoLog.Instance.WriteLine(line);
      }
    }
  }
}
