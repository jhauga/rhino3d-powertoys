using Rhino.UI;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// The Power Toys page in Rhino Options. Rhino asks for the page list every time Options
  /// opens, so the page is cheap and the state lives in the host. Switches apply at once,
  /// as in the Power Toys window, so OK and Cancel have nothing left to do.
  /// </summary>
  public sealed class DashboardOptionsPage : OptionsDialogPage
  {
    readonly ModuleHost host;
    DashboardView view;

    public DashboardOptionsPage(ModuleHost host) : base("Power Toys")
    {
      this.host = host;
    }

    /// <summary>The one view for this page, built the first time the page is shown.</summary>
    public override object PageControl => view ?? (view = new DashboardView(host));

    /// <summary>The view, once the page has been shown; for the test suites.</summary>
    public DashboardView View => view;

    public override bool OnActivate(bool active)
    {
      if (active)
      {
        RhinoPowerToysPlugin.Instance?.Catalog?.Scan();
        view?.RefreshNow();
      }
      return true;
    }

    public override bool OnApply() => true;

    public override void OnCancel()
    {
    }
  }
}
