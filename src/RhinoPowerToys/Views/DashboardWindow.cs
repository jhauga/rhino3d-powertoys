using System;
using System.ComponentModel;
using Eto.Drawing;
using Eto.Forms;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// The window the PowerToys command opens. There is only ever one; running the command
  /// again brings it to the front.
  /// </summary>
  public sealed class DashboardWindow : Form
  {
    public const string WindowTitle = "Power Toys";

    DashboardWindow(ModuleHost host)
    {
      Title = WindowTitle;
      ClientSize = new Size(880, 560);
      MinimumSize = new Size(640, 400);
      Resizable = true;
      Maximizable = true;
      Minimizable = false;
      ShowInTaskbar = false;
      View = new DashboardView(host);
      Content = View;
      this.UseRhinoStyle();
    }

    /// <summary>The open window, or null.</summary>
    public static DashboardWindow Current { get; private set; }

    public DashboardView View { get; }

    public static void ShowOrActivate(ModuleHost host)
    {
      // Rhino has no plugin-loaded event, so the dashboard looks again whenever it opens.
      RhinoPowerToysPlugin.Instance?.Catalog?.Scan();
      if (Current != null)
      {
        Current.BringToFront();
        Current.Focus();
        return;
      }
      Current = new DashboardWindow(host) { Owner = RhinoEtoApp.MainWindow };
      Current.Show();
    }

    public static void CloseIfOpen()
    {
      Current?.Close();
      Current = null;
    }

    protected override void OnLoadComplete(EventArgs e)
    {
      base.OnLoadComplete(e);
      this.RestorePosition();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
      this.SavePosition();
      base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
      base.OnClosed(e);
      if (ReferenceEquals(Current, this))
        Current = null;
    }
  }
}
