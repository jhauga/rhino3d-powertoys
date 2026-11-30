using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Rename;
using RhinoPowerToys.Views;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// PowerRename for Layers: the PowerRenameLayers and -PowerRenameLayers commands. The
  /// module attaches nothing; it holds the settings and the recent search and replace texts,
  /// and switching it off makes the commands say so and cancel.
  /// </summary>
  public sealed class PowerRenameLayersModule : PowerToysModule, IModuleSettingsUI
  {
    public const string RestoreFlagsKey = "RestoreFlags";
    public const string AutocompleteKey = "Autocomplete";
    public const string MaxRecentKey = "MaxRecent";
    public const string ShowRecentKey = "ShowRecent";
    public const string RecentSearchKey = "RecentSearch";
    public const string RecentReplaceKey = "RecentReplace";
    const string LastPrefix = "Last.";

    ModuleContext context;

    public override string Id => ModuleIds.PowerRenameLayers;

    public override string Name => "PowerRename for Layers";

    public override string Description =>
      "Renames many layers at once: search and replace with plain text or regular expressions, " +
      "numbering, random text, dates, layer details and text formatting, with a preview of every " +
      "new name before anything changes. Run PowerRenameLayers, or -PowerRenameLayers in macros.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    /// <summary>Open the window with the search, replace and options used last time.</summary>
    public bool RestoreFlags => Get(RestoreFlagsKey, false);

    /// <summary>Complete the search and replace boxes from the recent texts while typing.</summary>
    public bool Autocomplete => Get(AutocompleteKey, true);

    /// <summary>Show recently used texts in the search and replace lists.</summary>
    public bool ShowRecent => Get(ShowRecentKey, true);

    /// <summary>How many recent texts each list keeps.</summary>
    public int MaxRecent => Math.Max(1, Math.Min(50, context?.Settings.GetInteger(MaxRecentKey, 10) ?? 10));

    public IReadOnlyList<string> RecentSearches => context?.Settings.GetStringList(RecentSearchKey) ?? new string[0];

    public IReadOnlyList<string> RecentReplacements => context?.Settings.GetStringList(RecentReplaceKey) ?? new string[0];

    bool Get(string key, bool fallback) => context?.Settings.GetBool(key, fallback) ?? fallback;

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

    /// <summary>Puts a search and a replacement at the front of the recent lists.</summary>
    public void Remember(string search, string replace)
    {
      if (context == null)
        return;
      Push(RecentSearchKey, search);
      Push(RecentReplaceKey, replace);
    }

    void Push(string key, string value)
    {
      if (string.IsNullOrEmpty(value))
        return;
      var list = context.Settings.GetStringList(key).Where(v => !string.Equals(v, value, StringComparison.Ordinal)).ToList();
      list.Insert(0, value);
      var trimmed = list.Take(MaxRecent).ToArray();
      if (!context.Settings.GetStringList(key).SequenceEqual(trimmed))
        context.Settings.SetStringList(key, trimmed);
    }

    /// <summary>The options to open the window with: the last ones when RestoreFlags is on, else the defaults.</summary>
    public RenameOptions StartingOptions()
    {
      var options = new RenameOptions();
      if (context == null || !RestoreFlags)
        return options;
      var s = context.Settings;
      options.Search = s.GetString(LastPrefix + "Search", options.Search);
      options.Replace = s.GetString(LastPrefix + "Replace", options.Replace);
      options.UseRegex = s.GetBool(LastPrefix + "Regex", options.UseRegex);
      options.MatchAll = s.GetBool(LastPrefix + "MatchAll", options.MatchAll);
      options.CaseSensitive = s.GetBool(LastPrefix + "CaseSensitive", options.CaseSensitive);
      options.Enumerate = s.GetBool(LastPrefix + "Enumerate", options.Enumerate);
      options.RandomStrings = s.GetBool(LastPrefix + "Random", options.RandomStrings);
      options.IncludeParents = s.GetBool(LastPrefix + "IncludeParents", options.IncludeParents);
      options.IncludeChildren = s.GetBool(LastPrefix + "IncludeChildren", options.IncludeChildren);
      options.IncludeSublayers = s.GetBool(LastPrefix + "IncludeSublayers", options.IncludeSublayers);
      if (Enum.TryParse(s.GetString(LastPrefix + "Format", options.Format.ToString()), out TextFormat format))
        options.Format = format;
      if (Enum.TryParse(s.GetString(LastPrefix + "Scope", options.Scope.ToString()), out RenameScope scope))
        options.Scope = scope;
      return options;
    }

    /// <summary>Keeps the options for next time, when RestoreFlags is on.</summary>
    public void SaveOptions(RenameOptions options)
    {
      if (context == null || options == null || !RestoreFlags)
        return;
      var s = context.Settings;
      s.UpdateString(LastPrefix + "Search", options.Search);
      s.UpdateString(LastPrefix + "Replace", options.Replace);
      s.UpdateBool(LastPrefix + "Regex", options.UseRegex);
      s.UpdateBool(LastPrefix + "MatchAll", options.MatchAll);
      s.UpdateBool(LastPrefix + "CaseSensitive", options.CaseSensitive);
      s.UpdateBool(LastPrefix + "Enumerate", options.Enumerate);
      s.UpdateBool(LastPrefix + "Random", options.RandomStrings);
      s.UpdateBool(LastPrefix + "IncludeParents", options.IncludeParents);
      s.UpdateBool(LastPrefix + "IncludeChildren", options.IncludeChildren);
      s.UpdateBool(LastPrefix + "IncludeSublayers", options.IncludeSublayers);
      s.UpdateString(LastPrefix + "Format", options.Format.ToString());
      s.UpdateString(LastPrefix + "Scope", options.Scope.ToString());
    }

    public Control CreateSettingsControl()
    {
      CheckBox Box(string text, string key, bool fallback)
      {
        var box = new CheckBox { Text = text, Checked = Get(key, fallback) };
        box.CheckedChanged += (sender, e) => context?.Settings.UpdateBool(key, box.Checked == true);
        return box;
      }

      var max = new NumericStepper { MinValue = 1, MaxValue = 50, DecimalPlaces = 0, Value = MaxRecent, Width = 64 };
      max.ValueChanged += (sender, e) =>
      {
        var value = (int)Math.Round(max.Value);
        if (context != null && context.Settings.GetInteger(MaxRecentKey, 10) != value)
          context.Settings.SetInteger(MaxRecentKey, value);
      };

      var maxRow = new StackLayout
      {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalContentAlignment = VerticalAlignment.Center,
        Items = { new Label { Text = "Maximum number of recent items" }, max },
      };

      return new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = 8,
        Items =
        {
          Box("Restore search, replace and options when the window opens", RestoreFlagsKey, false),
          Box("Autocomplete the search and replace boxes", AutocompleteKey, true),
          Box("Show recently used texts", ShowRecentKey, true),
          maxRow,
        },
      };
    }

    public IEnumerable<ModuleAction> GetActions() => Enumerable.Empty<ModuleAction>();
  }
}
