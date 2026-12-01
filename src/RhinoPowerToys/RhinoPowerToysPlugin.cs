using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Rhino;
using Rhino.PlugIns;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Modules;
using RhinoPowerToys.Views;

namespace RhinoPowerToys
{
  /// <summary>
  /// The Rhino PowerToys plugin. It loads when Rhino starts so its modules can watch the
  /// document from the first moment, owns the module host, and hosts every PowerToys command.
  /// </summary>
  public class RhinoPowerToysPlugin : PlugIn
  {
    /// <summary>Set to 1 in the environment Rhino starts with to register the hidden test modules.</summary>
    public const string TestModulesVariable = "_RHINO_POWERTOYS_TEST_MODULES";

    readonly RhinoPowerToysScriptObject scriptObject = new RhinoPowerToysScriptObject();

    public RhinoPowerToysPlugin() { Instance = this; }

    /// <summary>The only instance of the plugin.</summary>
    public static RhinoPowerToysPlugin Instance { get; private set; }

    /// <summary>Loads at startup, not on the first command.</summary>
    public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

    /// <summary>Product name shown in printed lines and the dashboard.</summary>
    public const string ProductName = "Rhino PowerToys";

    /// <summary>Every line the plugin prints starts with this.</summary>
    public const string LogPrefix = Core.Framework.LogPrefix.Text;

    /// <summary>The documentation site.</summary>
    public const string DocsUrl = "https://jhauga.github.io/rhino3d-powertoys/";

    /// <summary>The module host; null only if startup failed.</summary>
    public ModuleHost Host { get; private set; }

    /// <summary>Runs work on the next Idle, outside the event that asked for it.</summary>
    public IdleQueue Idle { get; private set; }

    /// <summary>Finds installed plugins that are PowerToys modules.</summary>
    public PlugInCatalog Catalog { get; private set; }

    /// <summary>Whether the hidden test modules were registered at startup.</summary>
    public bool TestModulesEnabled { get; private set; }

    /// <summary>The release version, such as 1.0.0-alpha.0.0.0, from AssemblyInformationalVersion.</summary>
    public static string ReleaseVersion => typeof(RhinoPowerToysPlugin).Assembly
      .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
      .OfType<AssemblyInformationalVersionAttribute>()
      .Select(a => a.InformationalVersion)
      .FirstOrDefault() ?? "0.0.0";

    protected override LoadReturnCode OnLoad(ref string errorMessage)
    {
      try
      {
        TestModulesEnabled = Environment.GetEnvironmentVariable(TestModulesVariable) == "1";
        Idle = new IdleQueue(RhinoLog.Instance);
        Host = new ModuleHost(new RhinoSettingsStore(Settings), RhinoLog.Instance, RhinoApp.Version.ToString());

        Host.Register(new ParentLayerColorModule());
        Host.Register(new LayerColorDoubleClickModule());
        Host.Register(new CustomToolbarModule());
        Host.Register(new PowerRenameLayersModule());
        Host.Register(new RhinoRunModule());
        Host.Register(new AdvancedPasteModule());

        if (TestModulesEnabled)
        {
          Host.ShowHiddenModules = true;
          Host.Register(new FaultInjectionModule("FaultInjection", "Fault Injection"));
          Host.Register(new FaultInjectionModule("FaultInjectionPeer", "Fault Injection Peer"));
        }

        Host.Start();
        // Self-checks, toolbars and tips need the main window, which exists by the first Idle.
        Catalog = new PlugInCatalog(Host, Id);
        Idle.Enqueue(() =>
        {
          Host.StartDeferred();
          Catalog.Scan();
        });
        return LoadReturnCode.Success;
      }
      catch (Exception ex)
      {
        errorMessage = LogPrefix + "could not start: " + ModuleHost.Describe(ex);
        RhinoApp.WriteLine(errorMessage);
        return LoadReturnCode.ErrorNoDialog;
      }
    }

    protected override void OnShutdown()
    {
      try
      {
        Idle?.Clear();
        DashboardWindow.CloseIfOpen();
        Host?.Shutdown();
      }
      catch (Exception ex)
      {
        RhinoApp.WriteLine(LogPrefix + "could not shut down cleanly: " + ModuleHost.Describe(ex));
      }
      base.OnShutdown();
    }

    /// <summary>The "PowerToys" page in Rhino Options. Rhino asks every time Options opens.</summary>
    protected override void OptionsDialogPages(List<OptionsDialogPage> pages)
    {
      if (Host != null)
        pages.Add(new DashboardOptionsPage(Host));
    }

    /// <summary>The object scripts get from rs.GetPlugInObject("RhinoPowerToys").</summary>
    public override object GetPlugInObject() => scriptObject;
  }
}
