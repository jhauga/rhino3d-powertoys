using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Run;
using RhinoCommand = Rhino.Commands.Command;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>Which keys were held with Enter.</summary>
  public enum RunModifier
  {
    None,
    Shift,
    Ctrl,
  }

  /// <summary>What Rhino Run can find in Rhino, and what Enter does with each kind.</summary>
  public static class RhinoRunActions
  {
    public const string LayerVisibilityUndo = "Power Toys: layer visibility";

    /// <summary>
    /// Every result Rhino Run searches: commands, aliases, layers, named views, named
    /// CPlanes, block definitions, display modes and Power Toys modules.
    /// </summary>
    public static List<RunItem> Collect(RhinoDoc doc, ModuleHost host)
    {
      var items = new List<RunItem>();
      foreach (var name in RhinoCommand.GetCommandNames(true, false).Distinct(StringComparer.OrdinalIgnoreCase))
        items.Add(new RunItem(RunKind.Command, name, "Command") { Tag = name });

      foreach (var name in Rhino.ApplicationSettings.CommandAliasList.GetNames())
        items.Add(new RunItem(RunKind.Alias, name, "Alias: " + Rhino.ApplicationSettings.CommandAliasList.GetMacro(name)) { Tag = name });

      if (doc != null)
      {
        foreach (var layer in doc.Layers.Where(l => l != null && !l.IsDeleted))
          items.Add(new RunItem(RunKind.Layer, layer.FullPath, "Layer", "Layer:" + layer.Id.ToString("D")) { Tag = layer.Id });

        for (int i = 0; i < doc.NamedViews.Count; i++)
        {
          var view = doc.NamedViews[i];
          if (view != null && !string.IsNullOrEmpty(view.Name))
            items.Add(new RunItem(RunKind.NamedView, view.Name, "Named view") { Tag = view.Name });
        }

        for (int i = 0; i < doc.NamedConstructionPlanes.Count; i++)
        {
          var plane = doc.NamedConstructionPlanes[i];
          if (plane != null && !string.IsNullOrEmpty(plane.Name))
            items.Add(new RunItem(RunKind.NamedCPlane, plane.Name, "Named CPlane") { Tag = plane.Name });
        }

        foreach (var block in doc.InstanceDefinitions.Where(d => d != null && !d.IsDeleted && !d.IsReference))
          items.Add(new RunItem(RunKind.Block, block.Name, "Block: insert") { Tag = block.Name });
      }

      foreach (var mode in DisplayModeDescription.GetDisplayModes())
        items.Add(new RunItem(RunKind.DisplayMode, mode.EnglishName, "Display mode", "DisplayMode:" + mode.Id.ToString("D")) { Tag = mode.Id });

      if (host != null)
      {
        foreach (var entry in host.Visible)
          items.Add(new RunItem(RunKind.Module, entry.Name, "Power Toys module: " + (entry.IsSwitchedOn ? "On" : "Off") + ". Enter turns it " + (entry.IsSwitchedOn ? "off" : "on"), "Module:" + entry.Id) { Tag = entry.Id });
      }
      return items;
    }

    /// <summary>The results for a query, best first, with a math result on top for "=" queries.</summary>
    public static IReadOnlyList<RunItem> Search(string query, IReadOnlyList<RunItem> items, UsageCounts usage, int max = 12)
    {
      var parsed = RunQuery.Parse(query);
      if (parsed.IsMath)
      {
        var result = MathExpression.Evaluate(parsed.Text);
        var title = result.Ok ? "= " + result.Text : result.Error;
        return new[] { new RunItem(RunKind.Math, title, result.Ok ? "Enter copies the result" : "Math", "Math") { Tag = result.Ok ? result.Text : null } };
      }
      if (parsed.Text.Length == 0)
        return new RunItem[0];
      var pool = parsed.Kinds == null ? items : items.Where(i => parsed.Kinds.Contains(i.Kind));
      return FuzzyRanker.Rank(parsed.Text, pool, usage, max).Select(m => m.Item).ToList();
    }

    /// <summary>
    /// Does what Enter does with a result. Commands, aliases and blocks are handed to the
    /// command line on the next Idle, after Rhino Run has finished, so Enter repeats the
    /// chosen command and not Rhino Run. Returns the line to print, or empty.
    /// </summary>
    public static string Execute(RhinoDoc doc, ModuleHost host, IdleQueue idle, RunItem item, RunModifier modifier)
    {
      if (item == null)
        return string.Empty;
      var viewport = doc?.Views.ActiveView?.ActiveViewport;
      switch (item.Kind)
      {
        case RunKind.Command:
          HandOff(idle, "_" + item.Tag);
          return "Running " + item.Title + ".";
        case RunKind.Alias:
          HandOff(idle, (string)item.Tag);
          return "Running the alias " + item.Title + ".";
        case RunKind.Block:
          // -Insert does not take a block name typed through SendKeystrokes (8.37 asks for
          // the name again), but does through RunScript, which then waits at the insertion
          // point for the person to pick it.
          RunScriptLater(idle, "_-Insert \"" + item.Tag + "\" _Block");
          return "Inserting the block " + item.Title + ": pick the insertion point.";
        case RunKind.Layer:
          return LayerAction(doc, (Guid)item.Tag, modifier);
        case RunKind.NamedView:
          {
            int index = doc.NamedViews.FindByName((string)item.Tag);
            if (index < 0 || viewport == null || !doc.NamedViews.Restore(index, viewport))
              return "Could not restore the named view " + item.Title + ".";
            doc.Views.Redraw();
            return "Restored the named view " + item.Title + " in " + viewport.Name + ".";
          }
        case RunKind.NamedCPlane:
          {
            int index = doc.NamedConstructionPlanes.Find((string)item.Tag);
            if (index < 0 || viewport == null)
              return "Could not set the named CPlane " + item.Title + ".";
            viewport.SetConstructionPlane(doc.NamedConstructionPlanes[index]);
            doc.Views.Redraw();
            return "Set the CPlane " + item.Title + " in " + viewport.Name + ".";
          }
        case RunKind.DisplayMode:
          {
            var mode = DisplayModeDescription.GetDisplayMode((Guid)item.Tag);
            if (mode == null || viewport == null)
              return "Could not set the display mode " + item.Title + ".";
            viewport.DisplayMode = mode;
            doc.Views.Redraw();
            return "Set " + viewport.Name + " to " + item.Title + ".";
          }
        case RunKind.Module:
          {
            var entry = host?.Find((string)item.Tag);
            if (entry == null)
              return string.Empty;
            host.SetEnabled(entry.Id, !entry.IsSwitchedOn);
            return entry.Name + ": " + ModuleStatus.Line(entry, host.RhinoBuild);
          }
        case RunKind.Math:
          {
            if (!(item.Tag is string text))
              return item.Title;
            new Eto.Forms.Clipboard().Text = text;
            return item.Title + " (copied)";
          }
        default:
          return string.Empty;
      }
    }

    static void RunScriptLater(IdleQueue idle, string macro)
    {
      if (idle == null)
        RhinoApp.RunScript(macro, true);
      else
        idle.Enqueue(() => RhinoApp.RunScript(macro, true));
    }

    static void HandOff(IdleQueue idle, string macro)
    {
      if (idle == null)
        RhinoApp.SendKeystrokes(macro, true);
      else
        idle.Enqueue(() => RhinoApp.SendKeystrokes(macro, true));
    }

    static string LayerAction(RhinoDoc doc, Guid id, RunModifier modifier)
    {
      var layer = doc.Layers.FindId(id);
      if (layer == null || layer.IsDeleted)
        return "The layer is gone.";
      switch (modifier)
      {
        case RunModifier.Shift:
          {
            doc.Objects.UnselectAll();
            int count = 0;
            foreach (var obj in doc.Objects.FindByLayer(layer) ?? new RhinoObject[0])
              if (obj.IsSelectable(true, false, false, true) && obj.Select(true) > 0)
                count++;
            doc.Views.Redraw();
            return "Selected " + count + (count == 1 ? " object" : " objects") + " on " + layer.FullPath + ".";
          }
        case RunModifier.Ctrl:
          {
            if (layer.Index == doc.Layers.CurrentLayerIndex && layer.IsVisible)
              return layer.FullPath + " is the current layer and stays visible.";
            bool show = !layer.IsVisible;
            using (UndoScope.Begin(doc, LayerVisibilityUndo))
              layer.IsVisible = show;
            doc.Views.Redraw();
            return layer.FullPath + (show ? " is shown." : " is hidden.");
          }
        default:
          if (!doc.Layers.SetCurrentLayerIndex(layer.Index, true))
            return "Could not make " + layer.FullPath + " current.";
          return layer.FullPath + " is the current layer.";
      }
    }
  }
}
