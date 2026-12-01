using System.Collections.Generic;
using Eto.Forms;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Custom Toolbar: a toolbar named Custom, shipped empty for a person's own tools. It is
  /// shown when Rhino starts (a setting, on by default), and a tip explains how to fill it.
  /// </summary>
  public sealed class CustomToolbarModule : PowerToysModule, IModuleSettingsUI
  {
    public const string ShowAtStartupKey = "ShowAtStartup";
    public const string TipKey = "TipShown.CustomToolbar";
    public const string Tip = "Ctrl+drag tools onto the Custom tab to add them, Shift+drag them off to remove them, or run PowerToysCustomToolbar to show the tab.";

    ModuleContext context;

    public override string Id => ModuleIds.CustomToolbar;

    public override string Name => "Custom Toolbar";

    public override string Description =>
      "A toolbar named Custom for your own tools, shown when Rhino starts. Ctrl+drag a button from " +
      "any toolbar onto it to copy the button there, Shift+drag a button off it to remove it. Rhino " +
      "keeps your changes. PowerToysCustomToolbar shows the tab at any time.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    /// <summary>Show the Custom tab when Rhino starts.</summary>
    public bool ShowAtStartup => context?.Settings.GetBool(ShowAtStartupKey, true) ?? true;

    /// <summary>Times the startup routine ran; for the test suites.</summary>
    public int StartupRuns { get; private set; }

    protected internal override void OnRegistered(ModuleContext moduleContext)
    {
      context = moduleContext;
    }

    protected internal override void Enable(ModuleContext moduleContext)
    {
      context = moduleContext;
      // The toolbar needs the main window, which exists by the first Idle.
      RhinoPowerToysPlugin.Instance?.Idle?.Enqueue(moduleContext.Wrap(Startup));
    }

    protected internal override void Disable()
    {
    }

    /// <summary>What happens on the first Idle after the module turns on.</summary>
    public void Startup()
    {
      StartupRuns++;
      ToolbarStore.EnsureOpen();
      if (ShowAtStartup)
        ToolbarStore.Show();
      // Rhino does not tell a plugin whether a toolbar has buttons, so the tip shows once.
      var root = RhinoPowerToysPlugin.Instance?.Host?.Settings;
      if (root != null && !root.GetBool(TipKey, false))
      {
        root.SetBool(TipKey, true);
        context?.Log.Info(Tip);
      }
    }

    public Control CreateSettingsControl()
    {
      var show = new CheckBox { Text = "Show the Custom tab when Rhino starts", Checked = ShowAtStartup };
      show.CheckedChanged += (sender, e) => context?.Settings.UpdateBool(ShowAtStartupKey, show.Checked == true);
      return new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = 8,
        Items =
        {
          show,
          new Label { Text = Tip, Wrap = WrapMode.Word },
          new Label { Text = "Toolbar file: " + ToolbarStore.ExpectedPath, Wrap = WrapMode.Word },
        },
      };
    }

    public IEnumerable<ModuleAction> GetActions()
    {
      yield return new ModuleAction("Show the Custom tab", () => RhinoPowerToysPlugin.Instance?.Idle?.Enqueue(() => ToolbarStore.Show()));
    }
  }
}
