using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RhinoPowerToys.Core.Rename
{
  /// <summary>One row of the preview: a layer, what it becomes, and what is wrong with that.</summary>
  public sealed class RenameItem
  {
    internal RenameItem(RenameRow row)
    {
      Row = row;
      NewName = row.Name;
    }

    public RenameRow Row { get; }

    public Guid Id => Row.Id;

    public string OriginalName => Row.Name;

    public string NewName { get; internal set; }

    /// <summary>The layer is in the scope and passes the include options.</summary>
    public bool InScope { get; internal set; }

    /// <summary>The person unchecked the row in the preview.</summary>
    public bool Excluded { get; internal set; }

    /// <summary>The search found something in the name (or the search is empty and a format applies).</summary>
    public bool Matched { get; internal set; }

    /// <summary>The layer would get a different name.</summary>
    public bool Changed => InScope && !Excluded && !string.Equals(NewName, OriginalName, StringComparison.Ordinal);

    public RenameFlag Flag { get; internal set; }

    /// <summary>Why the row is flagged, for the preview and the command line.</summary>
    public string Reason { get; internal set; } = string.Empty;

    public bool HasChildren { get; internal set; }
  }

  /// <summary>The result of planning a rename: every layer as a preview row.</summary>
  public sealed class RenamePlan
  {
    internal RenamePlan(List<RenameItem> items, string error)
    {
      Items = items;
      Error = error ?? string.Empty;
    }

    /// <summary>Every layer, in the Layers panel's order.</summary>
    public IReadOnlyList<RenameItem> Items { get; }

    /// <summary>Set when the search is not a valid regular expression; nothing is renamed.</summary>
    public string Error { get; }

    /// <summary>Layers that would be renamed (changed and not excluded), flagged or not.</summary>
    public IEnumerable<RenameItem> Renames => Items.Where(i => i.Changed);

    public IEnumerable<RenameItem> Flagged => Items.Where(i => i.Changed && i.Flag != RenameFlag.None);

    /// <summary>Something would be renamed and nothing that would be renamed is flagged.</summary>
    public bool CanApply => Error.Length == 0 && Renames.Any() && !Flagged.Any();

    public RenameItem Find(Guid id) => Items.FirstOrDefault(i => i.Id == id);
  }

  /// <summary>
  /// Plans PowerRename for layers. Pure: rows, options, a clock, a random source and the
  /// validity check come in, a preview comes out. Rhino is not touched.
  /// </summary>
  public sealed class RenameEngine
  {
    readonly Func<string, bool> isValidName;
    readonly StringComparer siblingComparer;

    /// <param name="isValidName">Rhino's own name check, so this class needs no RhinoCommon.</param>
    /// <param name="siblingComparer">How Rhino compares sibling names; Rhino 8 ignores case.</param>
    public RenameEngine(Func<string, bool> isValidName, StringComparer siblingComparer = null)
    {
      this.isValidName = isValidName ?? (name => !string.IsNullOrWhiteSpace(name));
      this.siblingComparer = siblingComparer ?? StringComparer.OrdinalIgnoreCase;
    }

    public StringComparer SiblingComparer => siblingComparer;

    /// <summary>The preview for these rows. selectedIds is the Layers panel selection, which may be empty.</summary>
    public RenamePlan Plan(
      IReadOnlyList<RenameRow> rows,
      ICollection<Guid> selectedIds,
      RenameOptions options,
      ICollection<Guid> excludedIds,
      IClock clock,
      IRandomSource random)
    {
      options = options ?? new RenameOptions();
      var items = rows.Select(r => new RenameItem(r)).ToList();
      var byId = items.ToDictionary(i => i.Id);
      var parentsWithChildren = new HashSet<Guid>(rows.Where(r => r.ParentId != Guid.Empty).Select(r => r.ParentId));
      foreach (var item in items)
        item.HasChildren = parentsWithChildren.Contains(item.Id);

      MarkScope(items, byId, selectedIds, options);
      if (excludedIds != null)
        foreach (var item in items)
          item.Excluded = excludedIds.Contains(item.Id);

      Regex search;
      string error = null;
      bool hasSearch = !string.IsNullOrEmpty(options.Search);
      try
      {
        search = hasSearch ? BuildRegex(options) : null;
      }
      catch (ArgumentException ex)
      {
        search = null;
        error = "The regular expression is not valid: " + ex.Message;
      }

      if (error == null)
      {
        var template = ReplaceTemplate.Parse(options.Replace, options.UseRegex, options.Enumerate, options.RandomStrings);
        var now = (clock ?? SystemClock.Instance).Now;
        int index = 0;
        foreach (var item in items)
        {
          if (!item.InScope || item.Excluded)
            continue;
          string name = item.OriginalName;
          if (search != null)
          {
            if (!search.IsMatch(name))
              continue;
            var context = new TemplateItem
            {
              Index = index,
              Now = now,
              Random = random,
              Parent = item.Row.ParentId != Guid.Empty && byId.TryGetValue(item.Row.ParentId, out var parent) ? parent.OriginalName : string.Empty,
              Depth = item.Row.Depth,
              Objects = item.Row.ObjectCount,
              Color = item.Row.ColorHex,
              Linetype = item.Row.Linetype,
            };
            var resolved = template.ResolveFor(context);
            name = search.Replace(name, m => ReplaceTemplate.ExpandMatch(resolved, m), options.MatchAll ? -1 : 1);
            index++;
          }
          else if (options.Format == TextFormat.None)
          {
            continue;
          }
          item.Matched = true;
          item.NewName = TextFormatting.Apply(name, options.Format);
        }
      }

      var plan = new RenamePlan(items, error);
      Flag(plan, items);
      return plan;
    }

    /// <summary>
    /// For the scripted command: leaves out every flagged row, plans again (a row left out
    /// keeps its name, which can clear or cause other flags), and repeats until nothing that
    /// would be renamed is flagged. Returns the final plan and the rows left out, with reasons.
    /// </summary>
    public RenamePlan PlanSkippingFlagged(
      IReadOnlyList<RenameRow> rows,
      ICollection<Guid> selectedIds,
      RenameOptions options,
      IClock clock,
      IRandomSource random,
      out IReadOnlyList<RenameItem> skipped)
    {
      var excluded = new HashSet<Guid>();
      var skippedItems = new List<RenameItem>();
      var fixedClock = new FixedClock((clock ?? SystemClock.Instance).Now);
      while (true)
      {
        var plan = Plan(rows, selectedIds, options, excluded, fixedClock, random);
        var flagged = plan.Flagged.ToList();
        if (flagged.Count == 0 || plan.Error.Length > 0)
        {
          skipped = skippedItems;
          return plan;
        }
        foreach (var item in flagged)
        {
          excluded.Add(item.Id);
          skippedItems.Add(item);
        }
      }
    }

    static Regex BuildRegex(RenameOptions options)
    {
      var pattern = options.UseRegex ? options.Search : Regex.Escape(options.Search);
      var flags = RegexOptions.CultureInvariant;
      if (!options.CaseSensitive)
        flags |= RegexOptions.IgnoreCase;
      return new Regex(pattern, flags, TimeSpan.FromSeconds(1));
    }

    static void MarkScope(List<RenameItem> items, Dictionary<Guid, RenameItem> byId, ICollection<Guid> selectedIds, RenameOptions options)
    {
      var selected = selectedIds == null ? new HashSet<Guid>() : new HashSet<Guid>(selectedIds.Where(byId.ContainsKey));
      bool all = options.Scope == RenameScope.All || selected.Count == 0;

      if (!all && options.IncludeSublayers)
      {
        var children = items.Where(i => i.Row.ParentId != Guid.Empty).ToLookup(i => i.Row.ParentId);
        var stack = new Stack<Guid>(selected);
        while (stack.Count > 0)
        {
          foreach (var child in children[stack.Pop()])
            if (selected.Add(child.Id))
              stack.Push(child.Id);
        }
      }

      foreach (var item in items)
      {
        bool inSelection = all || selected.Contains(item.Id);
        bool kindIncluded = item.HasChildren ? options.IncludeParents : options.IncludeChildren;
        item.InScope = inSelection && kindIncluded;
      }
    }

    void Flag(RenamePlan plan, List<RenameItem> items)
    {
      foreach (var item in items)
      {
        item.Flag = RenameFlag.None;
        item.Reason = string.Empty;
      }
      if (plan.Error.Length > 0)
        return;

      foreach (var item in items.Where(i => i.Changed))
      {
        if (string.IsNullOrWhiteSpace(item.NewName))
        {
          item.Flag = RenameFlag.Empty;
          item.Reason = "The new name is empty.";
        }
        else if (!isValidName(item.NewName))
        {
          item.Flag = RenameFlag.Invalid;
          item.Reason = "\"" + item.NewName + "\" is not a valid layer name.";
        }
      }

      // Duplicates among siblings, counting every sibling, renamed or not.
      foreach (var group in items.GroupBy(i => i.Row.ParentId))
      {
        var finals = group.Select(i => (Item: i, Name: i.Changed ? i.NewName : i.OriginalName)).ToList();
        var counts = finals.GroupBy(f => f.Name, siblingComparer).ToDictionary(g => g.Key, g => g.Count(), siblingComparer);
        foreach (var (item, name) in finals)
        {
          if (!item.Changed || item.Flag != RenameFlag.None)
            continue;
          if (counts.TryGetValue(name, out var count) && count > 1)
          {
            item.Flag = RenameFlag.Duplicate;
            item.Reason = "Another layer at the same level would also be named \"" + name + "\".";
          }
        }
      }
    }

    sealed class FixedClock : IClock
    {
      public FixedClock(DateTime now) { Now = now; }

      public DateTime Now { get; }
    }
  }
}
