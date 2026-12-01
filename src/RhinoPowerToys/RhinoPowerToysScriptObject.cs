using System.Runtime.InteropServices;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys
{
  /// <summary>
  /// The scripting surface returned by PlugIn.GetPlugInObject, reachable from Python as
  /// rs.GetPlugInObject("RhinoPowerToys"). Other plugins call IsModuleEnabled by reflection
  /// to learn whether Power Toys has them switched off.
  /// </summary>
  [ComVisible(true)]
  public class RhinoPowerToysScriptObject
  {
    /// <summary>The release version, such as 1.0.0-alpha.0.0.0.</summary>
    public string Version => RhinoPowerToysPlugin.ReleaseVersion;

    /// <summary>
    /// A JSON array with one object per module: id, name, tier, state, enabled (the person's
    /// switch), switchedOn, reason and hidden.
    /// </summary>
    public string ListModules()
    {
      var host = RhinoPowerToysPlugin.Instance?.Host;
      return host == null ? "[]" : ModuleListJson.Write(host.Entries);
    }

    /// <summary>
    /// Takes a built-in module id or a plugin GUID. False only when Power Toys hosts that
    /// module and it is switched off; true for anything Power Toys does not know.
    /// </summary>
    public bool IsModuleEnabled(string id)
    {
      var host = RhinoPowerToysPlugin.Instance?.Host;
      return host == null || host.IsModuleEnabled(id);
    }
  }
}
