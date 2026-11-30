using System.Collections.Generic;
using System.Linq;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// A child section that exists in the saved settings only once something is written to
  /// it. Reading a module's settings before the person changes anything stores nothing.
  /// </summary>
  public sealed class LazyChildSection : ISettingsSection
  {
    readonly ISettingsSection parent;
    readonly string name;
    ISettingsSection child;

    public LazyChildSection(ISettingsSection parent, string name)
    {
      this.parent = parent;
      this.name = name;
    }

    ISettingsSection Existing
    {
      get
      {
        if (child == null && parent.TryGetChild(name, out var found))
          child = found;
        return child;
      }
    }

    ISettingsSection Created => Existing ?? (child = parent.Child(name));

    public IEnumerable<string> Keys => Existing?.Keys ?? Enumerable.Empty<string>();

    public bool TryGetBool(string key, out bool value)
    {
      value = false;
      return Existing != null && Existing.TryGetBool(key, out value);
    }

    public bool TryGetString(string key, out string value)
    {
      value = null;
      return Existing != null && Existing.TryGetString(key, out value);
    }

    public bool TryGetInteger(string key, out int value)
    {
      value = 0;
      return Existing != null && Existing.TryGetInteger(key, out value);
    }

    public bool TryGetDouble(string key, out double value)
    {
      value = 0;
      return Existing != null && Existing.TryGetDouble(key, out value);
    }

    public bool TryGetStringList(string key, out string[] value)
    {
      value = null;
      return Existing != null && Existing.TryGetStringList(key, out value);
    }

    public void SetBool(string key, bool value) => Created.SetBool(key, value);

    public void SetString(string key, string value) => Created.SetString(key, value);

    public void SetInteger(string key, int value) => Created.SetInteger(key, value);

    public void SetDouble(string key, double value) => Created.SetDouble(key, value);

    public void SetStringList(string key, string[] value) => Created.SetStringList(key, value);

    public void Delete(string key) => Existing?.Delete(key);

    public ISettingsSection Child(string childName) => new LazyChildSection(Created, childName);

    public bool TryGetChild(string childName, out ISettingsSection found)
    {
      found = null;
      return Existing != null && Existing.TryGetChild(childName, out found);
    }
  }
}
