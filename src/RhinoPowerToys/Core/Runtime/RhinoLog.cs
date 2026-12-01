using Rhino;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>Prints to Rhino's command line, every line starting with "Power Toys: ".</summary>
  public sealed class RhinoLog : IHostLog
  {
    public static RhinoLog Instance { get; } = new RhinoLog();

    public void WriteLine(string message) => RhinoApp.WriteLine(LogPrefix.Apply(message));
  }
}
