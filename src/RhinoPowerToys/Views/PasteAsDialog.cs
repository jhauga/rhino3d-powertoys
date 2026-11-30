using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Eto.Drawing;
using Eto.Forms;
using RhinoPowerToys.Core.Paste;
using RhinoPowerToys.Core.Runtime;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// Shows what the clipboard text can become before anything is made: the detected format,
  /// the item count, the first five rows and every line that would be skipped, and the
  /// formats to choose from. Modal to the PasteAs command.
  /// </summary>
  public sealed class PasteAsDialog : Dialog<bool>
  {
    const int Unit = 8;

    readonly PasteParse parse;
    readonly RadioButtonList formats;
    readonly TextArea rows = new TextArea { ReadOnly = true, Wrap = false, Height = 104 };
    readonly TextArea skipped = new TextArea { ReadOnly = true, Wrap = true, Height = 88 };
    readonly Label detected = new Label { Wrap = WrapMode.Word };
    readonly Label count = new Label();
    readonly Button pasteButton = new Button { Text = "Paste" };

    public PasteAsDialog(PasteParse parse)
    {
      this.parse = parse;
      Title = "Paste As";
      Resizable = true;
      MinimumSize = new Size(480, 420);
      ClientSize = new Size(560, 520);
      Padding = new Padding(Unit * 2);
      Result = false;

      var monospace = new Font(FontFamilies.Monospace, SystemFonts.Default().Size);
      rows.Font = monospace;
      skipped.Font = monospace;

      formats = new RadioButtonList
      {
        Orientation = Orientation.Vertical,
        Spacing = new Size(Unit, Unit / 2),
        DataStore = parse.Formats.Select(f => PasteOutputs.Describe(parse, f)).ToList(),
        SelectedIndex = parse.Formats.Count > 0 ? 0 : -1,
      };
      formats.SelectedIndexChanged += (sender, e) => Show();

      detected.Text = parse.Detected.HasValue
        ? "Detected: " + PasteOutputs.Describe(parse, parse.Detected.Value) + (parse.Header != null ? ", with the header row \"" + parse.Header + "\"" : string.Empty)
        : "The clipboard holds no text.";

      pasteButton.Click += (sender, e) => Close(true);
      var cancel = new Button { Text = "Cancel" };
      cancel.Click += (sender, e) => Close(false);
      DefaultButton = pasteButton;
      AbortButton = cancel;

      Label Heading(string text) => new Label { Text = text, Font = SystemFonts.Bold() };

      var layout = new TableLayout { Spacing = new Size(0, Unit) };
      layout.Rows.Add(new TableRow(detected));
      layout.Rows.Add(new TableRow(Heading("Paste as")));
      layout.Rows.Add(new TableRow(formats));
      layout.Rows.Add(new TableRow(count));
      layout.Rows.Add(new TableRow(Heading("First rows")));
      layout.Rows.Add(new TableRow(rows));
      layout.Rows.Add(new TableRow(Heading("Skipped lines")));
      layout.Rows.Add(new TableRow(skipped) { ScaleHeight = true });
      layout.Rows.Add(new TableRow(new TableLayout { Spacing = new Size(Unit, 0), Rows = { new TableRow(null, pasteButton, cancel) } }));
      Content = layout;
      Show();
    }

    /// <summary>The format chosen, or null when the clipboard offers none.</summary>
    public PasteFormat? SelectedFormat => formats.SelectedIndex >= 0 && formats.SelectedIndex < parse.Formats.Count
      ? parse.Formats[formats.SelectedIndex]
      : (PasteFormat?)null;

    /// <summary>Chooses a format, as a click on it does.</summary>
    public bool Select(PasteFormat format)
    {
      int index = parse.Formats.ToList().IndexOf(format);
      if (index < 0)
        return false;
      formats.SelectedIndex = index;
      Show();
      return true;
    }

    /// <summary>What the dialog shows, as JSON, for the test suites.</summary>
    public string DescribeState() => JsonSerializer.Serialize(new Dictionary<string, object>
    {
      { "detected", detected.Text },
      { "format", SelectedFormat?.ToString() ?? string.Empty },
      { "formats", parse.Formats.Select(f => f.ToString()).ToList() },
      { "count", count.Text },
      { "rows", rows.Text },
      { "skipped", skipped.Text },
      { "pasteEnabled", pasteButton.Enabled },
    });

    void Show()
    {
      var format = SelectedFormat;
      pasteButton.Enabled = format.HasValue && parse.CountFor(format.Value) > 0;
      if (!format.HasValue)
      {
        count.Text = string.Empty;
        rows.Text = string.Empty;
        skipped.Text = string.Empty;
        return;
      }
      int n = parse.CountFor(format.Value);
      count.Text = format.Value == PasteFormat.Points || format.Value == PasteFormat.Layers
        ? n + (n == 1 ? " item" : " items")
        : (format.Value == PasteFormat.Polyline || format.Value == PasteFormat.Curve ? "1 curve through " + parse.Points.Count + " points" : "1 item");
      rows.Text = string.Join("\n", parse.FirstRows(format.Value));
      var skip = parse.SkippedFor(format.Value);
      skipped.Text = skip.Count == 0 ? "None" : string.Join("\n", skip.Select(s => s.ToString() + "   (" + s.Text + ")"));
    }
  }
}
