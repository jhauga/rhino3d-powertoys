using System;

namespace RhinoPowerToys.Core.Rename
{
  /// <summary>One layer as the rename engine sees it. Rows come in the Layers panel's order.</summary>
  public sealed class RenameRow
  {
    public RenameRow(Guid id, Guid parentId, string name, int depth = 0, int objectCount = 0, string colorHex = "#000000", string linetype = "Continuous")
    {
      Id = id;
      ParentId = parentId;
      Name = name ?? string.Empty;
      Depth = depth;
      ObjectCount = objectCount;
      ColorHex = colorHex ?? string.Empty;
      Linetype = linetype ?? string.Empty;
    }

    public Guid Id { get; }

    /// <summary>Guid.Empty for a top-level layer.</summary>
    public Guid ParentId { get; }

    /// <summary>The leaf name, without the parent path.</summary>
    public string Name { get; }

    /// <summary>0 for a top-level layer.</summary>
    public int Depth { get; }

    public int ObjectCount { get; }

    /// <summary>#RRGGBB.</summary>
    public string ColorHex { get; }

    public string Linetype { get; }
  }

  public enum TextFormat
  {
    None,
    Lower,
    Upper,
    Title,
    Capitalize,
  }

  public enum RenameScope
  {
    /// <summary>The layers selected in the Layers panel, or every layer when none is selected.</summary>
    Selected,
    All,
  }

  /// <summary>PowerRename's options, mapped to layers.</summary>
  public sealed class RenameOptions
  {
    public string Search { get; set; } = string.Empty;

    public string Replace { get; set; } = string.Empty;

    public bool UseRegex { get; set; }

    public bool MatchAll { get; set; }

    public bool CaseSensitive { get; set; }

    public bool Enumerate { get; set; }

    public bool RandomStrings { get; set; }

    public TextFormat Format { get; set; } = TextFormat.None;

    /// <summary>Rename layers that have sublayers (PowerRename's folders).</summary>
    public bool IncludeParents { get; set; } = true;

    /// <summary>Rename layers that have no sublayers (PowerRename's files).</summary>
    public bool IncludeChildren { get; set; } = true;

    /// <summary>Widen a selection to every layer beneath it (PowerRename's subfolders).</summary>
    public bool IncludeSublayers { get; set; } = true;

    public RenameScope Scope { get; set; } = RenameScope.Selected;

    public RenameOptions Clone() => (RenameOptions)MemberwiseClone();
  }

  /// <summary>The moment of the rename, for the date and time placeholders.</summary>
  public interface IClock
  {
    DateTime Now { get; }
  }

  /// <summary>Random values for the random string placeholders.</summary>
  public interface IRandomSource
  {
    /// <summary>A number from 0 up to, not including, maxExclusive.</summary>
    int Next(int maxExclusive);

    Guid NewGuid();
  }

  public sealed class SystemClock : IClock
  {
    public static SystemClock Instance { get; } = new SystemClock();

    public DateTime Now => DateTime.Now;
  }

  public sealed class SystemRandomSource : IRandomSource
  {
    readonly Random random = new Random();

    public int Next(int maxExclusive) => random.Next(maxExclusive);

    public Guid NewGuid() => Guid.NewGuid();
  }

  public enum RenameFlag
  {
    None,
    Empty,
    Invalid,
    Duplicate,
  }
}
