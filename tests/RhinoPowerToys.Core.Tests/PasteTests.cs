using System.Linq;
using RhinoPowerToys.Core.Paste;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class ClipboardParserTests
  {
    static bool Valid(string name) => name.Length > 0 && name.Trim() == name && "([{".IndexOf(name[0]) < 0;

    static PasteParse Parse(string text) => ClipboardParser.Parse(text, Valid);

    [Fact]
    public void Comma_separated_points()
    {
      var p = Parse("1,2,3\n4,5,6\n7.5,-8,9e1");
      Assert.Equal(PasteFormat.Points, p.Detected);
      Assert.Equal(new[] { PasteFormat.Points, PasteFormat.Polyline, PasteFormat.Curve, PasteFormat.Text }, p.Formats);
      Assert.Equal(3, p.Points.Count);
      Assert.Equal(7.5, p.Points[2].X);
      Assert.Equal(-8, p.Points[2].Y);
      Assert.Equal(90, p.Points[2].Z);
      Assert.Empty(p.SkippedPointLines);
    }

    [Theory]
    [InlineData("1 2 3\n4 5 6")]
    [InlineData("1\t2\t3\n4\t5\t6")]
    [InlineData("1, 2, 3\n4 ,5\t,6")]
    [InlineData("1;2;3\r\n4;5;6\r\n")]
    public void Spaces_tabs_semicolons_and_mixed_separators(string text)
    {
      var p = Parse(text);
      Assert.Equal(2, p.Points.Count);
      Assert.Equal(6, p.Points[1].Z);
    }

    [Fact]
    public void Two_values_mean_z_is_zero()
    {
      var p = Parse("1,2\n3,4");
      Assert.Equal(0, p.Points[0].Z);
      Assert.Equal(4, p.Points[1].Y);
    }

    [Fact]
    public void A_header_row_is_read_and_not_counted()
    {
      var p = Parse("x,y,z\n1,2,3\n4,5,6");
      Assert.Equal("x,y,z", p.Header);
      Assert.Equal(2, p.Points.Count);
      Assert.Empty(p.SkippedPointLines);
      Assert.Equal(PasteFormat.Points, p.Detected);
    }

    [Fact]
    public void Malformed_lines_are_skipped_with_their_line_numbers_and_reasons()
    {
      var p = Parse("1,2,3\n\nabc,4\n5\n6,7,8,9\n10,11");
      Assert.Equal(2, p.Points.Count);
      Assert.Equal(new[] { 3, 4, 5 }, p.SkippedPointLines.Select(s => s.Line).ToArray());
      Assert.Contains("not a number: \"abc\"", p.SkippedPointLines[0].Reason);
      Assert.Equal("expected 2 or 3 numbers, found 1", p.SkippedPointLines[1].Reason);
      Assert.Equal("expected 2 or 3 numbers, found 4", p.SkippedPointLines[2].Reason);
      Assert.Equal(6, p.Points[1].Line);
    }

    [Fact]
    public void A_decimal_comma_is_not_read_as_a_decimal_point()
    {
      // Decimal point only, in any culture: "1,5" is two numbers.
      var p = Parse("1,5");
      var point = Assert.Single(p.Points);
      Assert.Equal(1, point.X);
      Assert.Equal(5, p.Points[0].Y);
    }

    [Fact]
    public void One_point_gives_no_polyline_or_curve()
    {
      var p = Parse("1,2,3.5");
      Assert.Equal(new[] { PasteFormat.Points, PasteFormat.Text }, p.Formats);
      Assert.Equal(0, p.CountFor(PasteFormat.Polyline));
    }

    [Theory]
    [InlineData("#FF8800", unchecked((int)0xFFFF8800))]
    [InlineData("#f80", unchecked((int)0xFFFF8800))]
    [InlineData("255,136,0", unchecked((int)0xFFFF8800))]
    [InlineData("255 136 0", unchecked((int)0xFFFF8800))]
    public void Layer_colors(string text, int argb)
    {
      var p = Parse(text);
      Assert.Equal(argb, p.Color);
      Assert.Equal(PasteFormat.LayerColor, p.Detected);
      Assert.Equal("#FF8800", p.FirstRows(PasteFormat.LayerColor)[0]);
    }

    [Fact]
    public void Three_numbers_on_one_line_are_also_a_point()
    {
      var p = Parse("255,136,0");
      Assert.Contains(PasteFormat.Points, p.Formats);
    }

    [Theory]
    [InlineData("256,0,0")]
    [InlineData("#FF880")]
    [InlineData("1.5,2,3")]
    [InlineData("#FF8800\n#000000")]
    public void Not_a_color(string text)
    {
      Assert.Null(Parse(text).Color);
    }

    [Fact]
    public void Layer_paths_with_nesting()
    {
      var p = Parse("Site\nSite::Trees\nSite::Paths::Gravel\nSite::Trees");
      Assert.Equal(PasteFormat.Layers, p.Detected);
      Assert.Equal(new[] { "Site", "Site::Trees", "Site::Paths::Gravel" }, p.LayerPaths);
      Assert.Equal(3, p.CountFor(PasteFormat.Layers));
    }

    [Fact]
    public void Spaces_around_levels_are_trimmed()
    {
      Assert.Equal(new[] { "Site::Trees" }, Parse("Site :: Trees").LayerPaths);
    }

    [Fact]
    public void Bad_layer_lines_are_skipped_with_reasons()
    {
      var p = Parse("Site\nSite::::Trees\n(draft)\nRoof");
      Assert.Equal(new[] { "Site", "Roof" }, p.LayerPaths);
      Assert.Equal(new[] { 2, 3 }, p.SkippedLayerLines.Select(s => s.Line).ToArray());
      Assert.Equal("an empty level between \"::\"", p.SkippedLayerLines[0].Reason);
      Assert.Contains("is not a valid layer name", p.SkippedLayerLines[1].Reason);
    }

    [Fact]
    public void A_single_line_of_words_is_text_first_then_a_layer()
    {
      var p = Parse("Hello world");
      Assert.Equal(new[] { PasteFormat.Text, PasteFormat.Layers }, p.Formats);
      Assert.Equal("Hello world", p.Text);
    }

    [Fact]
    public void A_single_path_is_layers_first()
    {
      Assert.Equal(PasteFormat.Layers, Parse("Site::Trees").Detected);
    }

    [Fact]
    public void Empty_text_offers_nothing()
    {
      var p = Parse("  \n ");
      Assert.Empty(p.Formats);
      Assert.Null(p.Detected);
    }

    [Fact]
    public void First_rows_show_at_most_five()
    {
      var p = Parse(string.Join("\n", Enumerable.Range(1, 9).Select(i => i + "," + i)));
      Assert.Equal(5, p.FirstRows(PasteFormat.Points).Count);
      Assert.Equal("1, 1, 0", p.FirstRows(PasteFormat.Points)[0]);
      Assert.Equal(9, p.CountFor(PasteFormat.Points));
    }
  }
}
