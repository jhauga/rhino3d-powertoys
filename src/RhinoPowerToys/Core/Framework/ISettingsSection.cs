using System.Collections.Generic;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// One section of the saved settings. Reads never store anything: a missing key means
  /// the caller's default. The Rhino implementation wraps PersistentSettings.
  /// </summary>
  public interface ISettingsSection
  {
    IEnumerable<string> Keys { get; }

    bool TryGetBool(string key, out bool value);

    bool TryGetString(string key, out string value);

    bool TryGetInteger(string key, out int value);

    bool TryGetDouble(string key, out double value);

    bool TryGetStringList(string key, out string[] value);

    void SetBool(string key, bool value);

    void SetString(string key, string value);

    void SetInteger(string key, int value);

    void SetDouble(string key, double value);

    void SetStringList(string key, string[] value);

    void Delete(string key);

    /// <summary>The child section with this name, created when missing.</summary>
    ISettingsSection Child(string name);

    /// <summary>The child section with this name, without creating it.</summary>
    bool TryGetChild(string name, out ISettingsSection child);
  }

  /// <summary>Read-with-default and write-on-change helpers over <see cref="ISettingsSection"/>.</summary>
  public static class SettingsSectionExtensions
  {
    public static bool GetBool(this ISettingsSection section, string key, bool fallback)
      => section.TryGetBool(key, out var value) ? value : fallback;

    public static string GetString(this ISettingsSection section, string key, string fallback)
      => section.TryGetString(key, out var value) && value != null ? value : fallback;

    public static int GetInteger(this ISettingsSection section, string key, int fallback)
      => section.TryGetInteger(key, out var value) ? value : fallback;

    public static double GetDouble(this ISettingsSection section, string key, double fallback)
      => section.TryGetDouble(key, out var value) ? value : fallback;

    public static string[] GetStringList(this ISettingsSection section, string key)
      => section.TryGetStringList(key, out var value) && value != null ? value : new string[0];

    /// <summary>Writes the value only when it differs from what is saved.</summary>
    public static void UpdateBool(this ISettingsSection section, string key, bool value)
    {
      if (!section.TryGetBool(key, out var saved) || saved != value)
        section.SetBool(key, value);
    }

    /// <summary>Writes the value only when it differs from what is saved.</summary>
    public static void UpdateString(this ISettingsSection section, string key, string value)
    {
      if (!section.TryGetString(key, out var saved) || saved != value)
        section.SetString(key, value ?? string.Empty);
    }
  }
}
