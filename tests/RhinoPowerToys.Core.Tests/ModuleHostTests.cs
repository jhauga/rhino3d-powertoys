using System;
using System.Linq;
using RhinoPowerToys.Core.Framework;
using Xunit;

namespace RhinoPowerToys.Core.Tests
{
  public class ModuleHostTests
  {
    readonly FakeSettings settings = new FakeSettings();
    readonly FakeLog log = new FakeLog();
    readonly ModuleHost host;

    public ModuleHostTests()
    {
      host = new ModuleHost(settings, log, "8.37.26307.15001");
    }

    [Fact]
    public void Start_turns_on_a_module_that_is_on_by_default()
    {
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();

      var entry = host.Find("Alpha");
      Assert.Equal(ModuleState.On, entry.State);
      Assert.Equal(1, module.EnableCount);
      Assert.True(entry.Toggle);
    }

    [Fact]
    public void Start_leaves_a_module_that_is_off_by_default_off()
    {
      var module = new TestModule("Alpha", defaultEnabled: false);
      host.Register(module);
      host.Start();

      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.Equal(0, module.EnableCount);
    }

    [Fact]
    public void A_saved_switch_wins_over_the_default()
    {
      settings.ModuleSection("Alpha").SetBool(ModuleHost.EnabledKey, false);
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();

      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.False(host.Find("Alpha").Toggle);
    }

    [Fact]
    public void Reading_the_switch_stores_nothing()
    {
      host.Register(new TestModule("Alpha"));
      host.Start();

      Assert.Equal(0, settings.TotalWrites);
      Assert.Empty(settings.Children);
    }

    [Fact]
    public void Turning_off_and_on_is_live_and_saved()
    {
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();

      Assert.True(host.SetEnabled("Alpha", false));
      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.Equal(1, module.DisableCount);
      Assert.True(settings.ModuleSection("Alpha").TryGetBool(ModuleHost.EnabledKey, out var saved));
      Assert.False(saved);

      Assert.True(host.SetEnabled("Alpha", true));
      Assert.Equal(ModuleState.On, host.Find("Alpha").State);
      Assert.Equal(2, module.EnableCount);
      settings.ModuleSection("Alpha").TryGetBool(ModuleHost.EnabledKey, out saved);
      Assert.True(saved);
    }

    [Fact]
    public void Setting_the_same_value_writes_nothing()
    {
      host.Register(new TestModule("Alpha"));
      host.Start();
      host.SetEnabled("Alpha", false);
      int writes = settings.TotalWrites;

      Assert.False(host.SetEnabled("Alpha", false));
      Assert.Equal(writes, settings.TotalWrites);
    }

    [Fact]
    public void A_turned_off_module_handler_does_not_run()
    {
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();
      var handler = module.Handler;

      module.Fire();
      Assert.Equal(1, module.HandlerRuns);

      host.SetEnabled("Alpha", false);
      handler(this, EventArgs.Empty);
      Assert.Equal(1, module.HandlerRuns);
    }

    [Fact]
    public void Failure_in_Enable_stops_the_module_and_keeps_the_switch()
    {
      var failing = new TestModule("Alpha") { ThrowInEnable = new InvalidOperationException("boom") };
      var peer = new TestModule("Beta");
      host.Register(failing);
      host.Register(peer);
      host.Start();

      var entry = host.Find("Alpha");
      Assert.Equal(ModuleState.Failed, entry.State);
      Assert.Equal("InvalidOperationException: boom", entry.Reason);
      Assert.True(entry.Toggle);
      Assert.Equal(1, failing.DisableCount);
      Assert.Contains("Alpha Module stopped: InvalidOperationException: boom", log.Lines);
      Assert.Equal(ModuleState.On, host.Find("Beta").State);
      Assert.False(settings.ModuleSection("Alpha").TryGetBool(ModuleHost.EnabledKey, out _));
    }

    [Fact]
    public void Failure_in_a_handler_stops_the_module_and_detaches_it()
    {
      var failing = new TestModule("Alpha");
      var peer = new TestModule("Beta");
      host.Register(failing);
      host.Register(peer);
      host.Start();
      failing.HandlerBody = () => throw new ArgumentException("bad layer");

      failing.Fire();

      var entry = host.Find("Alpha");
      Assert.Equal(ModuleState.Failed, entry.State);
      Assert.Equal("ArgumentException: bad layer", entry.Reason);
      Assert.Equal(1, failing.DisableCount);

      failing.Fire();
      Assert.Equal(1, failing.HandlerRuns);

      peer.Fire();
      Assert.Equal(1, peer.HandlerRuns);
      Assert.Equal(ModuleState.On, host.Find("Beta").State);
    }

    [Fact]
    public void Failure_in_Disable_after_a_failure_is_printed_and_swallowed()
    {
      var failing = new TestModule("Alpha")
      {
        ThrowInEnable = new InvalidOperationException("boom"),
        ThrowInDisable = new NotSupportedException("stuck"),
      };
      host.Register(failing);
      host.Start();

      Assert.Equal(ModuleState.Failed, host.Find("Alpha").State);
      Assert.Equal("InvalidOperationException: boom", host.Find("Alpha").Reason);
      Assert.Contains("Alpha Module could not turn off cleanly: NotSupportedException: stuck", log.Lines);
    }

    [Fact]
    public void Failure_in_Disable_when_turning_off_is_printed_and_the_module_is_off()
    {
      var module = new TestModule("Alpha") { ThrowInDisable = new NotSupportedException("stuck") };
      host.Register(module);
      host.Start();

      host.SetEnabled("Alpha", false);

      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.Contains("Alpha Module could not turn off cleanly: NotSupportedException: stuck", log.Lines);
      module.Fire();
      Assert.Equal(0, module.HandlerRuns);
    }

    [Fact]
    public void Turning_on_a_stopped_module_tries_again()
    {
      var module = new TestModule("Alpha") { ThrowInEnable = new InvalidOperationException("boom") };
      host.Register(module);
      host.Start();
      module.ThrowInEnable = null;

      Assert.True(host.SetEnabled("Alpha", true));

      Assert.Equal(ModuleState.On, host.Find("Alpha").State);
      Assert.Equal(string.Empty, host.Find("Alpha").Reason);
      Assert.Equal(2, module.EnableCount);
    }

    [Fact]
    public void Turning_off_a_stopped_module_clears_the_failure()
    {
      var module = new TestModule("Alpha") { ThrowInEnable = new InvalidOperationException("boom") };
      host.Register(module);
      host.Start();

      host.SetEnabled("Alpha", false);

      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.False(host.Find("Alpha").Toggle);
    }

    [Fact]
    public void A_throwing_command_body_returns_the_failed_value_and_stops_the_module()
    {
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();

      var result = host.Run<string>(module, () => throw new InvalidOperationException("no layer"), "failed");

      Assert.Equal("failed", result);
      Assert.Equal(ModuleState.Failed, host.Find("Alpha").State);
      Assert.Contains("Alpha Module stopped: InvalidOperationException: no layer", log.Lines);
      Assert.True(host.Run(module, () => { }));
    }

    [Fact]
    public void IsModuleEnabled_is_false_only_for_a_hosted_module_that_is_off()
    {
      host.Register(new TestModule("Alpha"));
      host.Register(new TestModule("Beta", defaultEnabled: false));
      host.Register(new TestModule("Gamma") { ThrowInEnable = new InvalidOperationException("boom") });
      host.Start();

      Assert.True(host.IsModuleEnabled("Alpha"));
      Assert.True(host.IsModuleEnabled("alpha"));
      Assert.False(host.IsModuleEnabled("Beta"));
      Assert.False(host.IsModuleEnabled("Gamma"));
      Assert.True(host.IsModuleEnabled("NoSuchModule"));
      Assert.True(host.IsModuleEnabled(""));
      Assert.True(host.IsModuleEnabled(null));
    }

    [Fact]
    public void A_plugin_GUID_is_found_in_any_format()
    {
      var id = "6a5e29e1-b3a2-4b20-8f9a-d2489db3ed76";
      host.Register(new TestModule(id, ModuleTier.External, defaultEnabled: false));
      host.Start();

      Assert.NotNull(host.Find("{6A5E29E1-B3A2-4B20-8F9A-D2489DB3ED76}"));
      Assert.NotNull(host.Find("6a5e29e1b3a24b208f9ad2489db3ed76"));
      Assert.False(host.IsModuleEnabled("6A5E29E1-B3A2-4B20-8F9A-D2489DB3ED76"));
    }

    [Fact]
    public void Experimental_modules_wait_for_the_deferred_start()
    {
      var module = new TestModule("Probe", ModuleTier.Experimental);
      host.Register(module);
      host.Start();
      Assert.Equal(ModuleState.Off, host.Find("Probe").State);
      Assert.Equal(0, module.EnableCount);

      host.StartDeferred();
      Assert.Equal(ModuleState.On, host.Find("Probe").State);
    }

    [Fact]
    public void A_failed_self_check_means_not_supported()
    {
      host.Register(new TestModule("Probe", ModuleTier.Experimental) { CheckResult = () => SelfCheck.Fail("no layer grid") });
      host.Start();
      host.StartDeferred();

      var entry = host.Find("Probe");
      Assert.Equal(ModuleState.NotSupported, entry.State);
      Assert.Equal("no layer grid", entry.Reason);
      Assert.Equal("Not supported in this Rhino build (8.37.26307)", ModuleStatus.Line(entry, host.RhinoBuild));
      Assert.Equal("no layer grid", ModuleStatus.Detail(entry));
    }

    [Fact]
    public void A_self_check_that_throws_means_not_supported()
    {
      host.Register(new TestModule("Probe", ModuleTier.Experimental) { CheckResult = () => throw new NullReferenceException("tree") });
      host.Start();
      host.StartDeferred();

      Assert.Equal(ModuleState.NotSupported, host.Find("Probe").State);
      Assert.Equal("NullReferenceException: tree", host.Find("Probe").Reason);
    }

    [Fact]
    public void A_waiting_module_turns_on_when_its_recheck_passes()
    {
      bool ready = false;
      var module = new TestModule("Probe", ModuleTier.Experimental)
      {
        CheckResult = () => ready ? SelfCheck.Pass : SelfCheck.NotYet(ModuleStatus.WaitingForLayersPanel),
      };
      host.Register(module);
      host.Start();
      host.StartDeferred();

      var entry = host.Find("Probe");
      Assert.Equal(ModuleState.Waiting, entry.State);
      Assert.Equal(ModuleStatus.WaitingForLayersPanel, ModuleStatus.Line(entry, host.RhinoBuild));
      Assert.True(host.IsModuleEnabled("Probe"));

      // Switching a waiting module off and on keeps it waiting for its control.
      ready = true;
      host.SetEnabled("Probe", false);
      Assert.Equal(ModuleState.Waiting, entry.State);
      Assert.False(host.IsModuleEnabled("Probe"));
      host.SetEnabled("Probe", true);
      Assert.Equal(ModuleState.Waiting, entry.State);
    }

    [Fact]
    public void RequestRecheck_from_the_context_turns_a_waiting_module_on()
    {
      bool ready = false;
      var module = new TestModule("Probe", ModuleTier.Experimental)
      {
        CheckResult = () => ready ? SelfCheck.Pass : SelfCheck.NotYet(ModuleStatus.WaitingForLayersPanel),
      };
      var entry = host.Register(module);
      host.Start();
      host.StartDeferred();
      Assert.Equal(ModuleState.Waiting, entry.State);

      ready = true;
      entry.Context.RequestRecheck();

      Assert.Equal(ModuleState.On, entry.State);
      Assert.Equal(1, module.EnableCount);
    }

    [Fact]
    public void An_experimental_module_that_is_switched_off_stays_off_after_its_check()
    {
      settings.ModuleSection("Probe").SetBool(ModuleHost.EnabledKey, false);
      var module = new TestModule("Probe", ModuleTier.Experimental);
      host.Register(module);
      host.Start();
      host.StartDeferred();

      Assert.Equal(ModuleState.Off, host.Find("Probe").State);
      Assert.Equal(0, module.EnableCount);
    }

    [Fact]
    public void Register_rejects_bad_and_duplicate_ids()
    {
      Assert.Throws<ArgumentException>(() => host.Register(new TestModule("Has Space")));
      Assert.Throws<ArgumentException>(() => host.Register(new TestModule("with-hyphen")));
      Assert.Throws<ArgumentException>(() => host.Register(new TestModule("9Lives")));
      host.Register(new TestModule("Alpha"));
      Assert.Throws<ArgumentException>(() => host.Register(new TestModule("alpha")));
      host.Register(new TestModule("8c34a4b4-9264-4637-9e3a-0a29aa8c2970", ModuleTier.External));
    }

    [Fact]
    public void A_module_registered_after_start_turns_on_at_once()
    {
      host.Start();
      var module = new TestModule("Late");
      host.Register(module);

      Assert.Equal(ModuleState.On, host.Find("Late").State);
    }

    [Fact]
    public void ModulesChanged_fires_and_a_throwing_listener_is_contained()
    {
      host.Register(new TestModule("Alpha"));
      host.Start();
      int calls = 0;
      host.ModulesChanged += (s, e) => throw new InvalidOperationException("view gone");
      host.ModulesChanged += (s, e) => calls++;

      host.SetEnabled("Alpha", false);

      Assert.True(calls >= 1);
      Assert.Contains(log.Lines, l => l.StartsWith("a view could not refresh: InvalidOperationException", StringComparison.Ordinal));
    }

    [Fact]
    public void Shutdown_turns_running_modules_off()
    {
      var module = new TestModule("Alpha");
      host.Register(module);
      host.Start();

      host.Shutdown();

      Assert.Equal(1, module.DisableCount);
      Assert.Equal(ModuleState.Off, host.Find("Alpha").State);
      Assert.True(host.Find("Alpha").Toggle);
    }

    [Fact]
    public void Visible_lists_built_in_modules_in_their_order_then_external_by_name()
    {
      host.Register(new TestModule("11111111-1111-1111-1111-111111111111", ModuleTier.External));
      host.Register(new TestModule(ModuleIds.RhinoRun));
      host.Register(new TestModule(ModuleIds.ParentLayerColor));
      host.Register(new TestModule("Hidden") { HiddenValue = true });
      host.Register(new TestModule("22222222-2222-2222-2222-222222222222", ModuleTier.External));

      var ids = host.Visible.Select(e => e.Id).ToList();
      Assert.Equal(new[]
      {
        ModuleIds.ParentLayerColor,
        ModuleIds.RhinoRun,
        "11111111-1111-1111-1111-111111111111",
        "22222222-2222-2222-2222-222222222222",
      }, ids);

      host.ShowHiddenModules = true;
      Assert.Contains("Hidden", host.Visible.Select(e => e.Id));
    }
  }
}
