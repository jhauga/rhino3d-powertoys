using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using RhinoPowerToys.Core.Rename;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>What applying a rename did.</summary>
  public sealed class RenameApplyResult
  {
    public int Renamed { get; internal set; }

    /// <summary>Layers whose new name did not take, with the name they kept.</summary>
    public List<(string Kept, string Wanted)> Failed { get; } = new List<(string, string)>();
  }

  /// <summary>Reads layers into the rename engine and writes its plan back to the document.</summary>
  public static class LayerRename
  {
    public const string UndoName = "Power Toys: rename layers";

    /// <summary>
    /// Rhino's own name check, plus "::", which Rhino accepts in a component name but which
    /// is the layer path separator.
    /// </summary>
    public static bool IsValidLayerName(string name)
      => !string.IsNullOrEmpty(name) && ModelComponent.IsValidComponentName(name) && !name.Contains("::");

    /// <summary>Sibling names in Rhino 8 are unique ignoring case.</summary>
    public static RenameEngine NewEngine() => new RenameEngine(IsValidLayerName, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Every layer that can be renamed, in the Layers panel's order: depth first, siblings
    /// by sort index. Reference layers (worksessions, linked blocks) are left out.
    /// </summary>
    public static List<RenameRow> Rows(RhinoDoc doc)
    {
      var layers = doc.Layers.Where(l => l != null && !l.IsDeleted && !l.IsReference).ToList();
      var counts = new Dictionary<int, int>();
      var settings = new ObjectEnumeratorSettings
      {
        HiddenObjects = true,
        LockedObjects = true,
        DeletedObjects = false,
        IncludeLights = true,
        IncludeGrips = false,
        ReferenceObjects = false,
      };
      foreach (var obj in doc.Objects.GetObjectList(settings))
      {
        int index = obj.Attributes.LayerIndex;
        counts.TryGetValue(index, out var n);
        counts[index] = n + 1;
      }

      var byParent = layers.ToLookup(l => l.ParentLayerId);
      var rows = new List<RenameRow>(layers.Count);

      void Walk(Guid parentId, int depth)
      {
        foreach (var layer in byParent[parentId].OrderBy(l => l.SortIndex).ThenBy(l => l.Index))
        {
          counts.TryGetValue(layer.Index, out var objects);
          var c = layer.Color;
          rows.Add(new RenameRow(layer.Id, layer.ParentLayerId, layer.Name, depth, objects,
            "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"), LinetypeName(doc, layer)));
          Walk(layer.Id, depth + 1);
        }
      }

      Walk(Guid.Empty, 0);
      return rows;
    }

    static string LinetypeName(RhinoDoc doc, Layer layer)
    {
      int index = layer.LinetypeIndex;
      if (index < 0 || index >= doc.Linetypes.Count)
        return "Continuous";
      var linetype = doc.Linetypes[index];
      return linetype == null || linetype.IsDeleted ? "Continuous" : linetype.Name;
    }

    /// <summary>The layers selected in the Layers panel; empty when none are, or the panel is not there.</summary>
    public static List<Guid> SelectedIds(RhinoDoc doc)
    {
      var ids = new List<Guid>();
      if (doc.Layers.GetSelected(out var indices) && indices != null)
      {
        foreach (int index in indices)
          if (index >= 0 && index < doc.Layers.Count)
            ids.Add(doc.Layers[index].Id);
      }
      return ids;
    }

    /// <summary>
    /// Renames every layer the plan changes and does not flag, in an order with no sibling
    /// clash partway through, inside whatever undo record is open (a command's, or an
    /// <see cref="UndoScope"/>). Rhino ignores, without saying so, a name a sibling still
    /// has, so every name is read back.
    /// </summary>
    /// <remarks>
    /// Rhino keeps one undo state per layer per record, the state before that layer's last
    /// change. A swap renames one layer twice (to a temporary name, then to its final
    /// name), so Rhino's own undo would leave the temporary name. So Rhino's recording is
    /// paused while the names change, and one custom undo event puts every name back, and
    /// forward again on redo.
    /// </remarks>
    public static RenameApplyResult Apply(RhinoDoc doc, RenamePlan plan, StringComparer comparer)
    {
      var result = new RenameApplyResult();
      if (plan == null || plan.Error.Length > 0)
        return result;
      var changes = plan.Items
        .Where(i => i.Changed && i.Flag == RenameFlag.None)
        .Select(i => new NameChange(i.Id, i.Row.ParentId, i.OriginalName, i.NewName))
        .ToList();
      var done = Rename(doc, changes, comparer, result);
      if (done.Count > 0 && doc.UndoRecordingIsActive)
        doc.AddCustomUndoEvent(UndoName, OnUndoRename, new RenameUndo(done, comparer));
      if (result.Renamed > 0)
        doc.Views.Redraw();
      return result;
    }

    /// <summary>Carries out the renames with Rhino's undo recording paused; returns what changed.</summary>
    static List<(Guid Id, string Before, string After)> Rename(RhinoDoc doc, IList<NameChange> changes, StringComparer comparer, RenameApplyResult result)
    {
      var done = new List<(Guid, string, string)>();
      if (changes.Count == 0)
        return done;
      var before = new Dictionary<Guid, string>();
      var current = new List<NameChange>();
      foreach (var change in changes)
      {
        var layer = doc.Layers.FindId(change.Id);
        if (layer == null || layer.IsDeleted)
          continue;
        before[change.Id] = layer.Name;
        current.Add(new NameChange(change.Id, layer.ParentLayerId, layer.Name, change.Target));
      }
      var siblings = doc.Layers
        .Where(l => l != null && !l.IsDeleted)
        .Select(l => new NameChange(l.Id, l.ParentLayerId, l.Name, l.Name))
        .ToList();
      var steps = SwapPlanner.Plan(current, siblings, comparer);

      bool recording = doc.UndoRecordingEnabled;
      doc.UndoRecordingEnabled = false;
      try
      {
        foreach (var step in steps)
        {
          var layer = doc.Layers.FindId(step.Id);
          if (layer != null && !layer.IsDeleted)
            layer.Name = step.Name;
        }
      }
      finally
      {
        doc.UndoRecordingEnabled = recording;
      }

      foreach (var change in current)
      {
        var layer = doc.Layers.FindId(change.Id);
        if (layer == null)
          continue;
        if (string.Equals(layer.Name, change.Target, StringComparison.Ordinal))
          result.Renamed++;
        else
          result.Failed.Add((layer.Name, change.Target));
        if (!string.Equals(layer.Name, before[change.Id], StringComparison.Ordinal))
          done.Add((change.Id, before[change.Id], layer.Name));
      }
      return done;
    }

    sealed class RenameUndo
    {
      public RenameUndo(List<(Guid Id, string Before, string After)> items, StringComparer comparer)
      {
        Items = items;
        Comparer = comparer ?? StringComparer.OrdinalIgnoreCase;
      }

      public List<(Guid Id, string Before, string After)> Items { get; }

      public StringComparer Comparer { get; }

      public RenameUndo Reversed() => new RenameUndo(Items.Select(i => (i.Id, i.After, i.Before)).ToList(), Comparer);
    }

    /// <summary>Undo puts the earlier names back; it adds itself again, reversed, for redo.</summary>
    static void OnUndoRename(object sender, Rhino.Commands.CustomUndoEventArgs e)
    {
      if (!(e.Tag is RenameUndo undo) || e.Document == null)
        return;
      var doc = e.Document;
      var changes = undo.Items.Select(i => new NameChange(i.Id, Guid.Empty, string.Empty, i.Before)).ToList();
      Rename(doc, changes, undo.Comparer, new RenameApplyResult());
      doc.AddCustomUndoEvent(e.ActionDescription, OnUndoRename, undo.Reversed());
      doc.Views.Redraw();
    }
  }
}
