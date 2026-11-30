using System;
using System.Collections.Generic;
using System.Linq;

namespace RhinoPowerToys.Core.Run
{
  /// <summary>
  /// Ranks Rhino Run results: an exact match first, then a prefix, then a match at the start
  /// of words (including initials, "zea" for ZoomExtentsAll), then the letters in order with
  /// gaps. Within a tier, results used more often rank higher, then shorter titles, then
  /// alphabetical order.
  /// </summary>
  public static class FuzzyRanker
  {
    public const int Exact = 1000;
    public const int Prefix = 800;
    public const int WordStart = 600;
    public const int Subsequence = 300;

    /// <summary>The score of one title for a query, or 0 when it does not match.</summary>
    public static int Score(string query, string title)
    {
      if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(title))
        return 0;
      var q = query.Trim();
      if (q.Length == 0)
        return 0;
      if (string.Equals(title, q, StringComparison.OrdinalIgnoreCase))
        return Exact;
      if (title.StartsWith(q, StringComparison.OrdinalIgnoreCase))
        return Prefix - Math.Min(100, title.Length - q.Length);
      if (MatchesWordStarts(q, title))
        return WordStart - Math.Min(100, title.Length);
      int gaps = SubsequenceGaps(q, title);
      if (gaps >= 0)
        return Math.Max(1, Subsequence - Math.Min(250, gaps * 10 + title.Length));
      return 0;
    }

    /// <summary>The matching items, best first, at most max of them.</summary>
    public static IReadOnlyList<RunMatch> Rank(string query, IEnumerable<RunItem> items, UsageCounts usage = null, int max = 12)
    {
      var matches = new List<RunMatch>();
      foreach (var item in items)
      {
        int score = Score(query, item.Title);
        if (score <= 0)
          continue;
        int used = usage?.Get(item.Key) ?? 0;
        // Use lifts a result within its tier, never past the tier above.
        score += Math.Min(used, 50) * 2;
        matches.Add(new RunMatch(item, score));
      }
      return matches
        .OrderByDescending(m => m.Score)
        .ThenBy(m => m.Item.Title.Length)
        .ThenBy(m => m.Item.Title, StringComparer.OrdinalIgnoreCase)
        .Take(Math.Max(1, max))
        .ToList();
    }

    /// <summary>
    /// The query's letters match the starts of words in order: words split at spaces,
    /// punctuation, "::" and lower-to-upper case changes. Each word may give several
    /// letters ("zoomext" for ZoomExtents) or one ("ze").
    /// </summary>
    public static bool MatchesWordStarts(string query, string title)
    {
      var words = Words(title);
      if (words.Count == 0)
        return false;
      return Match(query.ToLowerInvariant().Replace(" ", string.Empty), 0, words, 0);
    }

    static bool Match(string q, int qi, List<string> words, int wi)
    {
      if (qi == q.Length)
        return true;
      if (wi == words.Count)
        return false;
      var word = words[wi].ToLowerInvariant();
      // Take 1..n letters from the start of this word, or skip the word.
      for (int take = Math.Min(word.Length, q.Length - qi); take >= 1; take--)
      {
        if (string.CompareOrdinal(word, 0, q, qi, take) == 0 && Match(q, qi + take, words, wi + 1))
          return true;
      }
      return Match(q, qi, words, wi + 1);
    }

    static List<string> Words(string title)
    {
      var words = new List<string>();
      int start = -1;
      for (int i = 0; i < title.Length; i++)
      {
        char c = title[i];
        bool separator = !char.IsLetterOrDigit(c);
        bool upperAfterLower = i > 0 && char.IsUpper(c) && char.IsLower(title[i - 1]);
        bool digitAfterLetter = i > 0 && char.IsDigit(c) && char.IsLetter(title[i - 1]);
        if (separator)
        {
          if (start >= 0)
            words.Add(title.Substring(start, i - start));
          start = -1;
          continue;
        }
        if ((upperAfterLower || digitAfterLetter) && start >= 0)
        {
          words.Add(title.Substring(start, i - start));
          start = i;
          continue;
        }
        if (start < 0)
          start = i;
      }
      if (start >= 0)
        words.Add(title.Substring(start));
      return words;
    }

    /// <summary>How many letters lie between the query's letters, or -1 when they are not all there in order.</summary>
    public static int SubsequenceGaps(string query, string title)
    {
      int qi = 0;
      int gaps = 0;
      int last = -1;
      var q = query.Replace(" ", string.Empty);
      for (int i = 0; i < title.Length && qi < q.Length; i++)
      {
        if (char.ToLowerInvariant(title[i]) == char.ToLowerInvariant(q[qi]))
        {
          if (last >= 0)
            gaps += i - last - 1;
          last = i;
          qi++;
        }
      }
      return qi == q.Length ? gaps : -1;
    }
  }
}
