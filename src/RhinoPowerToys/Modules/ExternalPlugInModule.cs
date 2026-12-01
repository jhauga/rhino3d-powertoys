using System;
using System.Collections.Generic;
using Eto.Forms;
using Rhino.PlugIns;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Plugins;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Another installed plugin, hosted as a module because it carries the module marker. Its
  /// switch is Rhino's own load protection (the Enabled box in Options > Plug-ins), so the
  /// dashboard and that page always agree and Power Toys stores no copy. A plugin that is
  /// already loaded cannot be unloaded: turning it off takes effect when Rhino restarts,
  /// unless the plugin asks Power Toys at the start of its commands.
  /// </summary>
  public sealed class ExternalPlugInModule : PowerToysModule, IModuleSettingsUI
  {
    readonly Guid plugInId;
    readonly string name;
    bool loadFailed;

    public ExternalPlugInModule(Guid plugInId, string name, string path, MarkerResult marker)
    {
      this.plugInId = plugInId;
      this.name = string.IsNullOrWhiteSpace(name) ? plugInId.ToString("D") : name;
      FilePath = path ?? string.Empty;
      Marker = marker ?? new MarkerResult(MarkerKind.Compatible, ModuleMarkerReader.ContractVersion);
    }

    public Guid PlugInId => plugInId;

    public string FilePath { get; }

    public MarkerResult Marker { get; }

    public override string Id => plugInId.ToString("D");

    public override string Name => name;

    public override string Description =>
      "Another installed plug-in, hosted as a Power Toys module. Turning it off sets Rhino's own load " +
      "protection, the Enabled box in Options > Plug-ins, so Rhino does not load it when it next starts. " +
      "A plug-in that is already loaded stays loaded until then, unless it checks Power Toys itself.";

    public override ModuleTier Tier => ModuleTier.External;

    public override bool DefaultEnabled => true;

    public override bool OwnsSwitch => true;

    protected internal override bool ReadSwitch()
    {
      bool exists = PlugIn.PlugInExists(plugInId, out _, out bool loadProtected);
      return exists && !loadProtected;
    }

    protected internal override ModuleReport Report()
    {
      if (Marker.Kind == MarkerKind.Incompatible)
        return new ModuleReport(ModuleState.Incompatible, ModuleStatus.Incompatible(Marker.Version));
      if (!PlugIn.PlugInExists(plugInId, out bool loaded, out bool loadProtected))
        return new ModuleReport(ModuleState.Off, "The plug-in is no longer installed.");
      if (loadProtected)
        return loaded ? new ModuleReport(ModuleState.RestartRequired, ModuleStatus.RestartRequiredLine) : new ModuleReport(ModuleState.Off);
      if (!loaded && loadFailed)
        return new ModuleReport(ModuleState.RestartRequired, ModuleStatus.TurnsOnAfterRestartLine);
      return new ModuleReport(ModuleState.On);
    }

    /// <summary>Allows Rhino to load the plugin, and loads it now when it is not loaded yet.</summary>
    protected internal override void Enable(ModuleContext context)
    {
      PlugIn.SetLoadProtection(plugInId, true);
      PlugIn.PlugInExists(plugInId, out bool loaded, out _);
      // Rhino will not load a plugin it blocked earlier in this session; that then waits for a restart.
      loadFailed = !loaded && !PlugIn.LoadPlugIn(plugInId);
    }

    /// <summary>Protects the plugin from loading; one that is loaded stays loaded until Rhino restarts.</summary>
    protected internal override void Disable()
    {
      PlugIn.SetLoadProtection(plugInId, false);
      loadFailed = false;
    }

    public Control CreateSettingsControl() => new Label
    {
      Text = "File: " + FilePath + (Marker.Kind == MarkerKind.Incompatible
        ? "\nThis plug-in is marked for module contract " + Marker.Version + "; this version of Power Toys reads contract " + ModuleMarkerReader.ContractVersion + "."
        : string.Empty),
      Wrap = WrapMode.Word,
    };

    public IEnumerable<ModuleAction> GetActions()
    {
      yield return new ModuleAction("Rescan plug-ins", () => RhinoPowerToysPlugin.Instance?.Catalog?.Scan());
    }
  }
}
