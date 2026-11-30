using System;
using System.IO;
using System.Linq;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Plugins;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class ModuleMarkerReaderTests
  {
    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    [Fact]
    public void Contract_one_is_compatible()
    {
      var result = ModuleMarkerReader.Read(Fixture("MarkerV1.rhp"));
      Assert.Equal(MarkerKind.Compatible, result.Kind);
      Assert.Equal("1", result.Version);
      Assert.True(result.IsModule);
    }

    [Fact]
    public void Another_contract_is_incompatible()
    {
      var result = ModuleMarkerReader.Read(Fixture("MarkerV2.rhp"));
      Assert.Equal(MarkerKind.Incompatible, result.Kind);
      Assert.Equal("2", result.Version);
    }

    [Fact]
    public void Other_assembly_metadata_is_not_a_marker()
    {
      Assert.Equal(MarkerKind.NoMarker, ModuleMarkerReader.Read(Fixture("NoMarker.rhp")).Kind);
    }

    [Fact]
    public void A_native_file_is_not_dot_net()
    {
      var native = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "kernel32.dll");
      if (!File.Exists(native))
        return;
      Assert.Equal(MarkerKind.NotDotNet, ModuleMarkerReader.Read(native).Kind);
    }

    [Fact]
    public void A_file_that_is_not_a_PE_image_is_not_dot_net()
    {
      var path = Path.Combine(Path.GetTempPath(), "rpt-not-a-plugin-" + Guid.NewGuid().ToString("N") + ".rhp");
      File.WriteAllText(path, "not a plugin");
      try
      {
        Assert.Equal(MarkerKind.NotDotNet, ModuleMarkerReader.Read(path).Kind);
      }
      finally
      {
        File.Delete(path);
      }
    }

    [Fact]
    public void A_missing_file_is_unreadable()
    {
      var result = ModuleMarkerReader.Read(Path.Combine(Path.GetTempPath(), "rpt-missing-" + Guid.NewGuid().ToString("N") + ".rhp"));
      Assert.Equal(MarkerKind.Unreadable, result.Kind);
      Assert.NotEmpty(result.Error);
    }

    [Fact]
    public void The_cache_reads_a_file_again_only_when_it_changes()
    {
      var path = Path.Combine(Path.GetTempPath(), "rpt-cache-" + Guid.NewGuid().ToString("N") + ".rhp");
      File.Copy(Fixture("MarkerV1.rhp"), path);
      try
      {
        var cache = new MarkerCache();
        Assert.Equal(MarkerKind.Compatible, cache.Read(path).Kind);
        Assert.Equal(MarkerKind.Compatible, cache.Read(path).Kind);
        Assert.Equal(1, cache.Reads);
        File.Copy(Fixture("MarkerV2.rhp"), path, true);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(MarkerKind.Incompatible, cache.Read(path).Kind);
        Assert.Equal(2, cache.Reads);
      }
      finally
      {
        File.Delete(path);
      }
    }

    [Fact]
    public void The_seen_list_round_trips_and_says_what_is_new()
    {
      var a = Guid.NewGuid();
      var b = Guid.NewGuid();
      var list = SeenList.Load(new[] { a.ToString("D"), "not a guid" });
      Assert.True(list.Contains(a));
      Assert.False(list.Add(a));
      Assert.True(list.Add(b));
      var again = SeenList.Load(list.Save());
      Assert.Equal(2, again.Count);
      Assert.True(again.Contains(b));
    }
  }

  /// <summary>A stand-in for an external plugin module: its switch is a load protection flag.</summary>
  sealed class OwnedModule : PowerToysModule
  {
    readonly string id;

    public OwnedModule(string id) { this.id = id; }

    public bool Allowed { get; set; } = true;

    public bool Loaded { get; set; }

    public bool Incompatible { get; set; }

    public int EnableCalls { get; private set; }

    public int DisableCalls { get; private set; }

    public Exception ThrowOnReport { get; set; }

    public override string Id => id;

    public override string Name => "Owned " + id.Substring(0, 4);

    public override string Description => "An external plugin for the unit tests.";

    public override ModuleTier Tier => ModuleTier.External;

    public override bool DefaultEnabled => true;

    public override bool OwnsSwitch => true;

    protected internal override bool ReadSwitch() => Allowed;

    protected internal override ModuleReport Report()
    {
      if (ThrowOnReport != null)
        throw ThrowOnReport;
      if (Incompatible)
        return new ModuleReport(ModuleState.Incompatible, ModuleStatus.Incompatible("2"));
      if (!Allowed)
        return Loaded ? new ModuleReport(ModuleState.RestartRequired) : new ModuleReport(ModuleState.Off);
      return new ModuleReport(ModuleState.On);
    }

    protected internal override void Enable(ModuleContext context)
    {
      EnableCalls++;
      Allowed = true;
      Loaded = true;
    }

    protected internal override void Disable()
    {
      DisableCalls++;
      Allowed = false;
    }
  }

  public class OwnedSwitchHostTests
  {
    readonly FakeSettings settings = new FakeSettings();
    readonly ModuleHost host;
    const string Id = "6a5e29e1-b3a2-4b20-8f9a-d2489db3ed76";

    public OwnedSwitchHostTests()
    {
      host = new ModuleHost(settings, new FakeLog(), "8.37");
    }

    [Fact]
    public void The_state_comes_from_the_module_and_nothing_is_stored()
    {
      var module = new OwnedModule(Id) { Allowed = false };
      host.Register(module);
      host.Start();

      var entry = host.Find(Id);
      Assert.Equal(ModuleState.Off, entry.State);
      Assert.False(entry.Toggle);
      Assert.Equal(0, module.EnableCalls);
      Assert.Equal(0, settings.TotalWrites);
      Assert.Empty(settings.Children);
    }

    [Fact]
    public void Start_never_enables_an_owned_module()
    {
      var module = new OwnedModule(Id) { Allowed = true };
      host.Register(module);
      host.Start();
      Assert.Equal(ModuleState.On, host.Find(Id).State);
      Assert.Equal(0, module.EnableCalls);
    }

    [Fact]
    public void Turning_off_a_loaded_plugin_waits_for_a_restart()
    {
      var module = new OwnedModule(Id) { Allowed = true, Loaded = true };
      host.Register(module);
      host.Start();

      Assert.True(host.SetEnabled(Id, false));
      var entry = host.Find(Id);
      Assert.Equal(ModuleState.RestartRequired, entry.State);
      Assert.Equal("Turns off after Rhino restarts", ModuleStatus.Line(entry, host.RhinoBuild));
      Assert.False(host.IsModuleEnabled(Id));
      Assert.Equal(0, settings.TotalWrites);
    }

    [Fact]
    public void Turning_on_enables_through_the_module()
    {
      var module = new OwnedModule(Id) { Allowed = false };
      host.Register(module);
      host.Start();

      Assert.True(host.SetEnabled(Id, true));
      Assert.Equal(1, module.EnableCalls);
      Assert.Equal(ModuleState.On, host.Find(Id).State);
      Assert.True(host.IsModuleEnabled(Id));
    }

    [Fact]
    public void An_incompatible_module_cannot_be_switched()
    {
      var module = new OwnedModule(Id) { Incompatible = true };
      host.Register(module);
      host.Start();

      var entry = host.Find(Id);
      Assert.Equal(ModuleState.Incompatible, entry.State);
      Assert.Equal("Incompatible: module contract 2; this version reads 1", ModuleStatus.Line(entry, host.RhinoBuild));
      Assert.False(host.SetEnabled(Id, false));
      Assert.Equal(0, module.DisableCalls);
    }

    [Fact]
    public void A_failure_or_shutdown_never_turns_an_owned_module_off()
    {
      var module = new OwnedModule(Id) { Allowed = true };
      host.Register(module);
      host.Start();
      host.Shutdown();
      Assert.Equal(0, module.DisableCalls);
      Assert.True(module.Allowed);

      module.ThrowOnReport = new InvalidOperationException("registry gone");
      host.RefreshOwned();
      Assert.Equal(ModuleState.Failed, host.Find(Id).State);
      Assert.Equal(0, module.DisableCalls);
      Assert.True(module.Allowed);
    }

    [Fact]
    public void RefreshOwned_reads_a_change_made_outside()
    {
      var module = new OwnedModule(Id) { Allowed = true };
      host.Register(module);
      host.Start();
      module.Allowed = false;
      host.RefreshOwned();
      Assert.Equal(ModuleState.Off, host.Find(Id).State);
      Assert.False(host.Find(Id).Toggle);
    }
  }
}
