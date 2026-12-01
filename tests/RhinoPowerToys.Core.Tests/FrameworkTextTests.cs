using System.Linq;
using System.Text.Json;
using RhinoPowerToys.Core.Framework;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class FrameworkTextTests
  {
    [Theory]
    [InlineData(ModuleState.On, "", "On")]
    [InlineData(ModuleState.Off, "", "Off")]
    [InlineData(ModuleState.Failed, "InvalidOperationException: boom", "Stopped after an error: InvalidOperationException: boom")]
    [InlineData(ModuleState.NotSupported, "no grid", "Not supported in this Rhino build (8.37.26307)")]
    [InlineData(ModuleState.Waiting, ModuleStatus.WaitingForLayersPanel, "Waiting for the Layers panel to open")]
    [InlineData(ModuleState.RestartRequired, "", "Turns off after Rhino restarts")]
    [InlineData(ModuleState.Incompatible, "Incompatible: module contract 2; this version reads 1", "Incompatible: module contract 2; this version reads 1")]
    public void Status_lines(ModuleState state, string reason, string expected)
    {
      var host = new ModuleHost(new FakeSettings(), new FakeLog(), "8.37.26307.15001");
      var entry = host.Register(new TestModule("Alpha", defaultEnabled: false));
      entry.State = state;
      entry.Reason = reason;

      Assert.Equal(expected, ModuleStatus.Line(entry, host.RhinoBuild));
    }

    [Fact]
    public void Incompatible_reason_names_the_contract()
    {
      Assert.Equal("Incompatible: module contract 2; this version reads 1", ModuleStatus.Incompatible("2"));
    }

    [Theory]
    [InlineData("8.37.26307.15001", "8.37.26307")]
    [InlineData("8.37.26307", "8.37.26307")]
    [InlineData("8.37", "8.37")]
    [InlineData("", "")]
    public void Short_build(string version, string expected)
    {
      Assert.Equal(expected, ModuleStatus.ShortBuild(version));
    }

    [Fact]
    public void Tier_labels()
    {
      Assert.Equal("Supported", ModuleStatus.TierLabel(ModuleTier.Supported));
      Assert.Equal("Experimental", ModuleStatus.TierLabel(ModuleTier.Experimental));
      Assert.Equal("External", ModuleStatus.TierLabel(ModuleTier.External));
      Assert.All(new[] { ModuleTier.Supported, ModuleTier.Experimental, ModuleTier.External },
        tier => Assert.EndsWith(".", ModuleStatus.TierSentence(tier)));
    }

    [Theory]
    [InlineData("Started", "Power Toys: Started")]
    [InlineData("Power Toys: Started", "Power Toys: Started")]
    [InlineData(null, "Power Toys: ")]
    public void The_log_prefix_is_never_doubled(string message, string expected)
    {
      Assert.Equal(expected, LogPrefix.Apply(message));
    }

    [Theory]
    [InlineData("ParentLayerColor", true)]
    [InlineData("Module2", true)]
    [InlineData("8c34a4b4-9264-4637-9e3a-0a29aa8c2970", true)]
    [InlineData("2Module", false)]
    [InlineData("Parent-Layer", false)]
    [InlineData("Parent Layer", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("Caf\u00e9", false)]
    public void Module_ids(string id, bool valid)
    {
      Assert.Equal(valid, ModuleIds.IsValid(id));
    }

    [Fact]
    public void ListModules_json_has_every_field()
    {
      var host = new ModuleHost(new FakeSettings(), new FakeLog(), "8.37");
      host.Register(new TestModule("Alpha"));
      host.Register(new TestModule("Beta") { ThrowInEnable = new System.InvalidOperationException("boom"), HiddenValue = true });
      host.Start();

      using (var doc = JsonDocument.Parse(ModuleListJson.Write(host.Entries)))
      {
        var items = doc.RootElement.EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        var alpha = items[0];
        Assert.Equal("Alpha", alpha.GetProperty("id").GetString());
        Assert.Equal("Alpha Module", alpha.GetProperty("name").GetString());
        Assert.Equal("Supported", alpha.GetProperty("tier").GetString());
        Assert.Equal("On", alpha.GetProperty("state").GetString());
        Assert.True(alpha.GetProperty("enabled").GetBoolean());
        Assert.True(alpha.GetProperty("switchedOn").GetBoolean());
        Assert.Equal("", alpha.GetProperty("reason").GetString());
        Assert.False(alpha.GetProperty("hidden").GetBoolean());

        var beta = items[1];
        Assert.Equal("Failed", beta.GetProperty("state").GetString());
        Assert.True(beta.GetProperty("enabled").GetBoolean());
        Assert.False(beta.GetProperty("switchedOn").GetBoolean());
        Assert.Equal("InvalidOperationException: boom", beta.GetProperty("reason").GetString());
        Assert.True(beta.GetProperty("hidden").GetBoolean());
      }
    }

    [Fact]
    public void Command_line_names_keep_built_in_ids_and_clean_plugin_names()
    {
      var host = new ModuleHost(new FakeSettings(), new FakeLog(), "8.37");
      host.Register(new TestModule("ParentLayerColor"));
      var acme = host.Register(new NamedExternal("11111111-1111-1111-1111-111111111111", "Acme Tools 2.0"));
      var empty = host.Register(new NamedExternal("22222222-2222-2222-2222-222222222222", "-- ++"));
      var list = host.Register(new NamedExternal("33333333-3333-3333-3333-333333333333", "List"));
      var clash = host.Register(new NamedExternal("44444444-4444-4444-4444-444444444444", "Parent Layer Color"));
      var digits = host.Register(new NamedExternal("55555555-5555-5555-5555-555555555555", "3D Tools"));

      var names = CommandLineNames.Assign(host.Entries);

      Assert.Equal("ParentLayerColor", names[host.Find("ParentLayerColor")]);
      Assert.Equal("AcmeTools20", names[acme]);
      Assert.Equal("PlugIn1", names[empty]);
      Assert.Equal("PlugIn2", names[list]);
      Assert.Equal("PlugIn3", names[clash]);
      Assert.Equal("DTools", names[digits]);
      Assert.Equal(names.Count, names.Values.Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
    }

    sealed class NamedExternal : PowerToysModule
    {
      readonly string id;
      readonly string name;

      public NamedExternal(string id, string name)
      {
        this.id = id;
        this.name = name;
      }

      public override string Id => id;

      public override string Name => name;

      public override string Description => "An external plugin for the unit tests.";

      public override ModuleTier Tier => ModuleTier.External;

      public override bool DefaultEnabled => true;

      protected internal override void Enable(ModuleContext context)
      {
      }

      protected internal override void Disable()
      {
      }
    }
  }
}
