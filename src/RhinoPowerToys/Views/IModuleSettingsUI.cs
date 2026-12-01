using System;
using System.Collections.Generic;
using Eto.Forms;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// A module that has settings or buttons on the dashboard implements this. The dashboard
  /// can be open in Options and in its own window at once, so every call builds new controls.
  /// </summary>
  public interface IModuleSettingsUI
  {
    /// <summary>The module's settings, or null when it has none.</summary>
    Control CreateSettingsControl();

    /// <summary>The heading above the settings control; a card that is not settings names itself.</summary>
    string SettingsHeading => "Settings";

    /// <summary>Buttons under the status line, such as "Show the Custom tab".</summary>
    IEnumerable<ModuleAction> GetActions();
  }

  /// <summary>A dashboard button a module offers.</summary>
  public sealed class ModuleAction
  {
    public ModuleAction(string text, Action run)
    {
      Text = text;
      Run = run;
    }

    public string Text { get; }

    public Action Run { get; }
  }
}
