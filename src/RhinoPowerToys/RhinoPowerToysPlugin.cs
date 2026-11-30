using System.Linq;
using System.Reflection;
using Rhino.PlugIns;

namespace RhinoPowerToys
{
  /// <summary>
  /// The Rhino PowerToys plugin. It loads when Rhino starts so its modules can watch the
  /// document from the first moment, and hosts every PowerToys command.
  /// </summary>
  public class RhinoPowerToysPlugin : PlugIn
  {
    public RhinoPowerToysPlugin() { Instance = this; }

    /// <summary>The only instance of the plugin.</summary>
    public static RhinoPowerToysPlugin Instance { get; private set; }

    /// <summary>Loads at startup, not on the first command.</summary>
    public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

    /// <summary>Product name shown in printed lines and the dashboard.</summary>
    public const string ProductName = "Rhino PowerToys";

    /// <summary>Every line the plugin prints starts with this.</summary>
    public const string LogPrefix = "PowerToys: ";

    /// <summary>The release version, such as 1.0.0-alpha.0.0.0, from AssemblyInformationalVersion.</summary>
    public static string ReleaseVersion => typeof(RhinoPowerToysPlugin).Assembly
      .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
      .OfType<AssemblyInformationalVersionAttribute>()
      .Select(a => a.InformationalVersion)
      .FirstOrDefault() ?? "0.0.0";

    protected override LoadReturnCode OnLoad(ref string errorMessage)
    {
      return LoadReturnCode.Success;
    }
  }
}
