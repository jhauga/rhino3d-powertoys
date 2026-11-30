using System.Collections.Generic;
using System.Linq;
using Rhino;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>
  /// <see cref="ISettingsSection"/> over Rhino's PersistentSettings. Reads go through the
  /// TryGet methods only, because a Get call with a default stores that default.
  /// </summary>
  public sealed class RhinoSettingsStore : ISettingsSection
  {
    readonly PersistentSettings settings;

    public RhinoSettingsStore(PersistentSettings settings)
    {
      this.settings = settings;
    }

    public IEnumerable<string> Keys => settings.Keys.ToList();

    public bool TryGetBool(string key, out bool value) => settings.TryGetBool(key, out value);

    public bool TryGetString(string key, out string value) => settings.TryGetString(key, out value);

    public bool TryGetInteger(string key, out int value) => settings.TryGetInteger(key, out value);

    public bool TryGetDouble(string key, out double value) => settings.TryGetDouble(key, out value);

    public bool TryGetStringList(string key, out string[] value) => settings.TryGetStringList(key, out value);

    public void SetBool(string key, bool value) => settings.SetBool(key, value);

    public void SetString(string key, string value) => settings.SetString(key, value ?? string.Empty);

    public void SetInteger(string key, int value) => settings.SetInteger(key, value);

    public void SetDouble(string key, double value) => settings.SetDouble(key, value);

    public void SetStringList(string key, string[] value) => settings.SetStringList(key, value ?? new string[0]);

    public void Delete(string key)
    {
      if (settings.Keys.Contains(key))
        settings.DeleteItem(key);
    }

    public ISettingsSection Child(string name) => new RhinoSettingsStore(settings.AddChild(name));

    public bool TryGetChild(string name, out ISettingsSection child)
    {
      if (settings.TryGetChild(name, out var found) && found != null)
      {
        child = new RhinoSettingsStore(found);
        return true;
      }
      child = null;
      return false;
    }
  }
}
