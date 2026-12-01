using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using Rhino;
using Rhino.UI;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Run;
using RhinoPowerToys.Views;
using RhinoCommand = Rhino.Commands.Command;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Rhino Run: the RhinoRun search box. The module attaches nothing; it keeps the usage
  /// counts that rank frequent results higher, and offers a short alias once.
  /// </summary>
  public sealed class RhinoRunModule : PowerToysModule, IModuleSettingsUI
  {
    public const string UsageKey = "Usage";
    public const string AliasOfferedKey = "AliasOffered";

    ModuleContext context;
    UsageCounts usage;

    public override string Id => ModuleIds.RhinoRun;

    public override string Name => "Rhino Run";

    public override string Description =>
      "A search box at the cursor. Type a few letters to run a command or alias, make a layer " +
      "current, restore a named view or CPlane, insert a block, set a display mode, or turn a " +
      "Power Toys module on or off. Prefixes narrow the search: > commands, l layers, v views, " +
      "b blocks, d display modes, = math. Run RhinoRun, or give it an alias.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    /// <summary>How often each result was used.</summary>
    public UsageCounts Usage => usage ?? (usage = UsageCounts.Load(context?.Settings.GetStringList(UsageKey)));

    protected internal override void OnRegistered(ModuleContext moduleContext)
    {
      context = moduleContext;
    }

    protected internal override void Enable(ModuleContext moduleContext)
    {
      context = moduleContext;
    }

    protected internal override void Disable()
    {
    }

    /// <summary>Counts one use of a result and saves the counts.</summary>
    public void Used(RunItem item)
    {
      if (item == null || item.Kind == RunKind.Math || context == null)
        return;
      Usage.Use(item.Key);
      context.Settings.SetStringList(UsageKey, Usage.Save());
    }

    /// <summary>Forgets every usage count.</summary>
    public void ResetUsage()
    {
      usage = new UsageCounts();
      context?.Settings.Delete(UsageKey);
    }

    /// <summary>A name is taken when it is already an alias or a command.</summary>
    public static bool IsTaken(string name)
      => Rhino.ApplicationSettings.CommandAliasList.IsAlias(name) || RhinoCommand.IsCommand(name);

    /// <summary>
    /// The first run's offer: picks the first free alias of rr, rrun, rru, asks, and adds it
    /// for "_RhinoRun" when the answer is yes. Never replaces an alias or shadows a command.
    /// Asked once; returns the alias added, or null.
    /// </summary>
    public string OfferAlias(Func<string, bool> ask)
    {
      if (context == null || context.Settings.GetBool(AliasOfferedKey, false))
        return null;
      context.Settings.SetBool(AliasOfferedKey, true);
      var alias = AliasChooser.Choose(IsTaken);
      if (alias == null || ask == null || !ask(alias))
        return null;
      return AddAlias(alias) ? alias : null;
    }

    /// <summary>Adds an alias for RhinoRun, unless the name is taken.</summary>
    public static bool AddAlias(string alias)
    {
      if (string.IsNullOrWhiteSpace(alias) || IsTaken(alias))
        return false;
      return Rhino.ApplicationSettings.CommandAliasList.Add(alias, "_RhinoRun");
    }

    /// <summary>The question the first run asks, through Rhino's own message box.</summary>
    public static bool AskWithMessageBox(string alias)
    {
      var answer = Dialogs.ShowMessage(
        "Add the alias \"" + alias + "\", so typing " + alias + " opens Rhino Run?\n\nYou can change or remove it later in Options > Aliases.",
        "Rhino Run",
        ShowMessageButton.YesNo,
        ShowMessageIcon.Question);
      return answer == ShowMessageResult.Yes;
    }

    public Control CreateSettingsControl()
    {
      var reset = new Button { Text = "Forget usage" };
      var count = new Label { Text = UsageLine() };
      reset.Click += (sender, e) =>
      {
        ResetUsage();
        count.Text = UsageLine();
      };
      var alias = new Label { Text = AliasLine(), Wrap = WrapMode.Word };
      return new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = 8,
        Items =
        {
          count,
          new StackLayout { Orientation = Orientation.Horizontal, Items = { reset } },
          alias,
        },
      };
    }

    string UsageLine() => "Results used often rank higher. Remembered: " + Usage.Count + " of at most " + UsageCounts.DefaultLimit + ".";

    static string AliasLine()
    {
      var aliases = Rhino.ApplicationSettings.CommandAliasList.GetNames()
        .Where(n => string.Equals((Rhino.ApplicationSettings.CommandAliasList.GetMacro(n) ?? string.Empty).Trim(), "_RhinoRun", StringComparison.OrdinalIgnoreCase))
        .ToList();
      return aliases.Count == 0
        ? "No alias opens Rhino Run yet. Add one in Options > Aliases, with the macro _RhinoRun."
        : "Aliases that open Rhino Run: " + string.Join(", ", aliases) + ".";
    }

    public IEnumerable<ModuleAction> GetActions() => Enumerable.Empty<ModuleAction>();
  }
}
