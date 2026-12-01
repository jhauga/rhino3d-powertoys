using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Run;
using RhinoPowerToys.Core.Runtime;
using RhinoPowerToys.Modules;

namespace RhinoPowerToys.Views
{
  /// <summary>The result Rhino Run's window closes with.</summary>
  public sealed class RunChoice
  {
    public RunChoice(RunItem item, RunModifier modifier)
    {
      Item = item;
      Modifier = modifier;
    }

    public RunItem Item { get; }

    public RunModifier Modifier { get; }
  }

  /// <summary>
  /// Rhino Run's search box: borderless, at the cursor, on the screen that holds it. Up and
  /// Down move the choice, Enter acts on it (Shift+Enter selects a layer's objects,
  /// Ctrl+Enter shows or hides it), Escape closes.
  /// </summary>
  public sealed class RhinoRunWindow : Dialog<RunChoice>
  {
    const int Unit = 8;
    const int WindowWidth = 620;
    const int RowHeight = 26;
    const int VisibleRows = 10;
    // The search box, ten rows, the legend, the padding and the spacing between them.
    const int WindowHeight = RowHeight * VisibleRows + 128;

    readonly List<RunItem> items;
    readonly UsageCounts usage;
    readonly TextBox searchBox;
    readonly GridView results;
    readonly Label empty = new Label { Text = "Type to search commands, aliases, layers, named views and CPlanes, blocks, display modes and Power Toys modules.", Wrap = WrapMode.Word };
    IReadOnlyList<RunItem> shown = new RunItem[0];

    public RhinoRunWindow(RhinoDoc doc, ModuleHost host, RhinoRunModule module)
    {
      items = RhinoRunActions.Collect(doc, host);
      usage = module?.Usage ?? new UsageCounts();

      Title = "Rhino Run";
      WindowStyle = WindowStyle.None;
      Resizable = false;
      ShowInTaskbar = false;
      Result = null;

      searchBox = new TextBox
      {
        PlaceholderText = "Search Rhino. Prefixes: > commands, l layers, v views, b blocks, d display modes, = math",
        Font = SystemFonts.Default(14f),
      };
      searchBox.TextChanged += (sender, e) => Search(searchBox.Text);
      searchBox.KeyDown += OnKeyDown;

      results = new GridView
      {
        ShowHeader = false,
        AllowMultipleSelection = false,
        RowHeight = RowHeight,
        Height = RowHeight * VisibleRows + 2,
        Border = BorderType.None,
        GridLines = GridLines.None,
      };
      results.Columns.Add(new GridColumn { DataCell = new TextBoxCell(0), Width = 380, Expand = true });
      results.Columns.Add(new GridColumn { DataCell = new TextBoxCell(1), Width = 220 });
      results.KeyDown += OnKeyDown;
      results.CellDoubleClick += (sender, e) => Choose(RunModifier.None);

      var legend = new Label
      {
        Text = "Enter runs   Shift+Enter selects a layer's objects   Ctrl+Enter shows or hides a layer   Esc closes",
        Font = SystemFonts.Default(8.5f),
        Wrap = WrapMode.Word,
      };

      var inner = new StackLayout
      {
        Orientation = Orientation.Vertical,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Spacing = Unit,
        Padding = new Padding(Unit + Unit / 2),
        BackgroundColor = SystemColors.Control,
        Items = { searchBox, results, empty, legend },
      };
      // A one-pixel frame in the system highlight color: a borderless window needs an edge.
      Content = new Panel { Padding = new Padding(1), BackgroundColor = SystemColors.Highlight, Content = inner };
      ClientSize = new Size(WindowWidth + 2, WindowHeight);
      Search(string.Empty);
    }

    /// <summary>The results shown, best first.</summary>
    public IReadOnlyList<RunItem> Results => shown;

    public int SelectedIndex => results.SelectedRow;

    /// <summary>Places the window at the cursor, kept inside the working area of the cursor's screen.</summary>
    public void PlaceAtCursor()
    {
      var cursor = Mouse.Position;
      var screen = Screen.FromPoint(cursor) ?? Screen.PrimaryScreen;
      var area = screen.WorkingArea;
      float width = WindowWidth + 2;
      float height = WindowHeight + 2;
      float x = Math.Max(area.Left, Math.Min(cursor.X - width / 2, area.Right - width));
      float y = Math.Max(area.Top, Math.Min(cursor.Y - 24, area.Bottom - height));
      Location = new Point((int)x, (int)y);
    }

    /// <summary>Types a query, as the person would.</summary>
    public void SetQuery(string text)
    {
      searchBox.Text = text ?? string.Empty;
      Search(searchBox.Text);
    }

    public void MoveSelection(int delta)
    {
      if (shown.Count == 0)
        return;
      int next = Math.Max(0, Math.Min(shown.Count - 1, (results.SelectedRow < 0 ? 0 : results.SelectedRow) + delta));
      results.SelectedRow = next;
      results.ScrollToRow(next);
    }

    /// <summary>Closes with the chosen result, as Enter does.</summary>
    public void Choose(RunModifier modifier)
    {
      int row = results.SelectedRow;
      if (row < 0 || row >= shown.Count)
        row = 0;
      if (shown.Count == 0)
        return;
      Close(new RunChoice(shown[row], modifier));
    }

    /// <summary>What the window shows, as JSON, for the test suites.</summary>
    public string DescribeState() => JsonSerializer.Serialize(new Dictionary<string, object>
    {
      { "query", searchBox.Text ?? string.Empty },
      { "selected", results.SelectedRow },
      { "results", shown.Select(i => new Dictionary<string, string> { { "kind", i.Kind.ToString() }, { "title", i.Title }, { "subtitle", i.Subtitle } }).ToList() },
    });

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      searchBox.Focus();
    }

    void Search(string text)
    {
      shown = RhinoRunActions.Search(text, items, usage, 30);
      results.DataStore = shown.Select(i => new GridItem(i.Title, i.Subtitle)).ToList();
      if (shown.Count > 0)
        results.SelectedRow = 0;
      empty.Visible = shown.Count == 0;
      results.Visible = shown.Count > 0;
    }

    void OnKeyDown(object sender, KeyEventArgs e)
    {
      switch (e.Key)
      {
        case Keys.Down:
          MoveSelection(1);
          e.Handled = true;
          break;
        case Keys.Up:
          MoveSelection(-1);
          e.Handled = true;
          break;
        case Keys.PageDown:
          MoveSelection(VisibleRows);
          e.Handled = true;
          break;
        case Keys.PageUp:
          MoveSelection(-VisibleRows);
          e.Handled = true;
          break;
        case Keys.Enter:
          var modifier = e.Modifiers.HasFlag(Keys.Control) ? RunModifier.Ctrl
            : e.Modifiers.HasFlag(Keys.Shift) ? RunModifier.Shift
            : RunModifier.None;
          Choose(modifier);
          e.Handled = true;
          break;
        case Keys.Escape:
          Close(null);
          e.Handled = true;
          break;
      }
    }
  }
}
