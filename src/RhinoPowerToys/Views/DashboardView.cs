using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// The dashboard, built once and shown two ways: as the Power Toys page in Rhino Options
  /// and in the window the PowerToys command opens. On the left, General and then every
  /// module with its switch; on the right, the selected module. Every open view listens to
  /// the host, so the two always agree.
  /// </summary>
  public sealed class DashboardView : Panel
  {
    public const string GeneralId = "General";
    public const string SelectionKey = "DashboardSelection";

    // 8 px grid.
    const int Unit = 8;
    const int NavWidth = 296;
    const int CompactNavWidth = 216;
    // Below this width (the Options page is about 540 px wide) the list on the left narrows.
    const int CompactBelow = 760;
    const int TileSize = 24;

    readonly ModuleHost host;
    readonly StackLayout nav;
    readonly Scrollable detailScroll;
    readonly Scrollable navScroll;
    readonly Dictionary<string, NavRow> rows = new Dictionary<string, NavRow>(StringComparer.OrdinalIgnoreCase);
    string selectedId;
    bool attached;
    bool refreshPending;
    bool updating;
    CheckBox detailToggle;
    Label detailStatus;
    Label detailTitle;

    public DashboardView(ModuleHost host)
    {
      this.host = host ?? throw new ArgumentNullException(nameof(host));
      selectedId = host.Settings.GetString(SelectionKey, GeneralId);

      nav = new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = Unit / 4,
        Padding = new Padding(Unit),
      };
      navScroll = new Scrollable
      {
        Content = nav,
        Border = BorderType.None,
        ExpandContentWidth = true,
        ExpandContentHeight = false,
        Width = NavWidth,
      };
      detailScroll = new Scrollable
      {
        Border = BorderType.None,
        ExpandContentWidth = true,
        ExpandContentHeight = false,
      };
      var divider = new Panel { Width = 1, BackgroundColor = new Color(SystemColors.ControlText, 0.18f) };

      Content = new TableLayout
      {
        Rows =
        {
          new TableRow(new TableCell(navScroll, false), new TableCell(divider, false), new TableCell(detailScroll, true))
          {
            ScaleHeight = true,
          },
        },
      };

      BuildNav();
      ShowDetail();

      Load += (sender, e) => Listen();
      UnLoad += (sender, e) => StopListening();
      SizeChanged += (sender, e) => FitWidths();
      detailScroll.SizeChanged += (sender, e) => FitWidths();
      Listen();
    }

    /// <summary>
    /// A Scrollable measures its content at any width it likes, so wrapped labels would
    /// run off to the right; pinning the content to the visible width makes them wrap.
    /// </summary>
    void FitWidths()
    {
      int navWidth = Width > 0 && Width < CompactBelow ? CompactNavWidth : NavWidth;
      if (navScroll.Width != navWidth)
        navScroll.Width = navWidth;
      nav.Width = Math.Max(0, navWidth - SystemScrollbarAllowance);
      if (detailScroll.Content is Control content)
      {
        int width = detailScroll.ClientSize.Width - SystemScrollbarAllowance;
        if (width > 0 && content.Width != width)
          content.Width = width;
      }
    }

    // Room for a vertical scroll bar, so pinning the width never adds a horizontal one.
    const int SystemScrollbarAllowance = 20;

    /// <summary>The id shown on the right: General or a module id.</summary>
    public string SelectedId => selectedId;

    /// <summary>Shows a module (or General) on the right and remembers it.</summary>
    public void Select(string id)
    {
      if (string.IsNullOrEmpty(id) || (!rows.ContainsKey(id)))
        id = GeneralId;
      if (string.Equals(id, selectedId, StringComparison.OrdinalIgnoreCase) && detailScroll.Content != null)
        return;
      selectedId = id;
      host.Settings.UpdateString(SelectionKey, id);
      foreach (var row in rows.Values)
        row.Selected = string.Equals(row.Id, id, StringComparison.OrdinalIgnoreCase);
      ShowDetail();
    }

    /// <summary>Flips a module's switch on the left, as a click on it does.</summary>
    public bool SetSwitch(string id, bool on)
    {
      if (id == null || id == GeneralId || !rows.TryGetValue(id, out var row))
        return false;
      row.SetOn(on);
      return true;
    }

    /// <summary>Rebuilds from the host now, rather than on the next UI turn.</summary>
    public void RefreshNow()
    {
      refreshPending = false;
      var visibleIds = host.Visible.Select(e => e.Id).ToList();
      var shownIds = rows.Keys.Where(k => k != GeneralId).ToList();
      if (!visibleIds.SequenceEqual(shownIds, StringComparer.OrdinalIgnoreCase))
      {
        BuildNav();
      }
      else
      {
        updating = true;
        try
        {
          foreach (var entry in host.Visible)
            if (rows.TryGetValue(entry.Id, out var row))
              row.SetOn(entry.IsSwitchedOn);
        }
        finally
        {
          updating = false;
        }
      }
      ShowDetail();
    }

    /// <summary>
    /// What the view shows, as JSON: the selected id, each row's switch, and the title and
    /// status line on the right. The test suites compare two views with it.
    /// </summary>
    public string DescribeState()
    {
      var switches = rows.Values.Where(r => r.Id != GeneralId).ToDictionary(r => r.Id, r => r.IsOn);
      var state = new Dictionary<string, object>
      {
        { "selected", selectedId },
        { "switches", switches },
        { "title", detailTitle?.Text ?? string.Empty },
        { "status", detailStatus?.Text ?? string.Empty },
        { "detailSwitch", detailToggle?.Checked },
      };
      return JsonSerializer.Serialize(state);
    }

    /// <summary>Follows the host again; the view does this itself when it is shown.</summary>
    public void Listen()
    {
      if (attached)
        return;
      host.ModulesChanged += OnModulesChanged;
      attached = true;
      RefreshNow();
    }

    /// <summary>Stops following the host; the view does this itself when it is hidden.</summary>
    public void StopListening()
    {
      if (!attached)
        return;
      host.ModulesChanged -= OnModulesChanged;
      attached = false;
    }

    void OnModulesChanged(object sender, EventArgs e)
    {
      // Several changes can arrive from one click; rebuild once, after the click's own handler.
      if (refreshPending)
        return;
      refreshPending = true;
      Application.Instance.AsyncInvoke(() =>
      {
        if (refreshPending)
          RefreshNow();
      });
    }

    void BuildNav()
    {
      rows.Clear();
      nav.Items.Clear();

      var general = new NavRow(GeneralId, "General", null, ModuleTile.General(TileSize), null);
      general.Clicked += Select;
      rows[GeneralId] = general;
      nav.Items.Add(new StackLayoutItem(general, HorizontalAlignment.Stretch));

      foreach (var entry in host.Visible)
      {
        var row = new NavRow(entry.Id, entry.Name, entry.Tier,
          new ModuleTile(entry.Id, entry.Name, entry.Tier, TileSize), entry.IsSwitchedOn);
        row.Clicked += Select;
        row.Switched += OnSwitched;
        // An incompatible plug-in cannot be switched from here.
        row.SwitchEnabled = entry.State != ModuleState.Incompatible;
        rows[entry.Id] = row;
        nav.Items.Add(new StackLayoutItem(row, HorizontalAlignment.Stretch));
      }

      if (!rows.ContainsKey(selectedId))
        selectedId = GeneralId;
      foreach (var row in rows.Values)
        row.Selected = string.Equals(row.Id, selectedId, StringComparison.OrdinalIgnoreCase);
    }

    void OnSwitched(string id, bool on)
    {
      if (updating)
        return;
      host.SetEnabled(id, on);
    }

    void ShowDetail()
    {
      detailToggle = null;
      detailStatus = null;
      var entry = selectedId == GeneralId ? null : host.Find(selectedId);
      detailScroll.Content = entry == null ? BuildGeneral() : BuildModule(entry);
      FitWidths();
    }

    Control BuildGeneral()
    {
      var layout = NewDetailLayout();
      detailTitle = Title(RhinoPowerToysPlugin.ProductName);
      layout.Items.Add(detailTitle);
      layout.Items.Add(new Label
      {
        Text = "Small modules that each turn on or off by themselves. Changes apply at once.",
        Wrap = WrapMode.Word,
      });

      var facts = new TableLayout { Spacing = new Size(Unit * 2, Unit / 2) };
      facts.Rows.Add(Fact("Version", RhinoPowerToysPlugin.ReleaseVersion));
      facts.Rows.Add(Fact("Rhino", RhinoApp.Version.ToString()));
      facts.Rows.Add(Fact(".NET", RuntimeInformation.FrameworkDescription));
      var visible = host.Visible.ToList();
      facts.Rows.Add(Fact("Modules", visible.Count(e => e.IsSwitchedOn) + " of " + visible.Count + " on"));
      facts.Rows.Add(new TableRow { ScaleHeight = false });
      layout.Items.Add(facts);

      var rescan = new Button { Text = "Rescan plug-ins", ToolTip = "Look again for installed plug-ins that are Power Toys modules" };
      rescan.Click += (sender, e) => RhinoPowerToysPlugin.Instance?.Catalog?.Scan();
      layout.Items.Add(new StackLayout { Orientation = Orientation.Horizontal, Items = { rescan } });

      var docs = new LinkButton { Text = "Read the documentation" };
      docs.Click += (sender, e) => Application.Instance.Open(RhinoPowerToysPlugin.DocsUrl);
      layout.Items.Add(docs);

      layout.Items.Add(Heading("Tiers"));
      foreach (ModuleTier tier in Enum.GetValues(typeof(ModuleTier)))
      {
        var line = new TableLayout { Spacing = new Size(Unit, 0) };
        line.Rows.Add(new TableRow(new TableCell(Top(new TierChip(tier)), false),
          new TableCell(new Label { Text = ModuleStatus.TierSentence(tier), Wrap = WrapMode.Word, VerticalAlignment = VerticalAlignment.Center }, true)));
        layout.Items.Add(line);
      }
      return layout;
    }

    Control BuildModule(ModuleEntry entry)
    {
      var layout = NewDetailLayout();

      var header = new TableLayout { Spacing = new Size(Unit + Unit / 2, 0) };
      detailTitle = Title(entry.Name);
      header.Rows.Add(new TableRow(
        new TableCell(Middle(new ModuleTile(entry.Id, entry.Name, entry.Tier, 40)), false),
        new TableCell(detailTitle, true)));
      layout.Items.Add(header);

      var tierLine = new TableLayout { Spacing = new Size(Unit, 0) };
      tierLine.Rows.Add(new TableRow(new TableCell(Top(new TierChip(entry.Tier)), false),
        new TableCell(new Label { Text = ModuleStatus.TierSentence(entry.Tier), Wrap = WrapMode.Word, VerticalAlignment = VerticalAlignment.Center }, true)));
      layout.Items.Add(tierLine);

      layout.Items.Add(new Label { Text = entry.Module.Description, Wrap = WrapMode.Word });

      detailToggle = new CheckBox { Text = "On", Checked = entry.IsSwitchedOn, ToolTip = "Turn " + entry.Name + " on or off", Enabled = entry.State != ModuleState.Incompatible };
      detailToggle.CheckedChanged += (sender, e) =>
      {
        if (!updating)
          host.SetEnabled(entry.Id, detailToggle.Checked == true);
      };
      layout.Items.Add(detailToggle);

      detailStatus = new Label { Text = "Status: " + ModuleStatus.Line(entry, host.RhinoBuild), Wrap = WrapMode.Word };
      layout.Items.Add(detailStatus);
      var detail = ModuleStatus.Detail(entry);
      if (detail.Length > 0)
        layout.Items.Add(new Label { Text = detail, Wrap = WrapMode.Word });

      var buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = Unit };
      if (entry.State == ModuleState.Failed)
      {
        var again = new Button { Text = "Turn on again" };
        again.Click += (sender, e) => host.SetEnabled(entry.Id, true);
        buttons.Items.Add(again);
      }
      var ui = entry.Module as IModuleSettingsUI;
      if (ui != null)
      {
        foreach (var action in ui.GetActions() ?? Enumerable.Empty<ModuleAction>())
        {
          var button = new Button { Text = action.Text };
          var run = action.Run;
          button.Click += (sender, e) => host.Run(entry.Module, run);
          buttons.Items.Add(button);
        }
      }
      if (buttons.Items.Count > 0)
        layout.Items.Add(buttons);

      var settings = ui?.CreateSettingsControl();
      if (settings != null)
      {
        layout.Items.Add(Heading(string.IsNullOrEmpty(ui.SettingsHeading) ? "Settings" : ui.SettingsHeading));
        layout.Items.Add(settings);
      }
      return layout;
    }

    static StackLayout NewDetailLayout() => new StackLayout
    {
      Orientation = Orientation.Vertical,
      HorizontalContentAlignment = HorizontalAlignment.Stretch,
      Spacing = Unit + Unit / 2,
      Padding = new Padding(Unit * 3, Unit * 2),
    };

    static Label Title(string text) => new Label
    {
      Text = text,
      Font = SystemFonts.Bold(14f),
      VerticalAlignment = VerticalAlignment.Center,
      Wrap = WrapMode.Word,
    };

    static Label Heading(string text) => new Label { Text = text, Font = SystemFonts.Bold(10f) };

    // A table cell stretches its control to the row's height. These keep a chip, a tile
    // or a check box at its own size when the text beside it wraps onto more lines.
    static Control Top(Control control) => new StackLayout { Items = { control } };

    static Control Middle(Control control) => new TableLayout
    {
      Rows =
      {
        new TableRow(new TableCell(null)) { ScaleHeight = true },
        new TableRow(control),
        new TableRow(new TableCell(null)) { ScaleHeight = true },
      },
    };

    static TableRow Fact(string name, string value)
      => new TableRow(new Label { Text = name, Font = SystemFonts.Bold() }, new Label { Text = value });

    /// <summary>One entry on the left: tile, name, tier chip and switch.</summary>
    sealed class NavRow : Panel
    {
      readonly Label name;
      readonly CheckBox toggle;
      readonly Panel marker;
      readonly Color selectedBack = new Color(SystemColors.Highlight, 0.22f);
      bool selected;

      public NavRow(string id, string text, ModuleTier? tier, ModuleTile tile, bool? on)
      {
        Id = id;
        Padding = new Padding(Unit, Unit - 2);
        name = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, Wrap = WrapMode.Word };

        Control label = name;
        if (tier.HasValue)
        {
          var chip = new TierChip(tier.Value);
          chip.MouseDown += (sender, e) => Clicked?.Invoke(Id);
          var stack = new StackLayout { Orientation = Orientation.Vertical, Spacing = 2, Items = { name, chip } };
          label = stack;
        }

        if (on.HasValue)
        {
          toggle = new CheckBox { Text = "On", Checked = on.Value, ToolTip = "Turn " + text + " on or off" };
          toggle.CheckedChanged += (sender, e) => Switched?.Invoke(Id, toggle.Checked == true);
          toggle.GotFocus += (sender, e) => Clicked?.Invoke(Id);
        }

        marker = new Panel { Width = 3 };
        var layout = new TableLayout { Spacing = new Size(Unit, 0) };
        layout.Rows.Add(new TableRow(
          new TableCell(marker, false),
          new TableCell(Middle(tile), false),
          new TableCell(label, true),
          new TableCell(toggle == null ? null : Middle(toggle), false)));
        Content = layout;

        MouseDown += (sender, e) => Clicked?.Invoke(Id);
        name.MouseDown += (sender, e) => Clicked?.Invoke(Id);
        tile.MouseDown += (sender, e) => Clicked?.Invoke(Id);
      }

      public string Id { get; }

      public event Action<string> Clicked;

      public event Action<string, bool> Switched;

      public bool IsOn => toggle?.Checked == true;

      public bool SwitchEnabled
      {
        set
        {
          if (toggle != null)
            toggle.Enabled = value;
        }
      }

      public void SetOn(bool on)
      {
        if (toggle != null && toggle.Checked != on)
          toggle.Checked = on;
      }

      public bool Selected
      {
        get => selected;
        set
        {
          selected = value;
          BackgroundColor = value ? selectedBack : Colors.Transparent;
          marker.BackgroundColor = value ? SystemColors.Highlight : Colors.Transparent;
          name.Font = value ? SystemFonts.Bold() : SystemFonts.Default();
        }
      }
    }
  }
}
