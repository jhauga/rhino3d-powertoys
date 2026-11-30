using System;
using System.Collections.Generic;
using System.Linq;

namespace RhinoPowerToys.Core.Rename
{
  /// <summary>One rename to carry out, in order.</summary>
  public readonly struct RenameStep
  {
    public RenameStep(Guid id, string name, bool temporary)
    {
      Id = id;
      Name = name;
      Temporary = temporary;
    }

    public Guid Id { get; }

    public string Name { get; }

    /// <summary>A name used only on the way to the final one.</summary>
    public bool Temporary { get; }
  }

  /// <summary>A layer's current name and the name it should have, with its parent.</summary>
  public readonly struct NameChange
  {
    public NameChange(Guid id, Guid parent, string current, string target)
    {
      Id = id;
      Parent = parent;
      Current = current ?? string.Empty;
      Target = target ?? string.Empty;
    }

    public Guid Id { get; }

    public Guid Parent { get; }

    public string Current { get; }

    public string Target { get; }
  }

  /// <summary>
  /// Orders the renames so no sibling clash happens partway through. Rhino refuses, without
  /// saying so, to give a layer a name a sibling still has, so A to B and B to A cannot run
  /// one after the other. In every group of siblings where some new name is a name a sibling
  /// has now, all of that group's renames first go to unique temporary names, then to their
  /// final names. Other groups rename directly.
  /// </summary>
  public static class SwapPlanner
  {
    public const string TemporaryPrefix = "PowerToysRename";

    public static IReadOnlyList<RenameStep> Plan(RenamePlan plan, StringComparer comparer)
    {
      var renames = plan.Items
        .Where(i => i.Changed && i.Flag == RenameFlag.None)
        .Select(i => new NameChange(i.Id, i.Row.ParentId, i.OriginalName, i.NewName));
      var siblings = plan.Items.Select(i => new NameChange(i.Id, i.Row.ParentId, i.OriginalName, i.OriginalName));
      return Plan(renames, siblings, comparer);
    }

    /// <summary>
    /// The general form: renames from current to target names, among siblings with their
    /// current names (the renamed layers included or not). Used again by undo and redo,
    /// which rename from whatever the document holds then.
    /// </summary>
    public static IReadOnlyList<RenameStep> Plan(IEnumerable<NameChange> renames, IEnumerable<NameChange> siblings, StringComparer comparer)
    {
      comparer = comparer ?? StringComparer.OrdinalIgnoreCase;
      var wanted = renames.Where(r => !string.Equals(r.Current, r.Target, StringComparison.Ordinal)).ToList();
      var everyone = siblings.Concat(wanted).GroupBy(s => s.Id).Select(g => g.First()).ToList();
      var steps = new List<RenameStep>();
      var direct = new List<RenameStep>();
      var finals = new List<RenameStep>();

      foreach (var group in wanted.GroupBy(r => r.Parent))
      {
        var groupRenames = group.ToList();
        var others = everyone.Where(s => s.Parent == group.Key).ToList();
        bool clash = groupRenames.Any(r => others.Any(o => o.Id != r.Id && comparer.Equals(o.Current, r.Target)));
        if (!clash)
        {
          direct.AddRange(groupRenames.Select(r => new RenameStep(r.Id, r.Target, false)));
          continue;
        }

        var taken = new HashSet<string>(others.Select(o => o.Current), comparer);
        foreach (var r in groupRenames)
          taken.Add(r.Target);
        int n = 1;
        foreach (var r in groupRenames)
        {
          string temp;
          do
          {
            temp = TemporaryPrefix + n++;
          }
          while (taken.Contains(temp));
          taken.Add(temp);
          steps.Add(new RenameStep(r.Id, temp, true));
          finals.Add(new RenameStep(r.Id, r.Target, false));
        }
      }

      steps.AddRange(finals);
      steps.AddRange(direct);
      return steps;
    }
  }
}
