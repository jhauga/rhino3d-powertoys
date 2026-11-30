using System;
using System.Collections.Generic;
using System.Linq;
using RhinoPowerToys.Core.Rename;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  sealed class FixedClock : IClock
  {
    public DateTime Now { get; set; } = new DateTime(2026, 3, 4, 5, 6, 7);
  }

  /// <summary>Counts up: 0, 1, 2 ... modulo the alphabet, so random text is predictable.</summary>
  sealed class CountingRandom : IRandomSource
  {
    int next;

    public int Next(int maxExclusive) => next++ % maxExclusive;

    public Guid NewGuid() => new Guid("12345678-90ab-cdef-1234-567890abcdef");
  }

  /// <summary>
  /// A small layer tree in the Layers panel's order:
  /// Site { Trees, Paths }, Building { Walls { Interior }, Roof }, Notes.
  /// </summary>
  sealed class Tree
  {
    public readonly Dictionary<string, RenameRow> Rows = new Dictionary<string, RenameRow>();
    public readonly List<RenameRow> Ordered = new List<RenameRow>();

    public Tree()
    {
      Add("Site", null, 0, 4, "#FF0000", "Continuous");
      Add("Trees", "Site", 1, 12, "#00FF00", "Dashed");
      Add("Paths", "Site", 1, 3, "#0000FF", "Continuous");
      Add("Building", null, 0, 0, "#808080", "Continuous");
      Add("Walls", "Building", 1, 7, "#FFFFFF", "Hidden");
      Add("Interior", "Walls", 2, 2, "#000000", "Continuous");
      Add("Roof", "Building", 1, 1, "#800000", "Continuous");
      Add("Notes", null, 0, 0, "#000000", "Continuous");
    }

    public Tree(params (string Name, string Parent)[] layers)
    {
      foreach (var (name, parent) in layers)
        Add(name, parent, parent == null ? 0 : Rows[parent].Depth + 1, 0, "#000000", "Continuous");
    }

    public RenameRow Add(string name, string parent, int depth, int objects, string color, string linetype)
    {
      var key = parent == null ? name : parent + "/" + name;
      var row = new RenameRow(Guid.NewGuid(), parent == null ? Guid.Empty : Rows[parent].Id, name, depth, objects, color, linetype);
      Rows[name] = row;
      Rows[key] = row;
      Ordered.Add(row);
      return row;
    }

    public Guid Id(string name) => Rows[name].Id;
  }

  public class RenameEngineTests
  {
    static readonly FixedClock Clock = new FixedClock();

    // Rhino 8's rules, as Phase 4's probe found them.
    static bool RhinoValid(string name) =>
      !string.IsNullOrWhiteSpace(name) && name.Trim() == name && name.IndexOfAny(new[] { '\t', '\n', '\r' }) < 0
      && "([{".IndexOf(name[0]) < 0 && !name.Contains("::");

    static readonly RenameEngine Engine = new RenameEngine(RhinoValid, StringComparer.OrdinalIgnoreCase);

    static RenamePlan Plan(Tree tree, RenameOptions options, IEnumerable<string> selected = null, IEnumerable<string> excluded = null)
      => Engine.Plan(tree.Ordered, (selected ?? new string[0]).Select(tree.Id).ToList(), options,
        (excluded ?? new string[0]).Select(tree.Id).ToList(), Clock, new CountingRandom());

    static string NewName(RenamePlan plan, Tree tree, string name) => plan.Find(tree.Id(name)).NewName;

    static RenameOptions Options(string search, string replace) => new RenameOptions { Search = search, Replace = replace, Scope = RenameScope.All };

    [Fact]
    public void Plain_search_replaces_the_first_match_only_by_default()
    {
      var tree = new Tree(("aXbXc", null));
      var plan = Plan(tree, Options("X", "-"));
      Assert.Equal("a-bXc", NewName(plan, tree, "aXbXc"));
    }

    [Fact]
    public void Match_all_occurrences_replaces_every_match()
    {
      var tree = new Tree(("aXbXc", null));
      var options = Options("X", "-");
      options.MatchAll = true;
      Assert.Equal("a-b-c", NewName(Plan(tree, options), tree, "aXbXc"));
    }

    [Fact]
    public void Search_ignores_case_unless_case_sensitive()
    {
      var tree = new Tree(("Wall", null));
      Assert.Equal("Fence", NewName(Plan(tree, Options("wall", "Fence")), tree, "Wall"));
      var options = Options("wall", "Fence");
      options.CaseSensitive = true;
      var plan = Plan(tree, options);
      Assert.Equal("Wall", NewName(plan, tree, "Wall"));
      Assert.False(plan.Find(tree.Id("Wall")).Matched);
    }

    [Fact]
    public void Plain_search_treats_regex_characters_literally()
    {
      var tree = new Tree(("a.b", null), ("axb", null));
      var plan = Plan(tree, Options(".", "_"));
      Assert.Equal("a_b", NewName(plan, tree, "a.b"));
      Assert.Equal("axb", NewName(plan, tree, "axb"));
    }

    [Fact]
    public void Regex_capture_groups_are_used_in_the_replacement()
    {
      var tree = new Tree(("Level 2 Walls", null));
      var options = Options(@"Level (\d+) (\w+)", "$2 L$1");
      options.UseRegex = true;
      Assert.Equal("Walls L2", NewName(Plan(tree, options), tree, "Level 2 Walls"));
    }

    [Fact]
    public void Regex_named_groups_are_used_in_the_replacement()
    {
      var tree = new Tree(("Floor-03", null));
      var options = Options(@"(?<kind>\w+)-(?<n>\d+)", "${n}_${kind}");
      options.UseRegex = true;
      Assert.Equal("03_Floor", NewName(Plan(tree, options), tree, "Floor-03"));
    }

    [Fact]
    public void Without_regex_dollar_digits_stay_as_typed()
    {
      var tree = new Tree(("Wall", null));
      Assert.Equal("$1 Wall", NewName(Plan(tree, Options("Wall", "$1 Wall")), tree, "Wall"));
    }

    [Fact]
    public void A_double_dollar_is_one_dollar_sign()
    {
      var tree = new Tree(("Cost", null));
      Assert.Equal("$Cost", NewName(Plan(tree, Options("Cost", "$$Cost")), tree, "Cost"));
    }

    [Fact]
    public void An_invalid_regex_is_an_error_and_renames_nothing()
    {
      var tree = new Tree(("Wall", null));
      var options = Options("(", "x");
      options.UseRegex = true;
      var plan = Plan(tree, options);
      Assert.StartsWith("The regular expression is not valid", plan.Error);
      Assert.False(plan.CanApply);
      Assert.Empty(plan.Renames);
    }

    [Fact]
    public void Enumeration_counts_matched_layers_in_panel_order()
    {
      var tree = new Tree();
      var options = Options("^", "${} ");
      options.UseRegex = true;
      options.Enumerate = true;
      var plan = Plan(tree, options);
      var names = tree.Ordered.Select(r => plan.Find(r.Id).NewName).ToList();
      Assert.Equal(new[] { "0 Site", "1 Trees", "2 Paths", "3 Building", "4 Walls", "5 Interior", "6 Roof", "7 Notes" }, names);
    }

    [Theory]
    [InlineData("${start=10;increment=5;padding=3}", new[] { "010", "015", "020" })]
    [InlineData("${padding=2;start=1}", new[] { "01", "02", "03" })]
    [InlineData("${increment=-2}", new[] { "0", "-2", "-4" })]
    [InlineData("${start=-1;padding=2}", new[] { "-01", "00", "01" })]
    public void Enumeration_keys_in_any_order(string replace, string[] expected)
    {
      var tree = new Tree(("A", null), ("B", null), ("C", null));
      var options = Options(".+", replace);
      options.UseRegex = true;
      options.Enumerate = true;
      var plan = Plan(tree, options);
      Assert.Equal(expected, new[] { "A", "B", "C" }.Select(n => NewName(plan, tree, n)).ToArray());
    }

    [Fact]
    public void Enumeration_is_literal_when_its_checkbox_is_off()
    {
      var tree = new Tree(("A", null));
      var options = Options("A", "A${}");
      Assert.Equal("A${}", NewName(Plan(tree, options), tree, "A"));
    }

    [Fact]
    public void An_unknown_enumeration_key_is_literal()
    {
      Assert.False(ReplaceTemplate.TryParseEnumeration("step=2", out _, out _, out _));
      Assert.False(ReplaceTemplate.TryParseEnumeration("padding=-1", out _, out _, out _));
      Assert.False(ReplaceTemplate.TryParseEnumeration("start=1;start=2", out _, out _, out _));
      Assert.True(ReplaceTemplate.TryParseEnumeration(" start = 4 ; ", out var start, out _, out _));
      Assert.Equal(4, start);
    }

    [Fact]
    public void Excluded_and_unmatched_layers_do_not_use_a_number()
    {
      var tree = new Tree(("A", null), ("B", null), ("C", null), ("Other", null));
      var options = Options("^[ABC]$", "${start=1}_$0");
      options.UseRegex = true;
      options.Enumerate = true;
      var plan = Plan(tree, options, excluded: new[] { "B" });
      Assert.Equal("1_A", NewName(plan, tree, "A"));
      Assert.Equal("B", NewName(plan, tree, "B"));
      Assert.Equal("2_C", NewName(plan, tree, "C"));
      Assert.Equal("Other", NewName(plan, tree, "Other"));
    }

    [Fact]
    public void Random_strings_of_each_kind()
    {
      var tree = new Tree(("A", null));
      var options = Options("A", "${rstringalnum=3}-${rstringalpha=2}-${rstringdigit=4}-${ruuidv4}");
      options.RandomStrings = true;
      Assert.Equal("abc-de-5678-12345678-90ab-cdef-1234-567890abcdef", NewName(Plan(tree, options), tree, "A"));
    }

    [Fact]
    public void Random_strings_are_literal_when_their_checkbox_is_off()
    {
      var tree = new Tree(("A", null));
      Assert.Equal("${rstringdigit=2}", NewName(Plan(tree, Options("A", "${rstringdigit=2}")), tree, "A"));
    }

    [Fact]
    public void Date_and_time_tokens_use_the_moment_of_the_rename()
    {
      var tree = new Tree(("A", null));
      var plan = Plan(tree, Options("A", "$YYYY-$MM-$DD $hh.$mm.$ss $YY"));
      Assert.Equal("2026-03-04 05.06.07 26", NewName(plan, tree, "A"));
    }

    [Fact]
    public void Layer_tokens_come_from_the_layer()
    {
      var tree = new Tree();
      var plan = Plan(tree, Options("Interior", "$PARENT $DEPTH $OBJECTS $COLOR $LINETYPE"));
      Assert.Equal("Walls 2 2 #000000 Continuous", NewName(plan, tree, "Interior"));
      var top = Plan(tree, Options("Notes", "[$PARENT]x"));
      Assert.Equal("[]x", NewName(top, tree, "Notes"));
    }

    [Fact]
    public void Unknown_dollar_text_is_kept()
    {
      var tree = new Tree(("A", null));
      Assert.Equal("$Q $ yy", NewName(Plan(tree, Options("A", "$Q $ yy")), tree, "A"));
    }

    [Theory]
    [InlineData(TextFormat.Lower, "the OLD barn wall", "the old barn wall")]
    [InlineData(TextFormat.Upper, "the old barn wall", "THE OLD BARN WALL")]
    [InlineData(TextFormat.Title, "the OLD barn of the wall", "The Old Barn of the Wall")]
    [InlineData(TextFormat.Title, "a tale in up_to-date.notes", "A Tale in up_to-Date.Notes")]
    [InlineData(TextFormat.Capitalize, "the OLD barn of the wall", "The Old Barn Of The Wall")]
    [InlineData(TextFormat.Capitalize, "wall_exterior-north", "Wall_Exterior-North")]
    [InlineData(TextFormat.None, "Kept As Is", "Kept As Is")]
    public void Text_formatting(TextFormat format, string input, string expected)
    {
      Assert.Equal(expected, TextFormatting.Apply(input, format));
    }

    [Fact]
    public void Formatting_with_an_empty_search_applies_to_every_layer_in_scope()
    {
      var tree = new Tree();
      var options = Options("", "");
      options.Format = TextFormat.Upper;
      var plan = Plan(tree, options);
      Assert.Equal("SITE", NewName(plan, tree, "Site"));
      Assert.Equal("INTERIOR", NewName(plan, tree, "Interior"));
    }

    [Fact]
    public void An_empty_search_without_formatting_renames_nothing()
    {
      var tree = new Tree();
      Assert.Empty(Plan(tree, Options("", "x")).Renames);
    }

    [Fact]
    public void Formatting_applies_after_the_replacement()
    {
      var tree = new Tree(("old wall", null));
      var options = Options("old", "new outer");
      options.Format = TextFormat.Title;
      Assert.Equal("New Outer Wall", NewName(Plan(tree, options), tree, "old wall"));
    }

    [Fact]
    public void Include_options_choose_parents_and_children()
    {
      var tree = new Tree();
      var options = Options("^", "x");
      options.UseRegex = true;
      options.IncludeParents = false;
      var plan = Plan(tree, options);
      Assert.Equal("Site", NewName(plan, tree, "Site"));
      Assert.Equal("Walls", NewName(plan, tree, "Walls"));
      Assert.Equal("xTrees", NewName(plan, tree, "Trees"));
      Assert.Equal("xNotes", NewName(plan, tree, "Notes"));

      options.IncludeParents = true;
      options.IncludeChildren = false;
      plan = Plan(tree, options);
      Assert.Equal("xSite", NewName(plan, tree, "Site"));
      Assert.Equal("xWalls", NewName(plan, tree, "Walls"));
      Assert.Equal("Trees", NewName(plan, tree, "Trees"));
    }

    [Fact]
    public void A_selection_is_widened_to_its_sublayers_only_when_asked()
    {
      var tree = new Tree();
      var options = new RenameOptions { Search = "^", Replace = "x", UseRegex = true, Scope = RenameScope.Selected };
      var plan = Plan(tree, options, selected: new[] { "Building" });
      Assert.Equal("xBuilding", NewName(plan, tree, "Building"));
      Assert.Equal("xWalls", NewName(plan, tree, "Walls"));
      Assert.Equal("xInterior", NewName(plan, tree, "Interior"));
      Assert.Equal("Site", NewName(plan, tree, "Site"));

      options.IncludeSublayers = false;
      plan = Plan(tree, options, selected: new[] { "Building" });
      Assert.Equal("xBuilding", NewName(plan, tree, "Building"));
      Assert.Equal("Walls", NewName(plan, tree, "Walls"));
    }

    [Fact]
    public void Selected_scope_with_nothing_selected_means_every_layer()
    {
      var tree = new Tree();
      var options = new RenameOptions { Search = "Notes", Replace = "Memo", Scope = RenameScope.Selected };
      Assert.Equal("Memo", NewName(Plan(tree, options), tree, "Notes"));
    }

    [Fact]
    public void All_scope_ignores_the_selection()
    {
      var tree = new Tree();
      var options = new RenameOptions { Search = "Notes", Replace = "Memo", Scope = RenameScope.All };
      Assert.Equal("Memo", NewName(Plan(tree, options, selected: new[] { "Site" }), tree, "Notes"));
    }

    [Fact]
    public void An_empty_name_is_flagged()
    {
      var tree = new Tree(("Wall", null));
      var plan = Plan(tree, Options("Wall", ""));
      var item = plan.Find(tree.Id("Wall"));
      Assert.Equal(RenameFlag.Empty, item.Flag);
      Assert.False(plan.CanApply);
    }

    [Theory]
    [InlineData(" lead")]
    [InlineData("(open")]
    [InlineData("a::b")]
    [InlineData("tab\tbed")]
    public void An_invalid_name_is_flagged(string replace)
    {
      var tree = new Tree(("Wall", null));
      var plan = Plan(tree, Options("Wall", replace));
      Assert.Equal(RenameFlag.Invalid, plan.Find(tree.Id("Wall")).Flag);
      Assert.False(plan.CanApply);
    }

    [Fact]
    public void A_duplicate_among_siblings_is_flagged_even_against_a_layer_out_of_scope()
    {
      var tree = new Tree(("Site", null), ("Trees", "Site"), ("Paths", "Site"));
      var options = new RenameOptions { Search = "Paths", Replace = "trees", Scope = RenameScope.Selected };
      var plan = Plan(tree, options, selected: new[] { "Paths" });
      var item = plan.Find(tree.Id("Paths"));
      Assert.Equal(RenameFlag.Duplicate, item.Flag);
      Assert.Contains("trees", item.Reason);
      Assert.Equal(RenameFlag.None, plan.Find(tree.Id("Trees")).Flag);
      Assert.False(plan.CanApply);
    }

    [Fact]
    public void Two_renamed_siblings_with_one_name_are_both_flagged()
    {
      var tree = new Tree(("A1", null), ("A2", null));
      var options = Options(@"\d", "");
      options.UseRegex = true;
      var plan = Plan(tree, options);
      Assert.Equal(RenameFlag.Duplicate, plan.Find(tree.Id("A1")).Flag);
      Assert.Equal(RenameFlag.Duplicate, plan.Find(tree.Id("A2")).Flag);
    }

    [Fact]
    public void The_same_name_under_different_parents_is_fine()
    {
      var tree = new Tree(("North", null), ("Wall1", "North"), ("South", null), ("Wall2", "South"));
      var options = Options(@"\d", "");
      options.UseRegex = true;
      var plan = Plan(tree, options);
      Assert.True(plan.CanApply);
      Assert.Equal("Wall", NewName(plan, tree, "Wall1"));
      Assert.Equal("Wall", NewName(plan, tree, "Wall2"));
    }

    [Fact]
    public void Changing_only_the_case_of_a_name_is_not_a_duplicate()
    {
      var tree = new Tree(("Wall", null));
      var options = Options("", "");
      options.Format = TextFormat.Upper;
      var plan = Plan(tree, options);
      Assert.Equal("WALL", NewName(plan, tree, "Wall"));
      Assert.True(plan.CanApply);
    }

    [Fact]
    public void Excluding_a_flagged_row_lets_the_rest_apply()
    {
      var tree = new Tree(("Wall", null), ("Fence", null), ("Gate", null));
      var options = Options("^(Fence|Gate)$", "Wall");
      options.UseRegex = true;
      var plan = Plan(tree, options);
      Assert.False(plan.CanApply);
      plan = Plan(tree, options, excluded: new[] { "Fence", "Gate" });
      Assert.Empty(plan.Renames);
      var renameOnlyGate = Options("^Gate$", "Door");
      renameOnlyGate.UseRegex = true;
      Assert.True(Plan(tree, renameOnlyGate, excluded: new[] { "Fence" }).CanApply);
    }

    [Fact]
    public void Skipping_flagged_rows_renames_the_rest_and_lists_them()
    {
      var tree = new Tree(("Wall", null), ("Fence", null), ("Gate", null), ("Road", null));
      var options = Options("^(Fence|Road)$", "Wall");
      options.UseRegex = true;
      var plan = Engine.PlanSkippingFlagged(tree.Ordered, new Guid[0], options, Clock, new CountingRandom(), out var skipped);
      Assert.Equal(2, skipped.Count);
      Assert.All(skipped, s => Assert.Equal(RenameFlag.Duplicate, s.Flag));
      Assert.Empty(plan.Renames);

      var gateOnly = Options("^(Gate|Road)$", "");
      gateOnly.UseRegex = true;
      plan = Engine.PlanSkippingFlagged(tree.Ordered, new Guid[0], gateOnly, Clock, new CountingRandom(), out skipped);
      Assert.Equal(2, skipped.Count);
      Assert.All(skipped, s => Assert.Equal(RenameFlag.Empty, s.Flag));

      var someGood = Options("^(Gate|Road)$", "${start=1}");
      someGood.UseRegex = true;
      someGood.Enumerate = true;
      plan = Engine.PlanSkippingFlagged(tree.Ordered, new Guid[0], someGood, Clock, new CountingRandom(), out skipped);
      Assert.Empty(skipped);
      Assert.Equal(2, plan.Renames.Count());
    }

    [Fact]
    public void Skipping_one_flagged_row_can_flag_another_that_then_is_skipped_too()
    {
      // Fenceq -> Fence clashes with Fence and is skipped, so it keeps "Fenceq";
      // then Fenceqq -> Fenceq clashes with it and is skipped too.
      var tree = new Tree(("Fence", null), ("Fenceq", null), ("Fenceqq", null));
      var first = Engine.Plan(tree.Ordered, new Guid[0], Options("q", ""), new Guid[0], Clock, new CountingRandom());
      Assert.Equal(RenameFlag.Duplicate, first.Find(tree.Id("Fenceq")).Flag);
      Assert.Equal(RenameFlag.None, first.Find(tree.Id("Fenceqq")).Flag);

      var plan = Engine.PlanSkippingFlagged(tree.Ordered, new Guid[0], Options("q", ""), Clock, new CountingRandom(), out var skipped);
      Assert.Equal(new[] { "Fenceq", "Fenceqq" }, skipped.Select(s => s.OriginalName).OrderBy(n => n).ToArray());
      Assert.Empty(plan.Renames);
    }

    [Fact]
    public void A_swap_of_two_sibling_names_goes_through_temporary_names()
    {
      var tree = new Tree(("Root", null), ("A", "Root"), ("B", "Root"), ("Other", null));
      // A swap is awkward to write as one search; set the new names by hand.
      var plan = Engine.Plan(tree.Ordered, new Guid[0], Options("zzz", ""), new Guid[0], Clock, new CountingRandom());
      Set(plan, tree, "A", "B");
      Set(plan, tree, "B", "A");
      Set(plan, tree, "Other", "Another");

      var steps = SwapPlanner.Plan(plan, StringComparer.OrdinalIgnoreCase);
      var forA = steps.Where(s => s.Id == tree.Id("A")).ToList();
      var forB = steps.Where(s => s.Id == tree.Id("B")).ToList();
      Assert.Equal(2, forA.Count);
      Assert.True(forA[0].Temporary);
      Assert.Equal("B", forA[1].Name);
      Assert.Equal("A", forB[1].Name);
      Assert.StartsWith(SwapPlanner.TemporaryPrefix, forA[0].Name);
      Assert.NotEqual(forA[0].Name, forB[0].Name, StringComparer.OrdinalIgnoreCase);
      // Every temporary step comes before every final step of that group.
      int lastTemp = steps.ToList().FindLastIndex(s => s.Temporary);
      int firstFinal = steps.ToList().FindIndex(s => !s.Temporary && (s.Id == tree.Id("A") || s.Id == tree.Id("B")));
      Assert.True(lastTemp < firstFinal);
      // A group with no clash renames directly.
      var other = steps.Single(s => s.Id == tree.Id("Other"));
      Assert.False(other.Temporary);
      Assert.Equal("Another", other.Name);

      // Replaying the steps never puts two siblings on one name.
      var names = new Dictionary<Guid, string> { [tree.Id("A")] = "A", [tree.Id("B")] = "B" };
      foreach (var step in steps.Where(s => names.ContainsKey(s.Id)))
      {
        Assert.DoesNotContain(names.Where(n => n.Key != step.Id), n => string.Equals(n.Value, step.Name, StringComparison.OrdinalIgnoreCase));
        names[step.Id] = step.Name;
      }
      Assert.Equal("B", names[tree.Id("A")]);
      Assert.Equal("A", names[tree.Id("B")]);
    }

    [Fact]
    public void A_rename_chain_is_ordered_safely()
    {
      var tree = new Tree(("L1", null), ("L2", null), ("L3", null));
      var plan = Engine.Plan(tree.Ordered, new Guid[0], Options("zzz", ""), new Guid[0], Clock, new CountingRandom());
      Set(plan, tree, "L1", "L2");
      Set(plan, tree, "L2", "L3");
      Set(plan, tree, "L3", "L4");
      var steps = SwapPlanner.Plan(plan, StringComparer.OrdinalIgnoreCase);
      var names = tree.Ordered.ToDictionary(r => r.Id, r => r.Name);
      foreach (var step in steps)
      {
        Assert.DoesNotContain(names.Where(n => n.Key != step.Id), n => string.Equals(n.Value, step.Name, StringComparison.OrdinalIgnoreCase));
        names[step.Id] = step.Name;
      }
      Assert.Equal(new[] { "L2", "L3", "L4" }, tree.Ordered.Select(r => names[r.Id]).ToArray());
    }

    [Fact]
    public void Temporary_names_avoid_every_name_in_the_group()
    {
      var tree = new Tree(("A", null), ("B", null), (SwapPlanner.TemporaryPrefix + "1", null));
      var plan = Engine.Plan(tree.Ordered, new Guid[0], Options("zzz", ""), new Guid[0], Clock, new CountingRandom());
      Set(plan, tree, "A", "B");
      Set(plan, tree, "B", "A");
      var steps = SwapPlanner.Plan(plan, StringComparer.OrdinalIgnoreCase);
      Assert.DoesNotContain(steps, s => s.Name == SwapPlanner.TemporaryPrefix + "1");
    }

    static void Set(RenamePlan plan, Tree tree, string name, string newName)
    {
      var item = plan.Find(tree.Id(name));
      item.GetType().GetProperty("InScope").SetValue(item, true);
      item.GetType().GetProperty("NewName").SetValue(item, newName);
    }
  }
}
