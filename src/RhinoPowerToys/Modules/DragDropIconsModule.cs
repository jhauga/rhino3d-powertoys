using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Modules
{
  /// <summary>A toolbar gesture of Rhino's own and what it does.</summary>
  public sealed class ToolbarGesture
  {
    public ToolbarGesture(string gesture, string effect)
    {
      Gesture = gesture;
      Effect = effect;
    }

    public string Gesture { get; }

    public string Effect { get; }

    /// <summary>"Gesture: effect", the line the module prints.</summary>
    public override string ToString() => Gesture + ": " + Effect;
  }

  /// <summary>
  /// Drag and Drop Panel Icons: Rhino 8 already moves, copies and removes toolbar buttons,
  /// the sidebar on the left included, with Shift and Ctrl drags. Nothing is hooked; the
  /// module explains the gestures on the dashboard and in a tip printed once.
  /// </summary>
  public sealed class DragDropIconsModule : PowerToysModule, IModuleSettingsUI
  {
    public const string TipKey = "TipShown.DragDropIcons";
    public const string Tip = "Shift+drag a toolbar button to move it, Ctrl+drag it to copy it, Shift+drag it off the toolbar to remove it. Shift+right-click edits it. This works in the sidebar on the left too.";

    /// <summary>Rhino's gestures, as Rhino 8's help describes them.</summary>
    public static IReadOnlyList<ToolbarGesture> Gestures { get; } = new[]
    {
      new ToolbarGesture("Shift+drag", "moves a button to another place on its toolbar, or onto another toolbar"),
      new ToolbarGesture("Ctrl+drag", "copies a button to another place or toolbar, and leaves the original where it was"),
      new ToolbarGesture("Shift+drag off the toolbar", "removes the button, once you confirm it when Rhino asks"),
      new ToolbarGesture("Shift+right-click", "opens the Button Editor, to change the button's commands, tooltip and image"),
    };

    ModuleContext context;

    public override string Id => ModuleIds.DragDropIcons;

    public override string Name => "Drag and Drop Panel Icons";

    public override string Description =>
      "Rhino's own gestures for arranging toolbar buttons, the sidebar on the left included: Shift+drag " +
      "moves a button, Ctrl+drag copies it, and Shift+drag off the toolbar removes it. Rhino keeps " +
      "the changes. Power Toys adds nothing to Rhino here; this card and a tip printed once explain them.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    /// <summary>Times the startup routine ran; for the test suites.</summary>
    public int StartupRuns { get; private set; }

    protected internal override void OnRegistered(ModuleContext moduleContext)
    {
      context = moduleContext;
    }

    protected internal override void Enable(ModuleContext moduleContext)
    {
      context = moduleContext;
      // Printed after Rhino's own startup lines, on the first Idle.
      RhinoPowerToysPlugin.Instance?.Idle?.Enqueue(moduleContext.Wrap(Startup));
    }

    protected internal override void Disable()
    {
    }

    /// <summary>What happens on the first Idle after the module turns on: the tip, once.</summary>
    public void Startup()
    {
      StartupRuns++;
      var root = RhinoPowerToysPlugin.Instance?.Host?.Settings;
      if (root != null && !root.GetBool(TipKey, false))
      {
        root.SetBool(TipKey, true);
        context?.Log.Info(Tip);
      }
    }

    /// <summary>Prints every gesture to the command line, one line each.</summary>
    public void PrintGestures()
    {
      foreach (var gesture in Gestures)
        context?.Log.Info(gesture.ToString());
    }

    public string SettingsHeading => "Gestures";

    public Control CreateSettingsControl()
    {
      var table = new TableLayout { Spacing = new Eto.Drawing.Size(16, 6) };
      foreach (var gesture in Gestures)
      {
        table.Rows.Add(new TableRow(
          new TableCell(new Label { Text = gesture.Gesture }),
          new TableCell(new Label { Text = gesture.Effect, Wrap = WrapMode.Word }, true)));
      }
      return new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = 8,
        Items =
        {
          table,
          new Label
          {
            Text = "The sidebar on the left shows the toolbar linked to the tab selected above it, so a " +
                   "button moved or copied there belongs to that toolbar.",
            Wrap = WrapMode.Word,
          },
        },
      };
    }

    public IEnumerable<ModuleAction> GetActions()
    {
      yield return new ModuleAction("Print the gestures", PrintGestures);
    }

    /// <summary>The gesture names, for the test suites.</summary>
    public static string[] GestureNames => Gestures.Select(g => g.Gesture).ToArray();
  }
}
