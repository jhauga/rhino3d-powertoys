using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>The swatch a double-click landed on.</summary>
  public enum LayerSwatch
  {
    Color,
    PrintColor,
  }

  /// <summary>A double-click on a color swatch in the Layers panel.</summary>
  public sealed class SwatchDoubleClickEventArgs : EventArgs
  {
    public SwatchDoubleClickEventArgs(Guid layerId, LayerSwatch swatch)
    {
      LayerId = layerId;
      Swatch = swatch;
    }

    public Guid LayerId { get; }

    public LayerSwatch Swatch { get; }
  }

  /// <summary>What a look into the Layers panel found.</summary>
  public sealed class LayerPanelParts
  {
    /// <summary>The panel's control; null while the panel has never been shown.</summary>
    public Control Panel { get; internal set; }

    /// <summary>The layer grid inside the panel.</summary>
    public TreeGridView Grid { get; internal set; }

    public GridColumn ColorColumn { get; internal set; }

    public GridColumn PrintColorColumn { get; internal set; }

    /// <summary>What could not be found, or empty when every part was.</summary>
    public string Missing { get; internal set; } = string.Empty;

    public bool Complete => Panel != null && string.IsNullOrEmpty(Missing);
  }

  /// <summary>
  /// Every reach into Rhino's own Layers panel lives here. The panel is Rhino's Eto control
  /// <c>Rhino.UI.DialogPanels.LayersPanel</c>; its layer grid is a <see cref="TreeGridView"/>
  /// whose columns carry ids "0" to "14" (Rhino 8.37): "4" is the color swatch and "7" the
  /// print color swatch, both drawn by Rhino's <c>LayerColorCell</c>. None of this is public
  /// API, so every lookup checks what it found and says what is missing.
  /// </summary>
  public sealed class LayerPanelHook
  {
    public const string GridTypeName = "LayerTreeGridView";
    public const string ColorCellTypeName = "LayerColorCell";
    public const string ColorColumnId = "4";
    public const string PrintColorColumnId = "7";

    TreeGridView grid;
    EventHandler<MouseEventArgs> onDoubleClick;

    /// <summary>Raised for a double-click on a color or print color swatch of a layer row.</summary>
    public event EventHandler<SwatchDoubleClickEventArgs> SwatchDoubleClick;

    /// <summary>The grid the hook is attached to, or null.</summary>
    public TreeGridView AttachedGrid => grid;

    public bool IsAttached => grid != null;

    /// <summary>Times the hook attached to a grid; for the test suites.</summary>
    public int AttachCount { get; private set; }

    /// <summary>Double-clicks the hook saw on the grid, on any cell; for the test suites.</summary>
    public int DoubleClickCount { get; private set; }

    /// <summary>Times the hook let go of a grid; for the test suites.</summary>
    public int DetachCount { get; private set; }

    /// <summary>Looks into the Layers panel of the document and reports what it found.</summary>
    public static LayerPanelParts Find(RhinoDoc doc)
    {
      var parts = new LayerPanelParts();
      // GetPanel returns a panel only once it has been shown in this session.
      parts.Panel = Panels.GetPanel(PanelIds.Layers, doc ?? RhinoDoc.ActiveDoc) as Control;
      if (parts.Panel == null)
      {
        parts.Missing = "the Layers panel";
        return parts;
      }
      parts.Grid = Descendants(parts.Panel).OfType<TreeGridView>().FirstOrDefault(c => c.GetType().Name == GridTypeName);
      if (parts.Grid == null)
      {
        parts.Missing = "the layer grid (" + GridTypeName + ") in the Layers panel";
        return parts;
      }
      parts.ColorColumn = ColumnOf(parts.Grid, ColorColumnId);
      parts.PrintColorColumn = ColumnOf(parts.Grid, PrintColorColumnId);
      var missing = new List<string>();
      if (parts.ColorColumn == null)
        missing.Add("the color column");
      if (parts.PrintColorColumn == null)
        missing.Add("the print color column");
      parts.Missing = string.Join(" and ", missing);
      if (parts.Missing.Length > 0)
        parts.Missing += " of the layer grid";
      return parts;
    }

    static GridColumn ColumnOf(TreeGridView grid, string id) => grid.Columns.FirstOrDefault(c =>
      c.ID == id && c.DataCell != null && c.DataCell.GetType().Name == ColorCellTypeName);

    /// <summary>Every control below a container, depth first.</summary>
    public static IEnumerable<Control> Descendants(Control root)
    {
      var stack = new Stack<Control>();
      stack.Push(root);
      while (stack.Count > 0)
      {
        var control = stack.Pop();
        yield return control;
        if (control is Container container)
        {
          foreach (var child in container.VisualControls.Reverse())
            stack.Push(child);
        }
      }
    }

    /// <summary>
    /// Attaches to a grid, letting go of the previous one first. Returns whether the grid
    /// changed. The handler goes in front of nothing: Rhino's own double-click logic runs
    /// after it, as before.
    /// </summary>
    public bool Attach(TreeGridView target, Func<EventHandler<MouseEventArgs>, EventHandler<MouseEventArgs>> wrap)
    {
      if (target == null)
        throw new ArgumentNullException(nameof(target));
      if (ReferenceEquals(target, grid))
        return false;
      Detach();
      EventHandler<MouseEventArgs> handler = OnMouseDoubleClick;
      onDoubleClick = wrap != null ? wrap(handler) : handler;
      target.MouseDoubleClick += onDoubleClick;
      grid = target;
      AttachCount++;
      return true;
    }

    /// <summary>Lets go of the grid. Safe to call when not attached.</summary>
    public void Detach()
    {
      if (grid == null)
        return;
      try
      {
        grid.MouseDoubleClick -= onDoubleClick;
      }
      finally
      {
        grid = null;
        onDoubleClick = null;
        DetachCount++;
      }
    }

    void OnMouseDoubleClick(object sender, MouseEventArgs e)
    {
      DoubleClickCount++;
      if (e.Buttons != MouseButtons.Primary || !(sender is TreeGridView source))
        return;
      var hit = HitTest(source, e.Location);
      if (hit != null)
        SwatchDoubleClick?.Invoke(this, hit);
    }

    /// <summary>The layer and swatch under a point of the grid, or null.</summary>
    public static SwatchDoubleClickEventArgs HitTest(TreeGridView source, PointF location)
    {
      var cell = source.GetCellAt(location);
      if (cell == null || cell.Type != GridCellType.Data || cell.Column == null || cell.Item == null)
        return null;
      LayerSwatch swatch;
      if (cell.Column.ID == ColorColumnId)
        swatch = LayerSwatch.Color;
      else if (cell.Column.ID == PrintColorColumnId)
        swatch = LayerSwatch.PrintColor;
      else
        return null;
      var id = LayerIdOf(cell.Item);
      return id == Guid.Empty ? null : new SwatchDoubleClickEventArgs(id, swatch);
    }

    /// <summary>The layer id of a grid row (Rhino's <c>LayerItem.Id</c>), or empty.</summary>
    public static Guid LayerIdOf(object item)
    {
      if (item == null)
        return Guid.Empty;
      var property = item.GetType().GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
      return property?.GetValue(item) is Guid id ? id : Guid.Empty;
    }
  }
}
