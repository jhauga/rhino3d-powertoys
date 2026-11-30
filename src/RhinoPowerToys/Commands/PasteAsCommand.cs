using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Paste;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// PasteAs shows what the clipboard text can become and makes the chosen one. -PasteAs
  /// takes the format on the command line for macros:
  /// <c>_-PasteAs _Format=_Polyline _Enter</c>. One command, one undo step.
  /// </summary>
  public class PasteAsCommand : ModuleCommand
  {
    public override string EnglishName => "PasteAs";

    protected override string ModuleId => ModuleIds.AdvancedPaste;

    protected override Result RunModuleCommand(RhinoDoc doc, RunMode mode)
    {
      var text = new Eto.Forms.Clipboard().Text;
      var parse = PasteOutputs.Read(text);
      if (!parse.Detected.HasValue)
      {
        RhinoLog.Instance.WriteLine("The clipboard holds no text to paste.");
        return Result.Nothing;
      }

      PasteFormat format;
      if (mode == RunMode.Interactive)
      {
        var dialog = new PasteAsDialog(parse);
        if (!dialog.ShowModal(RhinoEtoApp.MainWindow) || !dialog.SelectedFormat.HasValue)
          return Result.Cancel;
        format = dialog.SelectedFormat.Value;
      }
      else
      {
        var names = parse.Formats.Select(f => f.ToString()).ToArray();
        int chosen = 0;
        var get = new GetOption();
        get.SetCommandPrompt("Paste the clipboard as. Press Enter to paste");
        get.AcceptNothing(true);
        while (true)
        {
          get.ClearCommandOptions();
          int formatIndex = get.AddOptionList("Format", names, chosen);
          var result = get.Get();
          if (result == GetResult.Nothing)
            break;
          if (result != GetResult.Option)
            return Result.Cancel;
          if (get.Option()?.Index == formatIndex)
            chosen = get.Option().CurrentListOptionIndex;
        }
        format = parse.Formats[chosen];
      }

      Point3d? where = null;
      if (format == PasteFormat.Text)
      {
        var picked = RhinoGet.GetPoint("Point for the text", false, out var point);
        if (picked != Result.Success)
          return picked;
        where = point;
      }

      var outcome = PasteOutputs.Make(doc, parse, format, where);
      RhinoLog.Instance.WriteLine(outcome.Message);
      foreach (var line in parse.SkippedFor(format))
        RhinoLog.Instance.WriteLine("Skipped " + line + ".");
      doc.Views.Redraw();
      return outcome.Ok ? Result.Success : Result.Failure;
    }
  }
}
