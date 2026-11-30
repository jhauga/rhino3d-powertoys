using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Modules;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// RhinoRun opens the search box at the cursor. -RhinoRun takes the query on the command
  /// line and acts on the top result, for macros: <c>_-RhinoRun "l Walls"</c>, or with
  /// <c>_Action=_Shift</c> or <c>_Action=_Ctrl</c> as Shift+Enter and Ctrl+Enter.
  /// </summary>
  public class RhinoRunCommand : ModuleCommand
  {
    public override string EnglishName => "RhinoRun";

    protected override string ModuleId => ModuleIds.RhinoRun;

    protected override Result RunModuleCommand(RhinoDoc doc, RunMode mode)
    {
      var plugin = RhinoPowerToysPlugin.Instance;
      var module = plugin.Host.Find(ModuleId)?.Module as RhinoRunModule;

      if (mode == RunMode.Interactive)
      {
        var added = module?.OfferAlias(RhinoRunModule.AskWithMessageBox);
        if (added != null)
          RhinoLog.Instance.WriteLine("Typing " + added + " now opens Rhino Run.");

        var window = new RhinoRunWindow(doc, plugin.Host, module);
        window.PlaceAtCursor();
        var choice = window.ShowModal(RhinoEtoApp.MainWindow);
        if (choice?.Item == null)
          return Result.Cancel;
        return Act(doc, plugin, module, choice.Item, choice.Modifier);
      }

      var get = new GetString();
      get.SetCommandPrompt("Search Rhino");
      var actions = new[] { "Enter", "Shift", "Ctrl" };
      int actionValue = 0;
      while (true)
      {
        get.ClearCommandOptions();
        int actionIndex = get.AddOptionList("Action", actions, actionValue);
        var got = get.Get();
        if (got == GetResult.Option)
        {
          if (get.Option()?.Index == actionIndex)
            actionValue = get.Option().CurrentListOptionIndex;
          continue;
        }
        if (got != GetResult.String)
          return Result.Cancel;
        break;
      }

      var query = get.StringResult();
      var items = RhinoRunActions.Collect(doc, plugin.Host);
      var found = RhinoRunActions.Search(query, items, module?.Usage, 1);
      if (found.Count == 0)
      {
        RhinoLog.Instance.WriteLine("Rhino Run found nothing for \"" + query + "\".");
        return Result.Nothing;
      }
      return Act(doc, plugin, module, found[0], (RunModifier)actionValue);
    }

    static Result Act(RhinoDoc doc, RhinoPowerToysPlugin plugin, RhinoRunModule module, Core.Run.RunItem item, RunModifier modifier)
    {
      var line = RhinoRunActions.Execute(doc, plugin.Host, plugin.Idle, item, modifier);
      module?.Used(item);
      if (line.Length > 0)
        RhinoLog.Instance.WriteLine(line);
      return Result.Success;
    }
  }
}
