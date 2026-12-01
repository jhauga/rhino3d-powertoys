using System;
using System.IO;
using Rhino.PlugIns;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Plugins;
using RhinoPowerToys.Modules;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>
  /// Finds installed plugins that carry the module marker and hosts them as External
  /// modules. Rhino has no plugin-loaded event, so the catalog scans at startup and whenever
  /// the dashboard opens or asks. Packages installed from the Package Manager appear after
  /// Rhino restarts.
  /// </summary>
  public sealed class PlugInCatalog
  {
    public const string SeenKey = "SeenPlugIns";

    readonly ModuleHost host;
    readonly Guid ownId;
    readonly MarkerCache cache = new MarkerCache();

    public PlugInCatalog(ModuleHost host, Guid ownId)
    {
      this.host = host;
      this.ownId = ownId;
    }

    /// <summary>Plugin files read at least once; for the test suites.</summary>
    public int FilesRead => cache.Reads;

    /// <summary>Adds every newly found module, reads every hosted one again, and returns how many were added.</summary>
    public int Scan()
    {
      int added = 0;
      try
      {
        var seen = SeenList.Load(host.Settings.GetStringList(SeenKey));
        int seenBefore = seen.Count;
        foreach (var pair in PlugIn.GetInstalledPlugIns())
        {
          var id = pair.Key;
          if (id == ownId || host.Find(id.ToString("D")) != null)
            continue;
          PlugInInfo info;
          try
          {
            info = PlugIn.GetPlugInInfo(id);
          }
          catch (Exception)
          {
            continue;
          }
          if (info == null || !info.IsDotNet)
            continue;
          var path = PlugIn.PathFromId(id);
          if (string.IsNullOrEmpty(path) || !File.Exists(path))
            continue;
          var marker = cache.Read(path);
          if (!marker.IsModule)
            continue;

          var name = string.IsNullOrWhiteSpace(info.Name) ? pair.Value : info.Name;
          host.Register(new ExternalPlugInModule(id, name, path, marker));
          added++;
          if (seen.Add(id))
          {
            RhinoLog.Instance.WriteLine(marker.Kind == MarkerKind.Compatible
              ? "Found the plug-in module " + name + "."
              : "Found the plug-in " + name + ", marked for module contract " + marker.Version + ", which this version does not read.");
          }
        }
        if (seen.Count != seenBefore)
          host.Settings.SetStringList(SeenKey, seen.Save());
        host.RefreshOwned();
      }
      catch (Exception ex)
      {
        RhinoLog.Instance.WriteLine("could not look for plug-in modules: " + ModuleHost.Describe(ex));
      }
      return added;
    }
  }
}
