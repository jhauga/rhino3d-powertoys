using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Layers;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Views;
using RhinoCommand = Rhino.Commands.Command;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Preserve Parent Layer Color: a new sublayer takes its parent's color, as it did before
  /// Rhino 8. The layer table is never touched inside the event that reports the new layer:
  /// the layer is queued, and on the next Idle the queue is applied in one undo record of its
  /// own. Layers that arrive from a file (Open, Import, Insert, Paste, a worksession), layers
  /// brought back by Undo or Redo, reference layers, and layers that came with a color of
  /// their own keep their colors.
  /// </summary>
  public sealed class ParentLayerColorModule : PowerToysModule, IModuleSettingsUI
  {
    public const string CopyPrintColorKey = "CopyPrintColor";
    public const string OverrideRandomColorsKey = "OverrideRandomColors";
    public const string UndoName = "Power Toys: parent layer color";

    /// <summary>
    /// Commands that bring layers in as they are. Open, Import, Insert and Paste are also
    /// covered by the open-document events (Paste opens a temporary file); the names here
    /// cover the rest and the moments around those events.
    /// </summary>
    public static readonly string[] SkippedCommands =
    {
      "Open", "New", "Import", "Insert", "Paste", "Worksession", "Undo", "Redo",
      "ImportLayout", "BlockManager", "DupLayer", "LayerStateManager",
    };

    static ParentLayerColorModule running;
    static readonly HashSet<Guid> handled = new HashSet<Guid>();

    readonly CommandSkipTracker commands = new CommandSkipTracker(SkippedCommands);
    readonly Dictionary<uint, int> openDepth = new Dictionary<uint, int>();
    readonly List<(uint Doc, Guid Layer)> queue = new List<(uint, Guid)>();
    ModuleContext context;
    bool drainScheduled;
    EventHandler<LayerTableEventArgs> onLayer;
    EventHandler<DocumentOpenEventArgs> onBeginOpen;
    EventHandler<DocumentOpenEventArgs> onEndOpen;
    EventHandler<CommandEventArgs> onBeginCommand;
    EventHandler<CommandEventArgs> onEndCommand;

    public override string Id => ModuleIds.ParentLayerColor;

    public override string Name => "Preserve Parent Layer Color";

    public override string Description =>
      "A new sublayer takes its parent's color, as it did before Rhino 8. Layers that come " +
      "from a file (Open, Import, Insert, Paste, a worksession) keep their own colors, and so " +
      "does a sublayer Rhino gave a random color, unless Override random colors is on.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    /// <summary>Also copy the parent's print color.</summary>
    public bool CopyPrintColor => context?.Settings.GetBool(CopyPrintColorKey, false) ?? false;

    /// <summary>Give the parent's color to a new sublayer that came with a color of its own.</summary>
    public bool OverrideRandomColors => context?.Settings.GetBool(OverrideRandomColorsKey, false) ?? false;

    /// <summary>Layers recolored since Rhino started; for the test suites.</summary>
    public int AppliedCount { get; private set; }

    /// <summary>New sublayers waiting for the next Idle; for the test suites.</summary>
    public int Pending => queue.Count;

    /// <summary>
    /// Gives the listed layers their parents' colors now, inside whatever undo record is
    /// open, by the same rule and settings as the module. For other modules that build
    /// layers in a command of their own (Advanced Paste), so the new layers undo in one
    /// step with everything else. The layers are marked handled so the Idle pass leaves them
    /// alone. Does nothing, and returns 0, while the module is off.
    /// </summary>
    public static int ApplyParentColor(RhinoDoc doc, IEnumerable<Guid> layerIds)
    {
      var module = running;
      if (module == null || doc == null || layerIds == null)
        return 0;
      var ids = layerIds.ToList();
      foreach (var id in ids)
        handled.Add(id);
      return module.Apply(doc, ids, skipHandled: false);
    }

    protected internal override void OnRegistered(ModuleContext moduleContext)
    {
      context = moduleContext;
    }

    protected internal override void Enable(ModuleContext moduleContext)
    {
      context = moduleContext;
      commands.Clear();
      openDepth.Clear();
      queue.Clear();
      drainScheduled = false;

      onLayer = moduleContext.Wrap<LayerTableEventArgs>(OnLayerTableEvent);
      onBeginOpen = moduleContext.Wrap<DocumentOpenEventArgs>(OnBeginOpenDocument);
      onEndOpen = moduleContext.Wrap<DocumentOpenEventArgs>(OnEndOpenDocument);
      onBeginCommand = moduleContext.Wrap<CommandEventArgs>(OnBeginCommand);
      onEndCommand = moduleContext.Wrap<CommandEventArgs>(OnEndCommand);

      RhinoDoc.LayerTableEvent += onLayer;
      RhinoDoc.BeginOpenDocument += onBeginOpen;
      RhinoDoc.EndOpenDocument += onEndOpen;
      RhinoCommand.BeginCommand += onBeginCommand;
      RhinoCommand.EndCommand += onEndCommand;
      running = this;
    }

    protected internal override void Disable()
    {
      if (onLayer != null)
        RhinoDoc.LayerTableEvent -= onLayer;
      if (onBeginOpen != null)
        RhinoDoc.BeginOpenDocument -= onBeginOpen;
      if (onEndOpen != null)
        RhinoDoc.EndOpenDocument -= onEndOpen;
      if (onBeginCommand != null)
        RhinoCommand.BeginCommand -= onBeginCommand;
      if (onEndCommand != null)
        RhinoCommand.EndCommand -= onEndCommand;
      onLayer = null;
      onBeginOpen = onEndOpen = null;
      onBeginCommand = onEndCommand = null;
      queue.Clear();
      commands.Clear();
      openDepth.Clear();
      drainScheduled = false;
      if (ReferenceEquals(running, this))
        running = null;
    }

    void OnBeginCommand(object sender, CommandEventArgs e) => commands.Begin(e.CommandId, e.CommandEnglishName);

    void OnEndCommand(object sender, CommandEventArgs e) => commands.End(e.CommandId, e.CommandEnglishName);

    void OnBeginOpenDocument(object sender, DocumentOpenEventArgs e)
    {
      openDepth.TryGetValue(e.DocumentSerialNumber, out var depth);
      openDepth[e.DocumentSerialNumber] = depth + 1;
    }

    void OnEndOpenDocument(object sender, DocumentOpenEventArgs e)
    {
      if (openDepth.TryGetValue(e.DocumentSerialNumber, out var depth))
      {
        if (depth <= 1)
          openDepth.Remove(e.DocumentSerialNumber);
        else
          openDepth[e.DocumentSerialNumber] = depth - 1;
      }
    }

    void OnLayerTableEvent(object sender, LayerTableEventArgs e)
    {
      if (e.EventType != LayerTableEventType.Added)
        return;
      var doc = e.Document;
      if (doc == null || commands.Active || doc.UndoActive || doc.RedoActive)
        return;
      if (openDepth.TryGetValue(doc.RuntimeSerialNumber, out var depth) && depth > 0)
        return;
      var layer = e.NewState ?? (e.LayerIndex >= 0 && e.LayerIndex < doc.Layers.Count ? doc.Layers[e.LayerIndex] : null);
      if (layer == null || layer.ParentLayerId == Guid.Empty || layer.IsReference)
        return;

      // Never change the layer table inside its own event: queue it for the next Idle.
      queue.Add((doc.RuntimeSerialNumber, layer.Id));
      ScheduleDrain();
    }

    void ScheduleDrain()
    {
      if (drainScheduled || context == null)
        return;
      var idle = RhinoPowerToysPlugin.Instance?.Idle;
      if (idle == null)
        return;
      drainScheduled = true;
      idle.Enqueue(context.Wrap(Drain));
    }

    void Drain()
    {
      drainScheduled = false;
      if (queue.Count == 0)
        return;
      var batch = queue.ToList();
      queue.Clear();
      foreach (var group in batch.GroupBy(item => item.Doc))
      {
        var doc = RhinoDoc.FromRuntimeSerialNumber(group.Key);
        if (doc != null)
          Apply(doc, group.Select(item => item.Layer), skipHandled: true);
      }
    }

    /// <summary>
    /// Applies the rule to the layers, parents before children. Decides every change first
    /// and opens an undo record only when something changes, so no empty step is left.
    /// </summary>
    int Apply(RhinoDoc doc, IEnumerable<Guid> layerIds, bool skipHandled)
    {
      var layers = new List<Layer>();
      foreach (var id in layerIds.Distinct())
      {
        if (skipHandled && handled.Remove(id))
          continue;
        var layer = doc.Layers.FindId(id);
        if (layer == null || layer.IsDeleted || layer.IsReference || layer.ParentLayerId == Guid.Empty)
          continue;
        layers.Add(layer);
      }
      if (layers.Count == 0)
        return 0;
      layers.Sort((a, b) => Depth(a).CompareTo(Depth(b)));

      var defaults = Layer.GetDefaultLayerProperties();
      bool copyPrint = CopyPrintColor;
      bool overrideOwn = OverrideRandomColors;
      // Colors a parent gets in this same pass, so a new child of a new parent follows it.
      var planned = new Dictionary<Guid, (int Color, int Print)>();
      var changes = new List<(Layer Layer, ParentColorResult Result)>();

      foreach (var layer in layers)
      {
        var parent = doc.Layers.FindId(layer.ParentLayerId);
        if (parent == null)
          continue;
        var parentColors = planned.TryGetValue(parent.Id, out var p) ? p : (parent.Color.ToArgb(), parent.PlotColor.ToArgb());
        var result = ParentColorRule.Decide(
          layer.Color.ToArgb(), layer.PlotColor.ToArgb(),
          defaults.Color.ToArgb(), defaults.PlotColor.ToArgb(),
          parentColors.Item1, parentColors.Item2,
          copyPrint, overrideOwn);
        if (!result.Changes)
          continue;
        changes.Add((layer, result));
        planned[layer.Id] = (
          result.ChangeColor ? result.Color : layer.Color.ToArgb(),
          result.ChangePrintColor ? result.PrintColor : layer.PlotColor.ToArgb());
      }
      if (changes.Count == 0)
        return 0;

      int changed = 0;
      using (UndoScope.Begin(doc, UndoName))
      {
        foreach (var (layer, result) in changes)
        {
          // In Rhino 8 a document layer changes as soon as a property is set.
          if (result.ChangeColor)
            layer.Color = System.Drawing.Color.FromArgb(result.Color);
          if (result.ChangePrintColor)
            layer.PlotColor = System.Drawing.Color.FromArgb(result.PrintColor);
          changed++;
        }
      }
      AppliedCount += changed;
      if (changed > 0)
        doc.Views.Redraw();
      return changed;
    }

    static int Depth(Layer layer)
    {
      var path = layer.FullPath ?? string.Empty;
      int depth = 0;
      for (int i = path.IndexOf("::", StringComparison.Ordinal); i >= 0; i = path.IndexOf("::", i + 2, StringComparison.Ordinal))
        depth++;
      return depth;
    }

    public Control CreateSettingsControl()
    {
      var print = new CheckBox { Text = "Also copy the print color", Checked = CopyPrintColor };
      print.CheckedChanged += (sender, e) => context?.Settings.UpdateBool(CopyPrintColorKey, print.Checked == true);
      var random = new CheckBox { Text = "Override random colors", Checked = OverrideRandomColors };
      random.CheckedChanged += (sender, e) => context?.Settings.UpdateBool(OverrideRandomColorsKey, random.Checked == true);
      return new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = 8,
        Items =
        {
          print,
          random,
          new Label
          {
            Text = "Rhino 8 gives some new sublayers a random color. With Override random colors on, those take the parent's color too.",
            Wrap = WrapMode.Word,
          },
        },
      };
    }

    public IEnumerable<ModuleAction> GetActions() => Enumerable.Empty<ModuleAction>();
  }
}
