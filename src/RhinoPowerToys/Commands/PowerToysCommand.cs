using Rhino;
using Rhino.Commands;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// PowerToys: prints the product name and version.
  /// </summary>
  public class PowerToysCommand : Command
  {
    public override string EnglishName => "PowerToys";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      RhinoApp.WriteLine(RhinoPowerToysPlugin.LogPrefix + RhinoPowerToysPlugin.ProductName + " " + RhinoPowerToysPlugin.ReleaseVersion);
      return Result.Success;
    }
  }
}
