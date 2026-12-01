using System;
using System.IO;
using Rhino;
using Rhino.UI;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>
  /// Everything Power Toys does with its toolbar file, RhinoPowerToys.rui, which ships beside
  /// the .rhp with one empty toolbar, Custom. Rhino 8 opens that file when the plugin loads
  /// and records a person's changes to it separately. Rhino 8 turns toolbar groups into
  /// containers, so <see cref="ToolbarFile.GroupCount"/> is 0 and a toolbar is shown with
  /// the -ShowToolBar command, by its qualified name. Rhino 9 edits RUI files again; this is
  /// the one class that should need to change for it.
  /// </summary>
  public static class ToolbarStore
  {
    public const string FileName = "RhinoPowerToys";
    public const string ToolbarName = "Custom";
    public static readonly Guid FileId = new Guid("591c13db-8dc4-4dc3-8277-4e981d0a95fa");
    public static readonly Guid ToolbarId = new Guid("8be30991-c56c-45ef-81ee-d603f0988b76");

    /// <summary>How Rhino 8 names the toolbar across every open file.</summary>
    public static string QualifiedName => FileName + "." + ToolbarName;

    /// <summary>Times the Custom tab was shown since Rhino started; for the test suites.</summary>
    public static int ShowCount { get; private set; }

    /// <summary>The open toolbar file, or null.</summary>
    public static ToolbarFile File => RhinoApp.ToolbarFiles.FindByName(FileName, true);

    public static bool IsOpen => File != null;

    /// <summary>The toolbar file beside the plugin, where Rhino looks for it.</summary>
    public static string ExpectedPath
    {
      get
      {
        var plugin = RhinoPowerToysPlugin.Instance;
        var folder = plugin == null ? null : Path.GetDirectoryName(plugin.Assembly.Location);
        return folder == null ? string.Empty : Path.Combine(folder, FileName + ".rui");
      }
    }

    /// <summary>Opens the toolbar file when Rhino has not; returns whether it is open.</summary>
    public static bool EnsureOpen()
    {
      if (IsOpen)
        return true;
      var path = ExpectedPath;
      if (path.Length == 0 || !System.IO.File.Exists(path))
        return false;
      RhinoApp.ToolbarFiles.Open(path);
      return IsOpen;
    }

    /// <summary>
    /// Shows the Custom tab. Rhino puts it in a container of its own the first time
    /// ("Custom 01"), which the person can dock or drag into another container; Rhino
    /// remembers where. Must run outside a command, or in a ScriptRunner command.
    /// </summary>
    public static bool Show()
    {
      if (!EnsureOpen())
        return false;
      ShowCount++;
      return RhinoApp.RunScript("_-ShowToolBar \"" + QualifiedName + "\" _Enter", false);
    }
  }
}
