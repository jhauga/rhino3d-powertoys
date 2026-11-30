using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RhinoPowerToys.Core.Rename
{
  /// <summary>
  /// PowerRename's text formatting. Title case and Capitalize Every Word lower the whole name
  /// first, then capitalize words. Words are separated by spaces, tabs, underscores, hyphens
  /// and periods.
  /// </summary>
  public static class TextFormatting
  {
    /// <summary>Words Title case leaves in lower case, unless the word comes first.</summary>
    static readonly HashSet<string> smallWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
      "a", "an", "and", "as", "at", "but", "by", "for", "in", "nor", "of", "on", "or", "the", "to", "up",
    };

    public static IReadOnlyCollection<string> SmallWords => smallWords;

    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static bool IsSeparator(char c) => char.IsWhiteSpace(c) || c == '_' || c == '-' || c == '.';

    public static string Apply(string text, TextFormat format)
    {
      text = text ?? string.Empty;
      switch (format)
      {
        case TextFormat.Lower:
          return text.ToLower(Culture);
        case TextFormat.Upper:
          return text.ToUpper(Culture);
        case TextFormat.Title:
          return CapitalizeWords(text.ToLower(Culture), skipSmallWords: true);
        case TextFormat.Capitalize:
          return CapitalizeWords(text.ToLower(Culture), skipSmallWords: false);
        default:
          return text;
      }
    }

    static string CapitalizeWords(string text, bool skipSmallWords)
    {
      var result = new StringBuilder(text.Length);
      int i = 0;
      bool first = true;
      while (i < text.Length)
      {
        if (IsSeparator(text[i]))
        {
          result.Append(text[i]);
          i++;
          continue;
        }
        int start = i;
        while (i < text.Length && !IsSeparator(text[i]))
          i++;
        var word = text.Substring(start, i - start);
        bool keepLower = skipSmallWords && !first && smallWords.Contains(word);
        result.Append(keepLower ? word : char.ToUpper(word[0], Culture) + word.Substring(1));
        first = false;
      }
      return result.ToString();
    }
  }
}
