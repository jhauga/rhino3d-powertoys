using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace RhinoPowerToys.Core.Paste
{
  /// <summary>What clipboard text can become.</summary>
  public enum PasteFormat
  {
    Points,
    Polyline,
    Curve,
    Text,
    LayerColor,
    Layers,
  }

  /// <summary>A point read from one line.</summary>
  public readonly struct PastePoint
  {
    public PastePoint(double x, double y, double z, int line)
    {
      X = x;
      Y = y;
      Z = z;
      Line = line;
    }

    public double X { get; }

    public double Y { get; }

    public double Z { get; }

    /// <summary>1-based line number in the clipboard text.</summary>
    public int Line { get; }

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}, {1}, {2}", X, Y, Z);
  }

  /// <summary>A line left out, with its 1-based number and the reason.</summary>
  public readonly struct SkippedLine
  {
    public SkippedLine(int line, string text, string reason)
    {
      Line = line;
      Text = text;
      Reason = reason;
    }

    public int Line { get; }

    public string Text { get; }

    public string Reason { get; }

    public override string ToString() => "line " + Line + ": " + Reason;
  }

  /// <summary>Everything the parser read from the clipboard text.</summary>
  public sealed class PasteParse
  {
    internal PasteParse() { }

    /// <summary>The formats the text can become, most likely first.</summary>
    public IReadOnlyList<PasteFormat> Formats { get; internal set; } = new PasteFormat[0];

    /// <summary>The most likely format, or null for empty text.</summary>
    public PasteFormat? Detected => Formats.Count > 0 ? Formats[0] : (PasteFormat?)null;

    public string Text { get; internal set; } = string.Empty;

    public IReadOnlyList<PastePoint> Points { get; internal set; } = new PastePoint[0];

    /// <summary>Lines that are not points, when the text reads as points.</summary>
    public IReadOnlyList<SkippedLine> SkippedPointLines { get; internal set; } = new SkippedLine[0];

    /// <summary>The header row, when the first line names the columns.</summary>
    public string Header { get; internal set; }

    /// <summary>ARGB of the color, when the text is one color.</summary>
    public int? Color { get; internal set; }

    /// <summary>Layer paths, one per line, "::" between levels.</summary>
    public IReadOnlyList<string> LayerPaths { get; internal set; } = new string[0];

    public IReadOnlyList<SkippedLine> SkippedLayerLines { get; internal set; } = new SkippedLine[0];

    /// <summary>The lines left out for a format.</summary>
    public IReadOnlyList<SkippedLine> SkippedFor(PasteFormat format)
    {
      switch (format)
      {
        case PasteFormat.Points:
        case PasteFormat.Polyline:
        case PasteFormat.Curve:
          return SkippedPointLines;
        case PasteFormat.Layers:
          return SkippedLayerLines;
        default:
          return new SkippedLine[0];
      }
    }

    /// <summary>How many things a format would make.</summary>
    public int CountFor(PasteFormat format)
    {
      switch (format)
      {
        case PasteFormat.Points:
          return Points.Count;
        case PasteFormat.Polyline:
        case PasteFormat.Curve:
          return Points.Count >= 2 ? 1 : 0;
        case PasteFormat.Text:
          return Text.Length > 0 ? 1 : 0;
        case PasteFormat.LayerColor:
          return Color.HasValue ? 1 : 0;
        case PasteFormat.Layers:
          return LayerPaths.Count;
        default:
          return 0;
      }
    }

    /// <summary>The first rows a format reads, as the preview shows them.</summary>
    public IReadOnlyList<string> FirstRows(PasteFormat format, int count = 5)
    {
      switch (format)
      {
        case PasteFormat.Points:
        case PasteFormat.Polyline:
        case PasteFormat.Curve:
          return Points.Take(count).Select(p => p.ToString()).ToList();
        case PasteFormat.Layers:
          return LayerPaths.Take(count).ToList();
        case PasteFormat.LayerColor:
          return Color.HasValue ? new[] { ClipboardParser.ColorHex(Color.Value) } : new string[0];
        default:
          return Text.Replace("\r\n", "\n").Split('\n').Take(count).ToList();
      }
    }
  }

  /// <summary>
  /// Reads clipboard text for Advanced Paste. Numbers use a decimal point in any culture.
  /// <list type="bullet">
  /// <item>Points: one per line, values separated by commas, tabs, spaces or semicolons
  /// (x,y,z; x y z; CSV), an optional header row, two values meaning z = 0.</item>
  /// <item>A layer color: #RRGGBB, #RGB, or R,G,B from 0 to 255, on one line.</item>
  /// <item>Layers: one path per line, "::" between levels.</item>
  /// <item>Text: any text at all.</item>
  /// </list>
  /// </summary>
  public static class ClipboardParser
  {
    static readonly char[] Separators = { ',', '\t', ' ', ';' };
    static readonly Regex HexColor = new Regex(@"^#(?<hex>[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3})$", RegexOptions.CultureInvariant);

    /// <param name="isValidLayerName">Rhino's own check for one level of a layer path.</param>
    public static PasteParse Parse(string text, Func<string, bool> isValidLayerName = null)
    {
      var result = new PasteParse();
      text = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
      var trimmedText = text.Trim();
      result.Text = trimmedText;
      if (trimmedText.Length == 0)
        return result;

      var lines = text.Split('\n');
      ReadPoints(lines, result);
      ReadLayers(lines, result, isValidLayerName ?? (name => !string.IsNullOrWhiteSpace(name) && name.Trim() == name));
      result.Color = ReadColor(trimmedText);

      var formats = new List<PasteFormat>();
      int contentLines = lines.Count(l => l.Trim().Length > 0) - (result.Header != null ? 1 : 0);
      bool mostlyPoints = result.Points.Count > 0 && result.Points.Count * 2 >= Math.Max(1, contentLines);
      bool singleLine = lines.Count(l => l.Trim().Length > 0) == 1;
      bool colorFirst = result.Color.HasValue && (trimmedText.StartsWith("#", StringComparison.Ordinal) || singleLine);

      if (colorFirst)
        formats.Add(PasteFormat.LayerColor);
      if (mostlyPoints)
      {
        formats.Add(PasteFormat.Points);
        if (result.Points.Count >= 2)
        {
          formats.Add(PasteFormat.Polyline);
          formats.Add(PasteFormat.Curve);
        }
      }
      bool looksLikeLayers = result.LayerPaths.Count > 0 && !mostlyPoints && !colorFirst;
      if (looksLikeLayers && (trimmedText.Contains("::") || !singleLine))
        formats.Add(PasteFormat.Layers);
      formats.Add(PasteFormat.Text);
      if (looksLikeLayers && !formats.Contains(PasteFormat.Layers))
        formats.Add(PasteFormat.Layers);
      result.Formats = formats;
      return result;
    }

    static void ReadPoints(string[] lines, PasteParse result)
    {
      var points = new List<PastePoint>();
      var skipped = new List<SkippedLine>();
      bool seenContent = false;
      for (int i = 0; i < lines.Length; i++)
      {
        var line = lines[i].Trim();
        if (line.Length == 0)
          continue;
        var tokens = line.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var numbers = new List<double>();
        bool allNumbers = true;
        bool anyNumber = false;
        foreach (var token in tokens)
        {
          if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !double.IsNaN(value) && !double.IsInfinity(value))
          {
            numbers.Add(value);
            anyNumber = true;
          }
          else
          {
            allNumbers = false;
          }
        }

        if (!seenContent && !anyNumber && tokens.Length >= 2 && tokens.Length <= 3)
        {
          // A header row such as "x,y,z" or "X Y".
          result.Header = line;
          seenContent = true;
          continue;
        }
        seenContent = true;

        if (!allNumbers)
          skipped.Add(new SkippedLine(i + 1, line, "not a number: \"" + tokens.First(t => !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) + "\""));
        else if (numbers.Count == 2)
          points.Add(new PastePoint(numbers[0], numbers[1], 0, i + 1));
        else if (numbers.Count == 3)
          points.Add(new PastePoint(numbers[0], numbers[1], numbers[2], i + 1));
        else
          skipped.Add(new SkippedLine(i + 1, line, "expected 2 or 3 numbers, found " + numbers.Count));
      }
      result.Points = points;
      result.SkippedPointLines = skipped;
    }

    static void ReadLayers(string[] lines, PasteParse result, Func<string, bool> isValidName)
    {
      var paths = new List<string>();
      var skipped = new List<SkippedLine>();
      var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      for (int i = 0; i < lines.Length; i++)
      {
        var line = lines[i].Trim();
        if (line.Length == 0)
          continue;
        var parts = line.Split(new[] { "::" }, StringSplitOptions.None).Select(p => p.Trim()).ToList();
        var bad = parts.FirstOrDefault(p => p.Length == 0 || !isValidName(p));
        if (bad != null)
        {
          skipped.Add(new SkippedLine(i + 1, line, bad.Length == 0 ? "an empty level between \"::\"" : "\"" + bad + "\" is not a valid layer name"));
          continue;
        }
        var path = string.Join("::", parts);
        if (seen.Add(path))
          paths.Add(path);
      }
      result.LayerPaths = paths;
      result.SkippedLayerLines = skipped;
    }

    static int? ReadColor(string text)
    {
      if (text.IndexOf('\n') >= 0)
        return null;
      var hex = HexColor.Match(text);
      if (hex.Success)
      {
        var digits = hex.Groups["hex"].Value;
        if (digits.Length == 3)
          digits = string.Concat(digits.Select(c => new string(c, 2)));
        int rgb = int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return unchecked((int)0xFF000000) | rgb;
      }
      var parts = text.Split(new[] { ',', ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries);
      if (parts.Length == 3 && parts.All(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= 255))
      {
        var v = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return unchecked((int)0xFF000000) | (v[0] << 16) | (v[1] << 8) | v[2];
      }
      return null;
    }

    public static string ColorHex(int argb) => "#" + ((argb >> 16) & 0xFF).ToString("X2") + ((argb >> 8) & 0xFF).ToString("X2") + (argb & 0xFF).ToString("X2");
  }
}
