using System;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>The words the dashboard and the command line use for tiers and states.</summary>
  public static class ModuleStatus
  {
    public const string WaitingForLayersPanel = "Waiting for the Layers panel to open";
    public const string RestartRequiredLine = "Turns off after Rhino restarts";
    public const string TurnsOnAfterRestartLine = "Turns on after Rhino restarts";

    /// <summary>The one-line status of a module.</summary>
    public static string Line(ModuleEntry entry, string rhinoBuild)
    {
      if (entry == null)
        return string.Empty;
      switch (entry.State)
      {
        case ModuleState.On:
          return "On";
        case ModuleState.Off:
          return "Off";
        case ModuleState.Failed:
          return "Stopped after an error: " + entry.Reason;
        case ModuleState.NotSupported:
          return "Not supported in this Rhino build (" + ShortBuild(rhinoBuild) + ")";
        case ModuleState.Waiting:
          return string.IsNullOrEmpty(entry.Reason) ? "Waiting" : entry.Reason;
        case ModuleState.RestartRequired:
          return string.IsNullOrEmpty(entry.Reason) ? RestartRequiredLine : entry.Reason;
        case ModuleState.Incompatible:
          return string.IsNullOrEmpty(entry.Reason) ? "Incompatible" : entry.Reason;
        default:
          return entry.State.ToString();
      }
    }

    /// <summary>The text shown under the status line, or empty: the reason a module is not supported.</summary>
    public static string Detail(ModuleEntry entry)
      => entry != null && entry.State == ModuleState.NotSupported ? entry.Reason : string.Empty;

    /// <summary>The reason line of an incompatible external module.</summary>
    public static string Incompatible(string contractVersion)
      => "Incompatible: module contract " + contractVersion + "; this version reads 1";

    public static string TierLabel(ModuleTier tier)
    {
      switch (tier)
      {
        case ModuleTier.Experimental:
          return "Experimental";
        case ModuleTier.External:
          return "External";
        default:
          return "Supported";
      }
    }

    /// <summary>One sentence on what the tier means.</summary>
    public static string TierSentence(ModuleTier tier)
    {
      switch (tier)
      {
        case ModuleTier.Experimental:
          return "Reaches into Rhino's own user interface, so a Rhino update may break it.";
        case ModuleTier.External:
          return "Another installed plug-in. Turning it off stops Rhino from loading it.";
        default:
          return "Uses only Rhino's public SDK.";
      }
    }

    /// <summary>The first three parts of a Rhino version: 8.37.26307.15001 becomes 8.37.26307.</summary>
    public static string ShortBuild(string version)
    {
      if (string.IsNullOrWhiteSpace(version))
        return string.Empty;
      var parts = version.Trim().Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
      return parts.Length <= 3 ? version.Trim() : string.Join(".", parts, 0, 3);
    }
  }
}
