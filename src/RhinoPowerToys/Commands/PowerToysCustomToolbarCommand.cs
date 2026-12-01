using Rhino;
using Rhino.Commands;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;

namespace RhinoPowerToys.Commands
{
  /// <summary>PowerToysCustomToolbar shows the Custom tab and brings it forward.</summary>
  [CommandStyle(Style.ScriptRunner)]
  public class PowerToysCustomToolbarCommand : ModuleCommand
  {
    public override string EnglishName => "PowerToysCustomToolbar";

    protected override string ModuleId => ModuleIds.CustomToolbar;

    protected override Result RunModuleCommand(RhinoDoc doc, RunMode mode)
    {
      if (!ToolbarStore.Show())
      {
        RhinoLog.Instance.WriteLine("The toolbar file " + ToolbarStore.FileName + ".rui was not found beside the plug-in: " + ToolbarStore.ExpectedPath);
        return Result.Failure;
      }
      RhinoLog.Instance.WriteLine("The Custom tab is shown. " + Modules.CustomToolbarModule.Tip);
      return Result.Success;
    }
  }
}
