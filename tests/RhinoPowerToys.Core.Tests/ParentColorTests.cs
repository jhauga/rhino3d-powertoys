using System;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Layers;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class ParentColorRuleTests
  {
    const int Black = unchecked((int)0xFF000000);
    const int Red = unchecked((int)0xFFFF0000);
    const int Green = unchecked((int)0xFF008000);
    const int Orange = unchecked((int)0xFFFFA500);
    const int Blue = unchecked((int)0xFF0000FF);

    [Fact]
    public void A_default_colored_sublayer_takes_the_parent_color()
    {
      var r = ParentColorRule.Decide(Black, Black, Black, Black, Red, Green, copyPrintColor: false, overrideOwnColors: false);
      Assert.True(r.ChangeColor);
      Assert.Equal(Red, r.Color);
      Assert.False(r.ChangePrintColor);
    }

    [Fact]
    public void The_print_color_follows_only_when_asked()
    {
      var r = ParentColorRule.Decide(Black, Black, Black, Black, Red, Green, copyPrintColor: true, overrideOwnColors: false);
      Assert.True(r.ChangeColor);
      Assert.True(r.ChangePrintColor);
      Assert.Equal(Green, r.PrintColor);
    }

    [Fact]
    public void A_sublayer_with_its_own_color_keeps_it()
    {
      var r = ParentColorRule.Decide(Orange, Orange, Black, Black, Red, Green, copyPrintColor: true, overrideOwnColors: false);
      Assert.False(r.Changes);
    }

    [Fact]
    public void Override_gives_even_an_own_color_the_parent_color()
    {
      var r = ParentColorRule.Decide(Orange, Blue, Black, Black, Red, Green, copyPrintColor: true, overrideOwnColors: true);
      Assert.True(r.ChangeColor);
      Assert.Equal(Red, r.Color);
      Assert.True(r.ChangePrintColor);
      Assert.Equal(Green, r.PrintColor);
    }

    [Fact]
    public void A_custom_print_color_is_kept_without_override()
    {
      var r = ParentColorRule.Decide(Black, Blue, Black, Black, Red, Green, copyPrintColor: true, overrideOwnColors: false);
      Assert.True(r.ChangeColor);
      Assert.False(r.ChangePrintColor);
    }

    [Fact]
    public void Nothing_changes_when_the_colors_already_match()
    {
      var r = ParentColorRule.Decide(Black, Black, Black, Black, Black, Black, copyPrintColor: true, overrideOwnColors: false);
      Assert.False(r.Changes);
    }

    [Fact]
    public void Alpha_is_ignored_when_comparing()
    {
      Assert.True(ParentColorRule.SameRgb(0x00FF0000, Red));
      Assert.False(ParentColorRule.SameRgb(Red, Green));
    }
  }

  public class CommandSkipTrackerTests
  {
    static readonly Guid Import = Guid.NewGuid();
    static readonly Guid Layer = Guid.NewGuid();
    static readonly Guid Script = Guid.NewGuid();

    [Fact]
    public void A_skipped_command_is_active_until_it_ends()
    {
      var tracker = new CommandSkipTracker(new[] { "Import", "Paste" });
      Assert.False(tracker.Active);
      tracker.Begin(Import, "Import");
      Assert.True(tracker.Active);
      tracker.End(Import, "Import");
      Assert.False(tracker.Active);
      Assert.Equal(0, tracker.Depth);
    }

    [Fact]
    public void Other_commands_are_not_skipped()
    {
      var tracker = new CommandSkipTracker(new[] { "Import" });
      tracker.Begin(Layer, "Layer");
      Assert.False(tracker.Active);
      Assert.Equal(1, tracker.Depth);
    }

    [Fact]
    public void Nesting_counts_and_names_ignore_case()
    {
      var tracker = new CommandSkipTracker(new[] { "Import" });
      tracker.Begin(Script, "RunPythonScript");
      tracker.Begin(Import, "import");
      Assert.True(tracker.Active);
      tracker.End(Import, "import");
      Assert.False(tracker.Active);
      tracker.End(Script, "RunPythonScript");
      Assert.Equal(0, tracker.Depth);
    }

    [Fact]
    public void Ending_an_outer_command_ends_the_ones_above_it()
    {
      var tracker = new CommandSkipTracker(new[] { "Import" });
      tracker.Begin(Script, "RunPythonScript");
      tracker.Begin(Import, "Import");
      tracker.End(Script, "RunPythonScript");
      Assert.False(tracker.Active);
      Assert.Equal(0, tracker.Depth);
    }

    [Fact]
    public void An_end_without_a_begin_is_ignored()
    {
      var tracker = new CommandSkipTracker(new[] { "Import" });
      tracker.Begin(Layer, "Layer");
      tracker.End(Import, "Import");
      Assert.Equal(1, tracker.Depth);
      Assert.False(tracker.Active);
    }

    [Fact]
    public void Without_an_id_the_name_matches()
    {
      var tracker = new CommandSkipTracker(new[] { "Paste" });
      tracker.Begin(Guid.Empty, "Paste");
      Assert.True(tracker.Active);
      tracker.End(Guid.Empty, "Paste");
      Assert.False(tracker.Active);
    }
  }
}
