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
      comparer = comparer ?? StringComparer.OrdinalIgnoreCase;
      var steps = new List<RenameStep>();
      var direct = new List<RenameStep>();
      var finals = new List<RenameStep>();

      foreach (var group in plan.Items.GroupBy(i => i.Row.ParentId))
      {
        var renames = group.Where(i => i.Changed && i.Flag == RenameFlag.None).ToList();
        if (renames.Count == 0)
          continue;
        var current = new HashSet<string>(group.Select(i => i.OriginalName), comparer);
        bool clash = renames.Any(r => group.Any(other => other.Id != r.Id && comparer.Equals(other.OriginalName, r.NewName)));
        if (!clash)
        {
          direct.AddRange(renames.Select(r => new RenameStep(r.Id, r.NewName, false)));
          continue;
        }

        var taken = new HashSet<string>(current, comparer);
        foreach (var r in renames)
          taken.Add(r.NewName);
        int n = 1;
        foreach (var r in renames)
        {
          string temp;
          do
          {
            temp = TemporaryPrefix + n++;
          }
          while (taken.Contains(temp));
          taken.Add(temp);
          steps.Add(new RenameStep(r.Id, temp, true));
          finals.Add(new RenameStep(r.Id, r.NewName, false));
        }
      }

      steps.AddRange(finals);
      steps.AddRange(direct);
      return steps;
    }
  }
}
