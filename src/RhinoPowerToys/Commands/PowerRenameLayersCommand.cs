using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Rename;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Modules;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// PowerRenameLayers opens the PowerRename window. -PowerRenameLayers takes the same
  /// options on the command line for macros, renames every layer that passes, and lists the
  /// ones it skipped:
  /// <c>_-PowerRenameLayers _Search "Wall" _Replace "Fence" _Scope=_All _Enter</c>.
  /// </summary>
  public class PowerRenameLayersCommand : ModuleCommand
  {
    public override string EnglishName => "PowerRenameLayers";

    protected override string ModuleId => ModuleIds.PowerRenameLayers;

    protected override Result RunModuleCommand(RhinoDoc doc, RunMode mode)
    {
      var module = RhinoPowerToysPlugin.Instance.Host.Find(ModuleId)?.Module as PowerRenameLayersModule;
      var engine = LayerRename.NewEngine();
      var selection = LayerRename.SelectedIds(doc);

      if (mode == RunMode.Interactive)
      {
        var window = new PowerRenameWindow(doc, module, engine, selection, insideCommand: true);
        bool renamed = window.ShowModal(RhinoEtoApp.MainWindow);
        return renamed || window.Renamed > 0 ? Result.Success : Result.Cancel;
      }
      return RunScripted(doc, engine, selection, module);
    }

    static Result RunScripted(RhinoDoc doc, RenameEngine engine, List<System.Guid> selection, PowerRenameLayersModule module)
    {
      var options = new RenameOptions { Scope = selection.Count > 0 ? RenameScope.Selected : RenameScope.All };
      var formats = new[] { "None", "Lower", "Upper", "Title", "Capitalize" };
      var scopes = new[] { "Selected", "All" };

      var get = new GetOption();
      get.SetCommandPrompt("Rename layers. Press Enter to rename");
      get.AcceptNothing(true);

      while (true)
      {
        get.ClearCommandOptions();
        int searchIndex = AddText(get, "Search", options.Search);
        int replaceIndex = AddText(get, "Replace", options.Replace);
        var regex = new OptionToggle(options.UseRegex, "No", "Yes");
        var matchAll = new OptionToggle(options.MatchAll, "No", "Yes");
        var caseSensitive = new OptionToggle(options.CaseSensitive, "No", "Yes");
        var enumerate = new OptionToggle(options.Enumerate, "No", "Yes");
        var random = new OptionToggle(options.RandomStrings, "No", "Yes");
        var parents = new OptionToggle(options.IncludeParents, "No", "Yes");
        var children = new OptionToggle(options.IncludeChildren, "No", "Yes");
        var sublayers = new OptionToggle(options.IncludeSublayers, "No", "Yes");
        get.AddOptionToggle("Regex", ref regex);
        get.AddOptionToggle("MatchAll", ref matchAll);
        get.AddOptionToggle("CaseSensitive", ref caseSensitive);
        get.AddOptionToggle("Enumerate", ref enumerate);
        get.AddOptionToggle("Random", ref random);
        int formatIndex = get.AddOptionList("Format", formats, (int)options.Format);
        get.AddOptionToggle("IncludeParents", ref parents);
        get.AddOptionToggle("IncludeChildren", ref children);
        get.AddOptionToggle("IncludeSublayers", ref sublayers);
        int scopeIndex = get.AddOptionList("Scope", scopes, options.Scope == RenameScope.Selected ? 0 : 1);

        var result = get.Get();
        if (result == GetResult.Nothing)
          break;
        if (result != GetResult.Option)
          return Result.Cancel;

        options.UseRegex = regex.CurrentValue;
        options.MatchAll = matchAll.CurrentValue;
        options.CaseSensitive = caseSensitive.CurrentValue;
        options.Enumerate = enumerate.CurrentValue;
        options.RandomStrings = random.CurrentValue;
        options.IncludeParents = parents.CurrentValue;
        options.IncludeChildren = children.CurrentValue;
        options.IncludeSublayers = sublayers.CurrentValue;

        var chosen = get.Option();
        if (chosen == null)
          continue;
        if (chosen.Index == searchIndex || chosen.Index == replaceIndex)
        {
          bool isSearch = chosen.Index == searchIndex;
          var text = new GetString();
          text.SetCommandPrompt(isSearch ? "Search for" : "Replace with");
          text.AcceptNothing(true);
          var got = text.Get();
          if (got == GetResult.Cancel)
            return Result.Cancel;
          var value = got == GetResult.Nothing ? string.Empty : text.StringResult();
          if (isSearch)
            options.Search = value;
          else
            options.Replace = value;
        }
        else if (chosen.Index == formatIndex)
        {
          options.Format = (TextFormat)chosen.CurrentListOptionIndex;
        }
        else if (chosen.Index == scopeIndex)
        {
          options.Scope = chosen.CurrentListOptionIndex == 0 ? RenameScope.Selected : RenameScope.All;
        }
      }

      var rows = LayerRename.Rows(doc);
      var plan = engine.PlanSkippingFlagged(rows, selection, options, SystemClock.Instance, new SystemRandomSource(), out var skipped);
      if (plan.Error.Length > 0)
      {
        RhinoLog.Instance.WriteLine(plan.Error);
        return Result.Failure;
      }

      var applied = LayerRename.Apply(doc, plan, engine.SiblingComparer);
      RhinoLog.Instance.WriteLine("Renamed " + (applied.Renamed == 1 ? "1 layer" : applied.Renamed + " layers") + ".");
      foreach (var item in skipped)
        RhinoLog.Instance.WriteLine("Skipped \"" + item.OriginalName + "\" -> \"" + item.NewName + "\": " + item.Reason);
      foreach (var (kept, wanted) in applied.Failed)
        RhinoLog.Instance.WriteLine("Could not rename \"" + kept + "\" to \"" + wanted + "\": Rhino kept the old name.");
      module?.Remember(options.Search, options.Replace);
      return applied.Renamed > 0 ? Result.Success : Result.Nothing;
    }

    /// <summary>An option that shows its text after an equals sign; plain when Rhino will not show that text.</summary>
    static int AddText(GetOption get, string name, string value)
    {
      var shown = string.IsNullOrEmpty(value) ? "\"\"" : "\"" + value + "\"";
      int index = get.AddOption(name, shown);
      return index > 0 ? index : get.AddOption(name);
    }
  }
}
