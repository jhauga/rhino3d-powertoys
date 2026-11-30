using System;
using System.Collections.Generic;
using System.Linq;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Core.Tests
{
  /// <summary>An in-memory settings section that counts writes.</summary>
  sealed class FakeSettings : ISettingsSection
  {
    readonly Dictionary<string, object> values = new Dictionary<string, object>(StringComparer.Ordinal);
    readonly Dictionary<string, FakeSettings> children = new Dictionary<string, FakeSettings>(StringComparer.Ordinal);

    public int Writes { get; private set; }

    public IEnumerable<string> Keys => values.Keys.ToList();

    public IReadOnlyDictionary<string, FakeSettings> Children => children;

    bool TryGet<T>(string key, out T value)
    {
      if (values.TryGetValue(key, out var raw) && raw is T typed)
      {
        value = typed;
        return true;
      }
      value = default;
      return false;
    }

    void Set(string key, object value)
    {
      values[key] = value;
      Writes++;
    }

    public bool TryGetBool(string key, out bool value) => TryGet(key, out value);

    public bool TryGetString(string key, out string value) => TryGet(key, out value);

    public bool TryGetInteger(string key, out int value) => TryGet(key, out value);

    public bool TryGetDouble(string key, out double value) => TryGet(key, out value);

    public bool TryGetStringList(string key, out string[] value) => TryGet(key, out value);

    public void SetBool(string key, bool value) => Set(key, value);

    public void SetString(string key, string value) => Set(key, value);

    public void SetInteger(string key, int value) => Set(key, value);

    public void SetDouble(string key, double value) => Set(key, value);

    public void SetStringList(string key, string[] value) => Set(key, value);

    public void Delete(string key) => values.Remove(key);

    public ISettingsSection Child(string name)
    {
      if (!children.TryGetValue(name, out var child))
        children[name] = child = new FakeSettings();
      return child;
    }

    public bool TryGetChild(string name, out ISettingsSection child)
    {
      var found = children.TryGetValue(name, out var typed);
      child = typed;
      return found;
    }

    public FakeSettings ModuleSection(string id) => (FakeSettings)Child(ModuleHost.ModuleSectionPrefix + id);

    public int TotalWrites => Writes + children.Values.Sum(c => c.TotalWrites);
  }

  sealed class FakeLog : IHostLog
  {
    public List<string> Lines { get; } = new List<string>();

    public void WriteLine(string message) => Lines.Add(message);
  }

  /// <summary>A module whose behavior each test sets.</summary>
  sealed class TestModule : PowerToysModule
  {
    readonly string id;
    readonly ModuleTier tier;
    readonly bool defaultEnabled;

    public TestModule(string id, ModuleTier tier = ModuleTier.Supported, bool defaultEnabled = true)
    {
      this.id = id;
      this.tier = tier;
      this.defaultEnabled = defaultEnabled;
    }

    public override string Id => id;

    public override string Name => id + " Module";

    public override string Description => "A module for the unit tests.";

    public override ModuleTier Tier => tier;

    public override bool DefaultEnabled => defaultEnabled;

    public bool HiddenValue { get; set; }

    public override bool Hidden => HiddenValue;

    public Func<SelfCheck> CheckResult { get; set; } = () => SelfCheck.Pass;

    public Exception ThrowInEnable { get; set; }

    public Exception ThrowInDisable { get; set; }

    public int EnableCount { get; private set; }

    public int DisableCount { get; private set; }

    public int HandlerRuns { get; private set; }

    public ModuleContext Context { get; private set; }

    /// <summary>The guarded handler Enable attached, as an event source would call it.</summary>
    public EventHandler Handler { get; private set; }

    /// <summary>What the handler does each time it runs.</summary>
    public Action HandlerBody { get; set; } = () => { };

    public override SelfCheck Check() => CheckResult();

    protected internal override void Enable(ModuleContext context)
    {
      EnableCount++;
      Context = context;
      Handler = context.Wrap((EventHandler)((s, e) => { HandlerRuns++; HandlerBody(); }));
      if (ThrowInEnable != null)
        throw ThrowInEnable;
    }

    protected internal override void Disable()
    {
      DisableCount++;
      if (ThrowInDisable != null)
        throw ThrowInDisable;
    }

    public void Fire() => Handler?.Invoke(this, EventArgs.Empty);
  }
}
