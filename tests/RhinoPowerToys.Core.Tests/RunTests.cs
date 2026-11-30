using System;
using System.Linq;
using RhinoPowerToys.Core.Run;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class FuzzyRankerTests
  {
    static RunItem Cmd(string name) => new RunItem(RunKind.Command, name);

    [Fact]
    public void Tiers_rank_exact_then_prefix_then_word_start_then_subsequence()
    {
      Assert.Equal(FuzzyRanker.Exact, FuzzyRanker.Score("line", "Line"));
      int prefix = FuzzyRanker.Score("lin", "Line");
      int wordStart = FuzzyRanker.Score("pl", "PolyLine");
      int subsequence = FuzzyRanker.Score("pyn", "PolyLine");
      Assert.True(prefix < FuzzyRanker.Exact && prefix > wordStart, "prefix " + prefix);
      Assert.True(wordStart > subsequence && subsequence > 0, "word " + wordStart + ", subsequence " + subsequence);
      Assert.Equal(0, FuzzyRanker.Score("xyz", "PolyLine"));
    }

    [Theory]
    [InlineData("zea", "ZoomExtentsAll", true)]
    [InlineData("zoomext", "ZoomExtents", true)]
    [InlineData("int", "Walls::Interior", true)]
    [InlineData("wi", "Walls::Interior", true)]
    [InlineData("l2", "Level 2", true)]
    [InlineData("l2", "Level2", true)]
    [InlineData("ze", "Size", false)]
    public void Word_starts(string query, string title, bool expected)
    {
      Assert.Equal(expected, FuzzyRanker.MatchesWordStarts(query, title));
    }

    [Fact]
    public void Subsequence_gaps_count_the_skipped_letters()
    {
      Assert.Equal(0, FuzzyRanker.SubsequenceGaps("abc", "abcd"));
      Assert.Equal(2, FuzzyRanker.SubsequenceGaps("ac", "abbc"));
      Assert.Equal(-1, FuzzyRanker.SubsequenceGaps("ca", "abc"));
    }

    [Fact]
    public void Rank_orders_results_and_keeps_at_most_max()
    {
      var items = new[] { Cmd("Polyline"), Cmd("Line"), Cmd("Lines"), Cmd("LineThroughPt"), Cmd("Circle") };
      var ranked = FuzzyRanker.Rank("line", items, null, 3);
      Assert.Equal(new[] { "Line", "Lines", "LineThroughPt" }, ranked.Select(m => m.Item.Title).ToArray());
    }

    [Fact]
    public void Usage_lifts_a_result_within_its_tier()
    {
      var items = new[] { Cmd("Lines"), Cmd("LineThroughPt") };
      var usage = new UsageCounts();
      for (int i = 0; i < 30; i++)
        usage.Use("Command:LineThroughPt");
      var ranked = FuzzyRanker.Rank("lin", items, usage);
      Assert.Equal("LineThroughPt", ranked[0].Item.Title);
      // But never above an exact match.
      var withExact = FuzzyRanker.Rank("lines", items.Concat(new[] { Cmd("LinesX") }), usage);
      Assert.Equal("Lines", withExact[0].Item.Title);
    }

    [Fact]
    public void Ties_go_to_the_shorter_title_then_alphabetical()
    {
      var ranked = FuzzyRanker.Rank("b", new[] { Cmd("Box"), Cmd("Bend"), Cmd("Bo") });
      Assert.Equal(new[] { "Bo", "Box", "Bend" }, ranked.Select(m => m.Item.Title).ToArray());
    }
  }

  public class RunQueryTests
  {
    [Theory]
    [InlineData(">line", "line", RunKind.Command)]
    [InlineData("> line", "line", RunKind.Command)]
    [InlineData("l walls", "walls", RunKind.Layer)]
    [InlineData("L walls", "walls", RunKind.Layer)]
    [InlineData("v top", "top", RunKind.NamedView)]
    [InlineData("b chair", "chair", RunKind.Block)]
    [InlineData("d shaded", "shaded", RunKind.DisplayMode)]
    public void Prefixes_pick_a_kind(string input, string text, RunKind kind)
    {
      var query = RunQuery.Parse(input);
      Assert.Equal(text, query.Text);
      Assert.Contains(kind, query.Kinds);
      Assert.False(query.IsMath);
    }

    [Fact]
    public void Command_prefix_includes_aliases()
    {
      Assert.Contains(RunKind.Alias, RunQuery.Parse(">rr").Kinds);
    }

    [Fact]
    public void Equals_is_math()
    {
      var query = RunQuery.Parse("=2*3");
      Assert.True(query.IsMath);
      Assert.Equal("2*3", query.Text);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("lines")]
    [InlineData("x y")]
    public void No_prefix_searches_everything(string input)
    {
      var query = RunQuery.Parse(input);
      Assert.Null(query.Kinds);
      Assert.False(query.IsMath);
      Assert.Equal(input, query.Text);
    }
  }

  public class MathExpressionTests
  {
    [Theory]
    [InlineData("1+2*3", 7)]
    [InlineData("(1+2)*3", 9)]
    [InlineData("2^3^2", 512)]
    [InlineData("-2^2", -4)]
    [InlineData("2^-1", 0.5)]
    [InlineData("--3", 3)]
    [InlineData("7%3", 1)]
    [InlineData("-7%3", 2)]
    [InlineData("10/4", 2.5)]
    [InlineData("1.5e3", 1500)]
    [InlineData(" 2 * ( 3 + 4 ) ", 14)]
    [InlineData("sqrt(16)+abs(-2)", 6)]
    [InlineData("round(2.5)", 3)]
    [InlineData("round(3.14159, 2)", 3.14)]
    [InlineData("floor(-1.5)+ceil(1.2)", 0)]
    [InlineData("min(4, 2, 8)+max(1, 9)", 11)]
    [InlineData("log(1000)", 3)]
    [InlineData("ln(e)", 1)]
    [InlineData("exp(0)", 1)]
    [InlineData("sin(pi/2)", 1)]
    [InlineData("cos(0)", 1)]
    [InlineData("tan(0)", 0)]
    [InlineData("asin(1)*2", Math.PI)]
    [InlineData("acos(1)", 0)]
    [InlineData("atan(1)*4", Math.PI)]
    [InlineData("PI", Math.PI)]
    public void Evaluates(string expression, double expected)
    {
      var result = MathExpression.Evaluate(expression);
      Assert.True(result.Ok, result.Error);
      Assert.Equal(expected, result.Value, 9);
    }

    [Fact]
    public void Angles_are_in_radians_as_in_Rhino()
    {
      // Rhino 8.37 takes sin(90) at a number prompt as 0.894, the sine of 90 radians.
      Assert.Equal(Math.Sin(90), MathExpression.Evaluate("sin(90)").Value, 12);
    }

    [Theory]
    [InlineData("", "Type an expression")]
    [InlineData("1+", "ends too early")]
    [InlineData("(1+2", "\")\" is missing")]
    [InlineData("2 3", "Unexpected")]
    [InlineData("foo(1)", "not a known function")]
    [InlineData("bar", "not a known name")]
    [InlineData("sqrt(1, 2)", "takes 1 argument")]
    [InlineData("1/0", "division by zero")]
    [InlineData("sqrt(-1)", "not a number")]
    [InlineData("1,5", "Unexpected")]
    public void Reports_errors(string expression, string message)
    {
      var result = MathExpression.Evaluate(expression);
      Assert.False(result.Ok);
      Assert.Contains(message, result.Error);
    }

    [Theory]
    [InlineData(0.1 + 0.2, "0.3")]
    [InlineData(1.0 / 3.0, "0.333333333333")]
    [InlineData(1500.0, "1500")]
    [InlineData(-0.0000000000001, "0")]
    public void Formats_for_the_clipboard(double value, string expected)
    {
      Assert.Equal(expected, MathResult.Format(value));
    }
  }

  public class UsageAndAliasTests
  {
    [Fact]
    public void Usage_counts_round_trip_and_keep_the_most_used()
    {
      var usage = new UsageCounts(limit: 3);
      foreach (var key in new[] { "a", "b", "b", "c", "c", "c", "d", "d", "d", "d" })
        usage.Use(key);
      Assert.Equal(3, usage.Count);
      Assert.Equal(0, usage.Get("a"));
      var loaded = UsageCounts.Load(usage.Save(), 3);
      Assert.Equal(4, loaded.Get("d"));
      Assert.Equal(3, loaded.Get("c"));
      Assert.Equal(2, loaded.Get("b"));
    }

    [Fact]
    public void Usage_ignores_bad_lines()
    {
      var loaded = UsageCounts.Load(new[] { "x", "0\tzero", "-1\tneg", "3\tkept", null });
      Assert.Equal(1, loaded.Count);
      Assert.Equal(3, loaded.Get("kept"));
    }

    [Fact]
    public void The_alias_offered_is_the_first_free_one()
    {
      Assert.Equal("rr", AliasChooser.Choose(n => false));
      Assert.Equal("rrun", AliasChooser.Choose(n => n == "rr"));
      Assert.Equal("rru", AliasChooser.Choose(n => n != "rru"));
      Assert.Null(AliasChooser.Choose(n => true));
    }
  }
}
