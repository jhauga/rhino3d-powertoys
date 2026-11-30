using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using RhinoPowerToys.Core.Rename;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Modules;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// The PowerRenameLayers window, laid out like PowerRename: search, replace, options,
  /// include options and text formatting on the left, a live preview of the layer tree on
  /// the right. Modal to the command. Apply renames and closes; Apply without closing
  /// renames and stays open, one undo step per click.
  /// </summary>
  public sealed class PowerRenameWindow : Dialog<bool>
  {
    const int Unit = 8;
    const string RenamedHeader = "Renamed";
    const string RenamedHeaderFiltered = "Renamed (changes only)";

    readonly RhinoDoc doc;
    readonly PowerRenameLayersModule module;
    readonly RenameEngine engine;
    readonly List<Guid> selection;
    readonly HashSet<Guid> excluded = new HashSet<Guid>();
    readonly bool insideCommand;
    readonly IRandomSource random = new SystemRandomSource();
    List<RenameRow> rows;
    bool commandRecordEnded;
    bool updating;
    bool onlyChanges;

    readonly ComboBox searchBox;
    readonly ComboBox replaceBox;
    readonly CheckBox regexBox = new CheckBox { Text = "Use regular expressions" };
    readonly CheckBox matchAllBox = new CheckBox { Text = "Match all occurrences" };
    readonly CheckBox caseBox = new CheckBox { Text = "Case sensitive" };
    readonly CheckBox enumerateBox = new CheckBox { Text = "Enumerate items" };
    readonly CheckBox randomBox = new CheckBox { Text = "Random string values" };
    readonly CheckBox parentsBox = new CheckBox { Text = "Parent layers (layers with sublayers)" };
    readonly CheckBox childrenBox = new CheckBox { Text = "Child layers (layers without sublayers)" };
    readonly CheckBox sublayersBox = new CheckBox { Text = "Sublayers of selected layers" };
    readonly Dictionary<TextFormat, ToggleButton> formatButtons = new Dictionary<TextFormat, ToggleButton>();
    readonly RadioButtonList scopeList;
    readonly TreeGridView preview;
    readonly GridColumn renamedColumn;
    readonly Label status = new Label { Wrap = WrapMode.Word };
    readonly Button applyButton = new Button { Text = "Apply" };
    readonly Button applyOpenButton = new Button { Text = "Apply without closing" };
    readonly Button closeButton = new Button { Text = "Close" };
    readonly UITimer debounce = new UITimer { Interval = 0.15 };

    public PowerRenameWindow(RhinoDoc doc, PowerRenameLayersModule module, RenameEngine engine, IEnumerable<Guid> selection, bool insideCommand)
    {
      this.doc = doc ?? throw new ArgumentNullException(nameof(doc));
      this.module = module;
      this.engine = engine ?? LayerRename.NewEngine();
      this.selection = (selection ?? Enumerable.Empty<Guid>()).ToList();
      this.insideCommand = insideCommand;
      rows = LayerRename.Rows(doc);

      Title = "PowerRename for Layers";
      Resizable = true;
      Maximizable = true;
      MinimumSize = new Size(820, 520);
      ClientSize = new Size(1180, 660);
      Padding = new Padding(Unit * 2);
      Result = false;

      bool autocomplete = module?.Autocomplete ?? true;
      bool showRecent = module?.ShowRecent ?? true;
      searchBox = new ComboBox { AutoComplete = autocomplete, ToolTip = "Text to find in each layer name" };
      replaceBox = new ComboBox { AutoComplete = autocomplete, ToolTip = "Text to put in its place; placeholders such as ${} and $PARENT are allowed" };
      if (showRecent && module != null)
      {
        searchBox.DataStore = module.RecentSearches.ToList();
        replaceBox.DataStore = module.RecentReplacements.ToList();
      }

      foreach (var (format, text, tip) in new[]
      {
        (TextFormat.Lower, "lowercase", "Make every letter lowercase"),
        (TextFormat.Upper, "UPPERCASE", "Make every letter uppercase"),
        (TextFormat.Title, "Title Case", "Capitalize words, except small words such as \"of\" after the first"),
        (TextFormat.Capitalize, "Capitalize Every Word", "Capitalize every word"),
      })
      {
        var button = new ToggleButton { Text = text, ToolTip = tip };
        var chosen = format;
        button.CheckedChanged += (sender, e) => OnFormatToggled(chosen, button);
        formatButtons[format] = button;
      }

      int selectedCount = this.selection.Count;
      scopeList = new RadioButtonList
      {
        Orientation = Orientation.Vertical,
        Spacing = new Size(Unit, Unit / 2),
        DataStore = new[] { "Selected layers (" + selectedCount + ")", "All layers" },
        SelectedIndex = selectedCount > 0 ? 0 : 1,
      };

      preview = new TreeGridView { ShowHeader = true, AllowMultipleSelection = false, Border = BorderType.Line };
      preview.Columns.Add(new GridColumn { HeaderText = "Include", DataCell = new CheckBoxCell(0), Editable = true, Width = 64, Sortable = false });
      preview.Columns.Add(new GridColumn { HeaderText = "Original", DataCell = new TextBoxCell(1), Editable = false, Width = 160, Resizable = true });
      renamedColumn = new GridColumn { HeaderText = RenamedHeader, DataCell = new TextBoxCell(2), Editable = false, Width = 160, Resizable = true };
      preview.Columns.Add(renamedColumn);
      preview.Columns.Add(new GridColumn { HeaderText = "Problem", DataCell = new TextBoxCell(3), Editable = false, Width = 240, Resizable = true, Expand = true });
      preview.CellEdited += OnCellEdited;
      preview.ColumnHeaderClick += (sender, e) =>
      {
        if (e.Column == renamedColumn)
          ToggleOnlyChanges();
      };

      applyButton.Click += (sender, e) => { if (ApplyNow(closing: true) >= 0) Close(true); };
      applyOpenButton.Click += (sender, e) => ApplyNow(closing: false);
      closeButton.Click += (sender, e) => Close(Result);
      DefaultButton = applyButton;
      AbortButton = closeButton;

      debounce.Elapsed += (sender, e) =>
      {
        debounce.Stop();
        RefreshNow();
      };

      foreach (var control in new Control[] { regexBox, matchAllBox, caseBox, enumerateBox, randomBox, parentsBox, childrenBox, sublayersBox })
        ((CheckBox)control).CheckedChanged += (sender, e) => Changed();
      searchBox.TextChanged += (sender, e) => Changed();
      replaceBox.TextChanged += (sender, e) => Changed();
      scopeList.SelectedIndexChanged += (sender, e) => Changed();

      Content = BuildLayout();
      SetOptions(module?.StartingOptions() ?? new RenameOptions { Scope = selectedCount > 0 ? RenameScope.Selected : RenameScope.All });
      if (selectedCount == 0)
        scopeList.SelectedIndex = 1;
    }

    /// <summary>The current preview.</summary>
    public RenamePlan Plan { get; private set; }

    /// <summary>Show only the layers that will change; a click on the Renamed header flips it.</summary>
    public bool OnlyChanges => onlyChanges;

    public bool ApplyEnabled => applyButton.Enabled;

    /// <summary>The options as the controls show them.</summary>
    public RenameOptions Options => new RenameOptions
    {
      Search = searchBox.Text ?? string.Empty,
      Replace = replaceBox.Text ?? string.Empty,
      UseRegex = regexBox.Checked == true,
      MatchAll = matchAllBox.Checked == true,
      CaseSensitive = caseBox.Checked == true,
      Enumerate = enumerateBox.Checked == true,
      RandomStrings = randomBox.Checked == true,
      IncludeParents = parentsBox.Checked == true,
      IncludeChildren = childrenBox.Checked == true,
      IncludeSublayers = sublayersBox.Checked == true,
      Format = formatButtons.FirstOrDefault(p => p.Value.Checked).Key,
      Scope = scopeList.SelectedIndex == 0 ? RenameScope.Selected : RenameScope.All,
    };

    /// <summary>Puts options into the controls and refreshes the preview at once.</summary>
    public void SetOptions(RenameOptions options)
    {
      options = options ?? new RenameOptions();
      updating = true;
      try
      {
        searchBox.Text = options.Search;
        replaceBox.Text = options.Replace;
        regexBox.Checked = options.UseRegex;
        matchAllBox.Checked = options.MatchAll;
        caseBox.Checked = options.CaseSensitive;
        enumerateBox.Checked = options.Enumerate;
        randomBox.Checked = options.RandomStrings;
        parentsBox.Checked = options.IncludeParents;
        childrenBox.Checked = options.IncludeChildren;
        sublayersBox.Checked = options.IncludeSublayers;
        foreach (var pair in formatButtons)
          pair.Value.Checked = pair.Key == options.Format;
        scopeList.SelectedIndex = options.Scope == RenameScope.Selected && selection.Count > 0 ? 0 : 1;
      }
      finally
      {
        updating = false;
      }
      RefreshNow();
    }

    /// <summary>Leaves a layer out of the rename, or puts it back, as its Include box does.</summary>
    public void SetExcluded(Guid id, bool exclude)
    {
      if (exclude)
        excluded.Add(id);
      else
        excluded.Remove(id);
      RefreshNow();
    }

    public void ToggleOnlyChanges()
    {
      onlyChanges = !onlyChanges;
      renamedColumn.HeaderText = onlyChanges ? RenamedHeaderFiltered : RenamedHeader;
      RefreshNow();
    }

    /// <summary>Plans again from the controls and redraws the preview.</summary>
    public void RefreshNow()
    {
      debounce.Stop();
      Plan = engine.Plan(rows, selection, Options, excluded, SystemClock.Instance, random);
      FillPreview();
      UpdateStatus();
    }

    /// <summary>
    /// Renames what the preview shows. Inside the command, the first rename joins the
    /// command's undo record; Apply without closing then ends that record, so every later
    /// click is an undo step of its own. Returns the number of layers renamed, or -1 when
    /// nothing could be applied.
    /// </summary>
    public int ApplyNow(bool closing)
    {
      RefreshNow();
      if (Plan == null || !Plan.CanApply)
        return -1;
      var options = Options;
      RenameApplyResult result;
      if (insideCommand && !commandRecordEnded && doc.UndoRecordingIsActive)
      {
        result = LayerRename.Apply(doc, Plan, engine.SiblingComparer);
        if (!closing)
        {
          doc.EndUndoRecord(doc.CurrentUndoRecordSerialNumber);
          commandRecordEnded = true;
        }
      }
      else
      {
        using (UndoScope.Begin(doc, LayerRename.UndoName))
          result = LayerRename.Apply(doc, Plan, engine.SiblingComparer);
      }

      Renamed += result.Renamed;
      Result = Result || result.Renamed > 0;
      RhinoLog.Instance.WriteLine("Renamed " + Plural(result.Renamed) + ".");
      foreach (var (kept, wanted) in result.Failed)
        RhinoLog.Instance.WriteLine("Could not rename \"" + kept + "\" to \"" + wanted + "\": Rhino kept the old name.");
      module?.Remember(options.Search, options.Replace);
      module?.SaveOptions(options);

      if (!closing)
      {
        rows = LayerRename.Rows(doc);
        excluded.Clear();
        if (module != null && module.ShowRecent)
        {
          var search = searchBox.Text;
          var replace = replaceBox.Text;
          updating = true;
          searchBox.DataStore = module.RecentSearches.ToList();
          replaceBox.DataStore = module.RecentReplacements.ToList();
          searchBox.Text = search;
          replaceBox.Text = replace;
          updating = false;
        }
        RefreshNow();
      }
      return result.Renamed;
    }

    /// <summary>Layers renamed since the window opened.</summary>
    public int Renamed { get; private set; }

    /// <summary>What the window shows, as JSON, for the test suites.</summary>
    public string DescribeState()
    {
      var plan = Plan;
      var state = new Dictionary<string, object>
      {
        { "canApply", plan?.CanApply ?? false },
        { "applyEnabled", applyButton.Enabled },
        { "renames", plan?.Renames.Count() ?? 0 },
        { "error", plan?.Error ?? string.Empty },
        { "onlyChanges", onlyChanges },
        { "status", status.Text ?? string.Empty },
        { "rowsShown", CountRows(preview.DataStore as TreeGridItemCollection) },
        { "changes", plan?.Renames.ToDictionary(i => i.Id.ToString("D"), i => i.NewName) ?? new Dictionary<string, string>() },
        { "flagged", plan?.Flagged.Select(i => new Dictionary<string, string> { { "name", i.OriginalName }, { "flag", i.Flag.ToString() }, { "reason", i.Reason } }).ToList() ?? new List<Dictionary<string, string>>() },
      };
      return JsonSerializer.Serialize(state);
    }

    static int CountRows(TreeGridItemCollection items)
    {
      if (items == null)
        return 0;
      int count = 0;
      foreach (TreeGridItem item in items)
        count += 1 + CountRows(item.Children as TreeGridItemCollection);
      return count;
    }

    protected override void OnClosed(EventArgs e)
    {
      debounce.Stop();
      base.OnClosed(e);
    }

    void Changed()
    {
      if (updating)
        return;
      debounce.Stop();
      debounce.Start();
    }

    void OnFormatToggled(TextFormat format, ToggleButton button)
    {
      if (updating)
        return;
      if (button.Checked)
      {
        updating = true;
        foreach (var pair in formatButtons)
          if (pair.Key != format)
            pair.Value.Checked = false;
        updating = false;
      }
      Changed();
    }

    void OnCellEdited(object sender, GridViewCellEventArgs e)
    {
      if (!(e.Item is TreeGridItem item) || !(item.Tag is Guid id))
        return;
      var row = Plan?.Find(id);
      if (row == null || !row.InScope)
      {
        RefreshNow();
        return;
      }
      bool include = item.Values[0] is bool on && on;
      SetExcluded(id, !include);
    }

    void FillPreview()
    {
      var store = new TreeGridItemCollection();
      if (Plan != null)
      {
        if (onlyChanges)
        {
          var paths = FullPaths();
          foreach (var item in Plan.Renames)
            store.Add(NewItem(item, paths.TryGetValue(item.Id, out var path) ? path : item.OriginalName));
        }
        else
        {
          var nodes = new Dictionary<Guid, TreeGridItem>();
          foreach (var item in Plan.Items)
          {
            var node = NewItem(item, item.OriginalName);
            nodes[item.Id] = node;
            if (item.Row.ParentId != Guid.Empty && nodes.TryGetValue(item.Row.ParentId, out var parent))
              parent.Children.Add(node);
            else
              store.Add(node);
          }
        }
      }
      preview.DataStore = store;
    }

    Dictionary<Guid, string> FullPaths()
    {
      var names = rows.ToDictionary(r => r.Id, r => r);
      var result = new Dictionary<Guid, string>();
      foreach (var row in rows)
      {
        var parts = new List<string> { row.Name };
        var parent = row.ParentId;
        while (parent != Guid.Empty && names.TryGetValue(parent, out var p))
        {
          parts.Insert(0, p.Name);
          parent = p.ParentId;
        }
        result[row.Id] = string.Join("::", parts);
      }
      return result;
    }

    static TreeGridItem NewItem(RenameItem item, string original)
    {
      object include = item.InScope ? (object)!item.Excluded : null;
      string renamed = item.Changed ? item.NewName : string.Empty;
      return new TreeGridItem(include, original, renamed, item.Changed ? item.Reason : string.Empty)
      {
        Expanded = true,
        Tag = item.Id,
      };
    }

    void UpdateStatus()
    {
      var plan = Plan;
      bool can = plan != null && plan.CanApply;
      applyButton.Enabled = can;
      applyOpenButton.Enabled = can;
      if (plan == null)
      {
        status.Text = string.Empty;
        return;
      }
      if (plan.Error.Length > 0)
      {
        status.Text = plan.Error;
        return;
      }
      int renames = plan.Renames.Count();
      int flagged = plan.Flagged.Count();
      int total = plan.Items.Count;
      var text = Plural(renames) + " of " + total + " will be renamed.";
      if (flagged > 0)
        text += " " + flagged + (flagged == 1 ? " needs" : " need") + " attention: fix the name or clear its Include box.";
      status.Text = text;
    }

    static string Plural(int count) => count == 1 ? "1 layer" : count + " layers";

    Control BuildLayout()
    {
      Label Heading(string text) => new Label { Text = text, Font = SystemFonts.Bold() };

      var formats = new TableLayout { Spacing = new Size(Unit, Unit) };
      formats.Rows.Add(new TableRow(new TableCell(formatButtons[TextFormat.Lower], true), new TableCell(formatButtons[TextFormat.Upper], true)));
      formats.Rows.Add(new TableRow(new TableCell(formatButtons[TextFormat.Title], true), new TableCell(formatButtons[TextFormat.Capitalize], true)));

      var options = new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = Unit,
        Width = 360,
        Items =
        {
          Heading("Search for"),
          searchBox,
          Heading("Replace with"),
          replaceBox,
          new StackLayout { Orientation = Orientation.Vertical, Spacing = Unit / 2, Items = { regexBox, matchAllBox, caseBox, enumerateBox, randomBox } },
          Heading("Apply to"),
          new Label { Text = "Layer names (the last part of each layer's path)", Wrap = WrapMode.Word },
          Heading("Include"),
          new StackLayout { Orientation = Orientation.Vertical, Spacing = Unit / 2, Items = { parentsBox, childrenBox, sublayersBox } },
          Heading("Text formatting"),
          formats,
          Heading("Layers"),
          scopeList,
          new Label
          {
            Text = "Placeholders: ${} numbers (with Enumerate items), ${rstringalnum=4} random text (with Random string values), " +
                   "$YYYY $MM $DD $hh $mm $ss the date and time, $PARENT $DEPTH $OBJECTS $COLOR $LINETYPE from the layer.",
            Wrap = WrapMode.Word,
          },
        },
      };

      var right = new TableLayout { Spacing = new Size(0, Unit) };
      right.Rows.Add(new TableRow(Heading("Preview")));
      right.Rows.Add(new TableRow(preview) { ScaleHeight = true });

      var buttons = new StackLayout
      {
        Orientation = Orientation.Horizontal,
        Spacing = Unit,
        Items = { applyButton, applyOpenButton, closeButton },
      };

      // Two separate tables, so the status line never widens the options column.
      var optionsScroll = new Scrollable { Content = options, Border = BorderType.None, ExpandContentWidth = true, Width = 380 };
      var top = new TableLayout { Spacing = new Size(Unit * 2, 0) };
      top.Rows.Add(new TableRow(new TableCell(optionsScroll, false), new TableCell(right, true)) { ScaleHeight = true });
      var bottom = new TableLayout { Spacing = new Size(Unit * 2, 0) };
      bottom.Rows.Add(new TableRow(new TableCell(status, true), new TableCell(buttons, false)));
      var layout = new TableLayout { Spacing = new Size(0, Unit * 2) };
      layout.Rows.Add(new TableRow(top) { ScaleHeight = true });
      layout.Rows.Add(new TableRow(bottom));
      return layout;
    }
  }
}
