using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Display;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;
using DrawingColor = System.Drawing.Color;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Layer Color Double-Click: a double-click on a layer's color or print color swatch in the
  /// Layers panel opens Rhino's color picker, and the color goes to that layer, or to every
  /// selected layer when it is one of them, in one undo step.
  /// </summary>
  /// <remarks>
  /// Rhino 8.37 opens its own picker when a single click on the swatch is released. The
  /// picker is modal, so the second click of a double-click then lands on it and never
  /// reaches the grid, and this module does nothing. It acts only on a double-click that
  /// reaches the grid, which happens when Rhino's click did not open a picker (the first
  /// release after a column was resized, or a Rhino build without that click). The picker
  /// opens inside the double-click itself, so the release that follows goes to the picker
  /// and Rhino's own click handler does not open a second one.
  /// </remarks>
  public sealed class LayerColorDoubleClickModule : PowerToysModule
  {
    public const string UndoName = "Power Toys: layer color";

    readonly LayerPanelHook hook = new LayerPanelHook();
    ModuleContext context;
    EventHandler<ShowPanelEventArgs> onPanelShown;
    EventHandler<PanelEventArgs> onPanelClosed;
    EventHandler<SwatchDoubleClickEventArgs> onSwatch;
    bool on;

    public override string Id => ModuleIds.LayerColorDoubleClick;

    public override string Name => "Layer Color Double-Click";

    public override string Description =>
      "Double-click a layer's color or print color swatch in the Layers panel to pick a new color. " +
      "When the layer is one of several selected layers, every selected layer gets the color, in " +
      "one undo step. Rhino 8 opens its own color picker from a single click on the swatch; when " +
      "that picker opens, the double-click goes to it and this module stays out of the way.";

    public override ModuleTier Tier => ModuleTier.Experimental;

    public override bool DefaultEnabled => false;

    /// <summary>The hook into the Layers panel; for the test suites.</summary>
    public LayerPanelHook Hook => hook;

    /// <summary>Layers whose color this module changed; for the test suites.</summary>
    public int AppliedCount { get; private set; }

    /// <summary>Swatch double-clicks the module answered; for the test suites.</summary>
    public int SwatchCount { get; private set; }

    /// <summary>
    /// Finds the panel's parts; the test suites replace it to stand for a panel that was
    /// never shown. Null means <see cref="LayerPanelHook.Find"/>.
    /// </summary>
    public Func<RhinoDoc, LayerPanelParts> FindParts { get; set; }

    /// <summary>
    /// Picks the new color from the current one, or returns null when the person cancels.
    /// Null means Rhino's color dialog; the test suites set it so no dialog opens.
    /// </summary>
    public Func<DrawingColor, LayerSwatch, DrawingColor?> PickColor { get; set; }

    LayerPanelParts Parts(RhinoDoc doc) => (FindParts ?? LayerPanelHook.Find)(doc);

    public override SelfCheck Check()
    {
      var parts = Parts(RhinoDoc.ActiveDoc);
      if (parts.Panel == null)
        return SelfCheck.NotYet(ModuleStatus.WaitingForLayersPanel);
      if (!parts.Complete)
        return SelfCheck.Fail("Could not find " + parts.Missing + ".");
      var store = parts.Grid.DataStore;
      if (store != null && store.Count > 0 && LayerPanelHook.LayerIdOf(store[0]) == Guid.Empty)
        return SelfCheck.Fail("The rows of the layer grid do not carry a layer id.");
      return SelfCheck.Pass;
    }

    protected internal override void OnRegistered(ModuleContext moduleContext)
    {
      context = moduleContext;
      // Watched whether the module is on or not: a module waiting for the panel checks
      // again when it is shown, and a module that is on attaches to it again.
      onPanelShown = OnPanelShown;
      onPanelClosed = OnPanelClosed;
      Panels.Show += onPanelShown;
      Panels.Closed += onPanelClosed;
    }

    protected internal override void Enable(ModuleContext moduleContext)
    {
      context = moduleContext;
      onSwatch = moduleContext.Wrap<SwatchDoubleClickEventArgs>(OnSwatchDoubleClick);
      hook.SwatchDoubleClick += onSwatch;
      on = true;
      Attach();
    }

    protected internal override void Disable()
    {
      on = false;
      if (onSwatch != null)
        hook.SwatchDoubleClick -= onSwatch;
      onSwatch = null;
      hook.Detach();
    }

    /// <summary>Attaches to the panel's grid as it is now; false when it is not there.</summary>
    public bool Attach()
    {
      var parts = Parts(RhinoDoc.ActiveDoc);
      if (!parts.Complete)
      {
        hook.Detach();
        return false;
      }
      hook.Attach(parts.Grid, handler => context.Wrap(handler));
      return true;
    }

    void OnPanelShown(object sender, ShowPanelEventArgs e)
    {
      if (e == null || e.PanelId != PanelIds.Layers)
        return;
      // The panel builds its controls after the event; look on the next Idle.
      RhinoPowerToysPlugin.Instance?.Idle?.Enqueue(LayersPanelShown);
    }

    void OnPanelClosed(object sender, PanelEventArgs e)
    {
      if (e == null || e.PanelId != PanelIds.Layers || !on)
        return;
      try
      {
        hook.Detach();
      }
      catch (Exception ex)
      {
        context?.Log.Info(Name + " could not let go of the Layers panel: " + ModuleHost.Describe(ex));
      }
    }

    /// <summary>
    /// The Layers panel was shown (opened, docked again, floated): a module waiting for it
    /// checks again, and a module that is on attaches to the grid, which may be new.
    /// </summary>
    public void LayersPanelShown()
    {
      if (context == null)
        return;
      if (on)
        context.Wrap(() => Attach())();
      else
        context.RequestRecheck();
    }

    /// <summary>Answers a double-click on a swatch: picks the color and applies it.</summary>
    public void OnSwatchDoubleClick(object sender, SwatchDoubleClickEventArgs e)
    {
      var doc = RhinoDoc.ActiveDoc;
      var layer = doc?.Layers.FindId(e.LayerId);
      if (layer == null)
        return;
      SwatchCount++;
      var targets = Targets(e.LayerId);
      var current = e.Swatch == LayerSwatch.Color ? layer.Color : layer.PlotColor;
      var picked = (PickColor ?? ShowDialog)(current, e.Swatch);
      if (picked.HasValue)
        Apply(doc, targets, picked.Value, e.Swatch);
    }

    /// <summary>
    /// The layers a double-click on this layer's swatch colors: every selected row when the
    /// layer is one of them, otherwise the layer alone.
    /// </summary>
    public List<Guid> Targets(Guid clicked)
    {
      var selected = new List<Guid>();
      var grid = hook.AttachedGrid;
      if (grid != null)
      {
        foreach (var item in grid.SelectedItems)
        {
          var id = LayerPanelHook.LayerIdOf(item);
          if (id != Guid.Empty && !selected.Contains(id))
            selected.Add(id);
        }
      }
      return selected.Contains(clicked) ? selected : new List<Guid> { clicked };
    }

    static DrawingColor? ShowDialog(DrawingColor current, LayerSwatch swatch)
    {
      var color = new Color4f(current);
      if (!Dialogs.ShowColorDialog(ref color, false))
        return null;
      return color.AsSystemColor();
    }

    /// <summary>
    /// Gives every layer the color (or print color) in one undo record, and returns how many
    /// layers changed. Layers that already have it are left alone.
    /// </summary>
    public int Apply(RhinoDoc doc, IEnumerable<Guid> layerIds, DrawingColor color, LayerSwatch swatch)
    {
      if (doc == null || layerIds == null)
        return 0;
      var layers = layerIds.Distinct()
        .Select(id => doc.Layers.FindId(id))
        .Where(l => l != null && !l.IsDeleted)
        .Where(l => (swatch == LayerSwatch.Color ? l.Color : l.PlotColor).ToArgb() != color.ToArgb())
        .ToList();
      if (layers.Count == 0)
        return 0;
      using (UndoScope.Begin(doc, UndoName))
      {
        // In Rhino 8 a document layer changes as soon as a property is set.
        foreach (var layer in layers)
        {
          if (swatch == LayerSwatch.Color)
            layer.Color = color;
          else
            layer.PlotColor = color;
        }
      }
      AppliedCount += layers.Count;
      doc.Views.Redraw();
      return layers.Count;
    }
  }
}
