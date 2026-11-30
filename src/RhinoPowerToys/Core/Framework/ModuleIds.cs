using System;
using System.Linq;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>The ids of the built-in modules, and the rule every module id follows.</summary>
  public static class ModuleIds
  {
    public const string ParentLayerColor = "ParentLayerColor";
    public const string LayerColorDoubleClick = "LayerColorDoubleClick";
    public const string DragDropIcons = "DragDropIcons";
    public const string CustomToolbar = "CustomToolbar";
    public const string PowerRenameLayers = "PowerRenameLayers";
    public const string RhinoRun = "RhinoRun";
    public const string AdvancedPaste = "AdvancedPaste";

    /// <summary>The order built-in modules appear in on the dashboard.</summary>
    public static readonly string[] BuiltInOrder =
    {
      ParentLayerColor, LayerColorDoubleClick, DragDropIcons, CustomToolbar,
      PowerRenameLayers, RhinoRun, AdvancedPaste,
    };

    /// <summary>Letters and digits, starting with a letter; or a plugin GUID in D format.</summary>
    public static bool IsValid(string id)
    {
      if (string.IsNullOrEmpty(id))
        return false;
      if (Guid.TryParseExact(id, "D", out _))
        return true;
      return char.IsLetter(id[0]) && id.All(c => c < 128 && char.IsLetterOrDigit(c));
    }
  }
}
