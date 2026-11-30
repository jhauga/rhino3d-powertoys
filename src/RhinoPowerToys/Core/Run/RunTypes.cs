using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RhinoPowerToys.Core.Run
{
  /// <summary>What a Rhino Run result is, and so what Enter does with it.</summary>
  public enum RunKind
  {
    Command,
    Alias,
    Layer,
    NamedView,
    NamedCPlane,
    Block,
    DisplayMode,
    Module,
    Math,
  }

  /// <summary>One thing Rhino Run can find.</summary>
  public sealed class RunItem
  {
    public RunItem(RunKind kind, string title, string subtitle = "", string key = null)
    {
      Kind = kind;
      Title = title ?? string.Empty;
      Subtitle = subtitle ?? string.Empty;
      Key = key ?? kind + ":" + Title;
    }

    public RunKind Kind { get; }

    /// <summary>What the list shows and the search matches: a command name, a layer path.</summary>
    public string Title { get; }

    /// <summary>A second line: an alias's macro, a module's state.</summary>
    public string Subtitle { get; }

    /// <summary>Identifies the item in the usage counts, such as "Layer:Walls::Interior".</summary>
    public string Key { get; }

    /// <summary>Anything the action needs: a layer id, a module id.</summary>
    public object Tag { get; set; }
  }

  /// <summary>A ranked result.</summary>
  public readonly struct RunMatch
  {
    public RunMatch(RunItem item, int score)
    {
      Item = item;
      Score = score;
    }

    public RunItem Item { get; }

    public int Score { get; }
  }

  /// <summary>What the query asks for, after its prefix.</summary>
  public sealed class RunQuery
  {
    public RunQuery(string text, IReadOnlyCollection<RunKind> kinds, bool math)
    {
      Text = text ?? string.Empty;
      Kinds = kinds;
      IsMath = math;
    }

    /// <summary>The query without its prefix.</summary>
    public string Text { get; }

    /// <summary>The kinds searched; null means every kind.</summary>
    public IReadOnlyCollection<RunKind> Kinds { get; }

    public bool IsMath { get; }

    /// <summary>
    /// PowerToys Run's prefixes: ">" commands (and aliases), "l " layers, "v " named views,
    /// "b " blocks, "d " display modes, "=" math. Anything else searches everything.
    /// </summary>
    public static RunQuery Parse(string query)
    {
      query = query ?? string.Empty;
      var trimmed = query.TrimStart();
      if (trimmed.StartsWith("=", StringComparison.Ordinal))
        return new RunQuery(trimmed.Substring(1).Trim(), null, true);
      if (trimmed.StartsWith(">", StringComparison.Ordinal))
        return new RunQuery(trimmed.Substring(1).Trim(), new[] { RunKind.Command, RunKind.Alias }, false);
      if (trimmed.Length >= 2 && trimmed[1] == ' ')
      {
        switch (char.ToLowerInvariant(trimmed[0]))
        {
          case 'l':
            return new RunQuery(trimmed.Substring(2).Trim(), new[] { RunKind.Layer }, false);
          case 'v':
            return new RunQuery(trimmed.Substring(2).Trim(), new[] { RunKind.NamedView }, false);
          case 'b':
            return new RunQuery(trimmed.Substring(2).Trim(), new[] { RunKind.Block }, false);
          case 'd':
            return new RunQuery(trimmed.Substring(2).Trim(), new[] { RunKind.DisplayMode }, false);
        }
      }
      return new RunQuery(trimmed.Trim(), null, false);
    }
  }

  /// <summary>
  /// How often each result was used, so frequent ones rank higher. Keeps the most used
  /// entries (200 by default) and stores them as "count TAB key" lines.
  /// </summary>
  public sealed class UsageCounts
  {
    public const int DefaultLimit = 200;
    readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
    readonly int limit;

    public UsageCounts(int limit = DefaultLimit)
    {
      this.limit = Math.Max(1, limit);
    }

    public int Count => counts.Count;

    public int Get(string key) => key != null && counts.TryGetValue(key, out var n) ? n : 0;

    public void Use(string key)
    {
      if (string.IsNullOrEmpty(key))
        return;
      counts[key] = Get(key) + 1;
      if (counts.Count > limit)
      {
        // The entry just used always stays, or a new entry could never build up a count.
        var keep = counts
          .OrderByDescending(p => p.Key == key)
          .ThenByDescending(p => p.Value)
          .ThenBy(p => p.Key, StringComparer.Ordinal)
          .Take(limit)
          .ToList();
        counts.Clear();
        foreach (var pair in keep)
          counts[pair.Key] = pair.Value;
      }
    }

    public string[] Save() => counts
      .OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
      .Take(limit)
      .Select(p => p.Value.ToString(CultureInfo.InvariantCulture) + "\t" + p.Key)
      .ToArray();

    public static UsageCounts Load(IEnumerable<string> lines, int limit = DefaultLimit)
    {
      var usage = new UsageCounts(limit);
      foreach (var line in lines ?? Enumerable.Empty<string>())
      {
        int tab = line?.IndexOf('\t') ?? -1;
        if (tab <= 0)
          continue;
        if (int.TryParse(line.Substring(0, tab), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0)
          usage.counts[line.Substring(tab + 1)] = n;
      }
      return usage;
    }
  }

  /// <summary>Picks the alias Rhino Run offers on its first run, never one already in use.</summary>
  public static class AliasChooser
  {
    public static readonly string[] Candidates = { "rr", "rrun", "rru" };

    /// <summary>The first candidate that is not taken, or null when all are.</summary>
    public static string Choose(Func<string, bool> isTaken)
      => Candidates.FirstOrDefault(c => isTaken == null || !isTaken(c));
  }
}
