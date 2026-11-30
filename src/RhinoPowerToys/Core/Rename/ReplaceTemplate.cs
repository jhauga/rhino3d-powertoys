using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RhinoPowerToys.Core.Rename
{
  public enum TemplatePartKind
  {
    Literal,
    Group,
    NamedGroup,
    Enumeration,
    RandomAlnum,
    RandomAlpha,
    RandomDigit,
    Uuid,
    Date,
    LayerToken,
  }

  /// <summary>One piece of a parsed Replace with text.</summary>
  public sealed class TemplatePart
  {
    public TemplatePartKind Kind { get; internal set; }

    /// <summary>The literal text, the token (such as $YYYY), or the group name.</summary>
    public string Text { get; internal set; } = string.Empty;

    public int Group { get; internal set; }

    public int Start { get; internal set; }

    public int Increment { get; internal set; } = 1;

    public int Padding { get; internal set; }

    public int Length { get; internal set; }
  }

  /// <summary>What a placeholder needs to know about the layer being renamed.</summary>
  public sealed class TemplateItem
  {
    /// <summary>0 for the first layer that is renamed, 1 for the next, and so on.</summary>
    public int Index { get; set; }

    public DateTime Now { get; set; }

    public IRandomSource Random { get; set; }

    public string Parent { get; set; } = string.Empty;

    public int Depth { get; set; }

    public int Objects { get; set; }

    public string Color { get; set; } = string.Empty;

    public string Linetype { get; set; } = string.Empty;
  }

  /// <summary>
  /// The Replace with text, parsed once. PowerRename's placeholders:
  /// <list type="bullet">
  /// <item><c>${}</c> and <c>${start=X;increment=X;padding=X}</c>, when Enumerate items is on;</item>
  /// <item><c>${rstringalnum=X}</c>, <c>${rstringalpha=X}</c>, <c>${rstringdigit=X}</c>, <c>${ruuidv4}</c>, when Random string values is on;</item>
  /// <item><c>$YYYY $YY $MM $DD $hh $mm $ss</c>, the moment of the rename;</item>
  /// <item><c>$PARENT $DEPTH $OBJECTS $COLOR $LINETYPE</c>, from the layer;</item>
  /// <item><c>$1</c>, <c>${name}</c>, regular expression groups, when regular expressions are on;</item>
  /// <item><c>$$</c>, a dollar sign.</item>
  /// </list>
  /// Anything else is kept as typed.
  /// </summary>
  public sealed class ReplaceTemplate
  {
    const string Alpha = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    const string Digits = "0123456789";

    static readonly string[] DateTokens = { "$YYYY", "$YY", "$MM", "$DD", "$hh", "$mm", "$ss" };
    static readonly string[] LayerTokens = { "$PARENT", "$DEPTH", "$OBJECTS", "$COLOR", "$LINETYPE" };
    static readonly string[] AllTokens = DateTokens.Concat(LayerTokens).OrderByDescending(t => t.Length).ToArray();
    static readonly Regex GroupName = new Regex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

    readonly List<TemplatePart> parts;

    ReplaceTemplate(List<TemplatePart> parts)
    {
      this.parts = parts;
    }

    public IReadOnlyList<TemplatePart> Parts => parts;

    public bool HasEnumeration => parts.Any(p => p.Kind == TemplatePartKind.Enumeration);

    public static ReplaceTemplate Parse(string text, bool regex, bool enumerate, bool random)
    {
      text = text ?? string.Empty;
      var result = new List<TemplatePart>();
      var literal = new StringBuilder();

      void Flush()
      {
        if (literal.Length > 0)
        {
          result.Add(new TemplatePart { Kind = TemplatePartKind.Literal, Text = literal.ToString() });
          literal.Clear();
        }
      }

      void Add(TemplatePart part)
      {
        Flush();
        result.Add(part);
      }

      int i = 0;
      while (i < text.Length)
      {
        char c = text[i];
        if (c != '$' || i + 1 >= text.Length)
        {
          literal.Append(c);
          i++;
          continue;
        }

        char next = text[i + 1];
        if (next == '$')
        {
          literal.Append('$');
          i += 2;
          continue;
        }

        if (next == '{')
        {
          int close = text.IndexOf('}', i + 2);
          if (close > 0)
          {
            var content = text.Substring(i + 2, close - i - 2);
            var part = ParseBraces(content, regex, enumerate, random);
            if (part != null)
            {
              Add(part);
              i = close + 1;
              continue;
            }
          }
          literal.Append(c);
          i++;
          continue;
        }

        var token = AllTokens.FirstOrDefault(t => string.CompareOrdinal(text, i, t, 0, t.Length) == 0);
        if (token != null)
        {
          bool isDate = DateTokens.Contains(token);
          Add(new TemplatePart { Kind = isDate ? TemplatePartKind.Date : TemplatePartKind.LayerToken, Text = token });
          i += token.Length;
          continue;
        }

        if (regex && char.IsDigit(next))
        {
          int end = i + 1;
          while (end < text.Length && end < i + 3 && char.IsDigit(text[end]))
            end++;
          Add(new TemplatePart
          {
            Kind = TemplatePartKind.Group,
            Group = int.Parse(text.Substring(i + 1, end - i - 1), CultureInfo.InvariantCulture),
            Text = text.Substring(i, end - i),
          });
          i = end;
          continue;
        }

        literal.Append(c);
        i++;
      }
      Flush();
      return new ReplaceTemplate(result);
    }

    static TemplatePart ParseBraces(string content, bool regex, bool enumerate, bool random)
    {
      var trimmed = content.Trim();
      if (enumerate && TryParseEnumeration(trimmed, out var start, out var increment, out var padding))
        return new TemplatePart { Kind = TemplatePartKind.Enumeration, Start = start, Increment = increment, Padding = padding, Text = "${" + content + "}" };

      if (random)
      {
        if (string.Equals(trimmed, "ruuidv4", StringComparison.OrdinalIgnoreCase))
          return new TemplatePart { Kind = TemplatePartKind.Uuid, Text = "${" + content + "}" };
        int eq = trimmed.IndexOf('=');
        if (eq > 0 && int.TryParse(trimmed.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) && length > 0)
        {
          var key = trimmed.Substring(0, eq).Trim().ToLowerInvariant();
          var kind = key == "rstringalnum" ? TemplatePartKind.RandomAlnum
            : key == "rstringalpha" ? TemplatePartKind.RandomAlpha
            : key == "rstringdigit" ? TemplatePartKind.RandomDigit
            : (TemplatePartKind?)null;
          if (kind.HasValue)
            return new TemplatePart { Kind = kind.Value, Length = length, Text = "${" + content + "}" };
        }
      }

      if (regex)
      {
        if (int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
          return new TemplatePart { Kind = TemplatePartKind.Group, Group = number, Text = "${" + content + "}" };
        if (GroupName.IsMatch(trimmed))
          return new TemplatePart { Kind = TemplatePartKind.NamedGroup, Text = trimmed };
      }
      return null;
    }

    /// <summary>
    /// "" or "start=X;increment=X;padding=X", keys in any order, each optional. Defaults:
    /// start 0, increment 1, padding 0.
    /// </summary>
    public static bool TryParseEnumeration(string content, out int start, out int increment, out int padding)
    {
      start = 0;
      increment = 1;
      padding = 0;
      if (string.IsNullOrWhiteSpace(content))
        return true;
      var seen = new HashSet<string>();
      foreach (var raw in content.Split(';'))
      {
        var pair = raw.Trim();
        if (pair.Length == 0)
          continue;
        int eq = pair.IndexOf('=');
        if (eq <= 0)
          return false;
        var key = pair.Substring(0, eq).Trim().ToLowerInvariant();
        if (!int.TryParse(pair.Substring(eq + 1).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
          return false;
        if (!seen.Add(key))
          return false;
        switch (key)
        {
          case "start":
            start = value;
            break;
          case "increment":
            increment = value;
            break;
          case "padding":
            if (value < 0)
              return false;
            padding = value;
            break;
          default:
            return false;
        }
      }
      return true;
    }

    /// <summary>
    /// Resolves everything that depends on the layer (enumeration, random strings, date and
    /// layer tokens) once per layer; what is left depends on each match.
    /// </summary>
    public IReadOnlyList<TemplatePart> ResolveFor(TemplateItem item)
    {
      var resolved = new List<TemplatePart>(parts.Count);
      foreach (var part in parts)
      {
        switch (part.Kind)
        {
          case TemplatePartKind.Group:
          case TemplatePartKind.NamedGroup:
          case TemplatePartKind.Literal:
            resolved.Add(part);
            break;
          default:
            resolved.Add(new TemplatePart { Kind = TemplatePartKind.Literal, Text = ValueOf(part, item) });
            break;
        }
      }
      return resolved;
    }

    /// <summary>The text for one match, from parts already resolved for its layer.</summary>
    public static string ExpandMatch(IReadOnlyList<TemplatePart> resolved, Match match)
    {
      var builder = new StringBuilder();
      foreach (var part in resolved)
      {
        switch (part.Kind)
        {
          case TemplatePartKind.Group:
            if (match != null && part.Group < match.Groups.Count)
              builder.Append(match.Groups[part.Group].Value);
            else
              builder.Append(part.Text);
            break;
          case TemplatePartKind.NamedGroup:
            var group = match?.Groups[part.Text];
            if (group != null && group.Success)
              builder.Append(group.Value);
            else if (group == null || !GroupExists(match, part.Text))
              builder.Append("${" + part.Text + "}");
            break;
          default:
            builder.Append(part.Text);
            break;
        }
      }
      return builder.ToString();
    }

    static bool GroupExists(Match match, string name)
    {
      if (match == null)
        return false;
      foreach (Group g in match.Groups)
        if (g.Name == name)
          return true;
      return false;
    }

    static string ValueOf(TemplatePart part, TemplateItem item)
    {
      var inv = CultureInfo.InvariantCulture;
      switch (part.Kind)
      {
        case TemplatePartKind.Enumeration:
          long value = part.Start + (long)part.Increment * item.Index;
          var digits = Math.Abs(value).ToString(inv).PadLeft(part.Padding, '0');
          return value < 0 ? "-" + digits : digits;
        case TemplatePartKind.RandomAlnum:
          return RandomText(item.Random, Alpha + Digits, part.Length);
        case TemplatePartKind.RandomAlpha:
          return RandomText(item.Random, Alpha, part.Length);
        case TemplatePartKind.RandomDigit:
          return RandomText(item.Random, Digits, part.Length);
        case TemplatePartKind.Uuid:
          return (item.Random?.NewGuid() ?? Guid.NewGuid()).ToString("D");
        case TemplatePartKind.Date:
          var now = item.Now;
          switch (part.Text)
          {
            case "$YYYY": return now.Year.ToString("0000", inv);
            case "$YY": return (now.Year % 100).ToString("00", inv);
            case "$MM": return now.Month.ToString("00", inv);
            case "$DD": return now.Day.ToString("00", inv);
            case "$hh": return now.Hour.ToString("00", inv);
            case "$mm": return now.Minute.ToString("00", inv);
            default: return now.Second.ToString("00", inv);
          }
        case TemplatePartKind.LayerToken:
          switch (part.Text)
          {
            case "$PARENT": return item.Parent ?? string.Empty;
            case "$DEPTH": return item.Depth.ToString(inv);
            case "$OBJECTS": return item.Objects.ToString(inv);
            case "$COLOR": return item.Color ?? string.Empty;
            default: return item.Linetype ?? string.Empty;
          }
        default:
          return part.Text;
      }
    }

    static string RandomText(IRandomSource random, string alphabet, int length)
    {
      var builder = new StringBuilder(length);
      for (int i = 0; i < length; i++)
        builder.Append(alphabet[random == null ? 0 : random.Next(alphabet.Length)]);
      return builder.ToString();
    }
  }
}
