using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// The option name each module gets in -PowerToys. Rhino option names are letters and
  /// digits starting with a letter. Built-in modules use their id; an external module uses
  /// its plugin name with everything else removed, or PlugIn&lt;n&gt; when that is empty or taken.
  /// </summary>
  public static class CommandLineNames
  {
    /// <summary>Names the command itself uses, which no module may take.</summary>
    public static readonly string[] Reserved = { "List" };

    /// <summary>
    /// Assigns names in the given order. Built-in names are taken first, so an external
    /// plugin can never push a built-in module off its id.
    /// </summary>
    public static IReadOnlyDictionary<ModuleEntry, string> Assign(IEnumerable<ModuleEntry> entries)
    {
      var list = entries.ToList();
      var taken = new HashSet<string>(Reserved, StringComparer.OrdinalIgnoreCase);
      var result = new Dictionary<ModuleEntry, string>();

      foreach (var entry in list.Where(e => e.Tier != ModuleTier.External))
      {
        var name = Sanitize(entry.Id);
        if (name.Length == 0 || taken.Contains(name))
          name = NextFallback(taken);
        taken.Add(name);
        result[entry] = name;
      }

      foreach (var entry in list.Where(e => e.Tier == ModuleTier.External))
      {
        var name = Sanitize(entry.Name);
        if (name.Length == 0 || taken.Contains(name))
          name = NextFallback(taken);
        taken.Add(name);
        result[entry] = name;
      }
      return result;
    }

    /// <summary>The ASCII letters and digits of the text, with leading digits dropped.</summary>
    public static string Sanitize(string text)
    {
      var builder = new StringBuilder();
      foreach (var c in text ?? string.Empty)
      {
        bool asciiLetter = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        bool digit = c >= '0' && c <= '9';
        if (asciiLetter || (digit && builder.Length > 0))
          builder.Append(c);
      }
      return builder.ToString();
    }

    static string NextFallback(HashSet<string> taken)
    {
      for (int n = 1; ; n++)
      {
        var candidate = "PlugIn" + n;
        if (!taken.Contains(candidate))
          return candidate;
      }
    }
  }
}
