using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// Owns the modules and their states. Turns modules on and off at once, saves the
  /// person's switches, and keeps a module that throws from reaching Rhino: the module is
  /// turned off, the reason is kept, and every other module carries on.
  /// </summary>
  public sealed class ModuleHost
  {
    /// <summary>Each module's settings live in the child section <c>Module.&lt;Id&gt;</c>.</summary>
    public const string ModuleSectionPrefix = "Module.";

    /// <summary>The key of the person's switch inside a module's section.</summary>
    public const string EnabledKey = "Enabled";

    readonly ISettingsSection root;
    readonly IHostLog log;
    readonly List<ModuleEntry> entries = new List<ModuleEntry>();
    bool started;

    public ModuleHost(ISettingsSection root, IHostLog log, string rhinoBuild)
    {
      this.root = root ?? throw new ArgumentNullException(nameof(root));
      this.log = log ?? throw new ArgumentNullException(nameof(log));
      RhinoBuild = rhinoBuild ?? string.Empty;
    }

    /// <summary>Raised after any module's state, reason or switch changes.</summary>
    public event EventHandler ModulesChanged;

    /// <summary>The Rhino build the status lines name, such as 8.37.26307.</summary>
    public string RhinoBuild { get; }

    /// <summary>The root settings section, for the dashboard's own keys.</summary>
    public ISettingsSection Settings => root;

    /// <summary>Every registered module, in registration order.</summary>
    public IReadOnlyList<ModuleEntry> Entries => entries;

    /// <summary>Shows hidden modules on the dashboard too; the test suites turn it on.</summary>
    public bool ShowHiddenModules { get; set; }

    /// <summary>
    /// The modules the dashboard shows: built-in modules in their fixed order, then the
    /// external ones by name.
    /// </summary>
    public IEnumerable<ModuleEntry> Visible
    {
      get
      {
        var shown = entries.Where(e => ShowHiddenModules || !e.Module.Hidden).ToList();
        var builtIn = shown.Where(e => e.Tier != ModuleTier.External)
          .Select((e, index) => new { Entry = e, Index = index })
          .OrderBy(x => Array.IndexOf(ModuleIds.BuiltInOrder, x.Entry.Id) is int at && at >= 0 ? at : ModuleIds.BuiltInOrder.Length)
          .ThenBy(x => x.Index)
          .Select(x => x.Entry);
        var external = shown.Where(e => e.Tier == ModuleTier.External)
          .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase);
        return builtIn.Concat(external).ToList();
      }
    }

    /// <summary>
    /// Adds a module. Its saved switch is read at once; it is turned on by
    /// <see cref="Start"/>, or right away when the host has already started.
    /// </summary>
    public ModuleEntry Register(PowerToysModule module)
    {
      if (module == null)
        throw new ArgumentNullException(nameof(module));
      if (!ModuleIds.IsValid(module.Id))
        throw new ArgumentException("A module id is letters and digits, or a plugin GUID: '" + module.Id + "'.", nameof(module));
      if (Find(module.Id) != null)
        throw new ArgumentException("A module with the id '" + module.Id + "' is already registered.", nameof(module));

      var entry = new ModuleEntry(module);
      var section = new LazyChildSection(root, ModuleSectionPrefix + module.Id);
      entry.Toggle = module.OwnsSwitch ? module.DefaultEnabled : section.GetBool(EnabledKey, module.DefaultEnabled);
      entry.Context = new ModuleContext(this, entry, section, new PrefixedModuleLog(log));
      entries.Add(entry);
      try
      {
        module.OnRegistered(entry.Context);
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
      }
      if (module.OwnsSwitch)
        ApplyReport(entry);

      if (started)
        StartOne(entry, deferredDone: true);
      RaiseChanged();
      return entry;
    }

    /// <summary>
    /// Plugin load: turns on every Supported and External module whose switch is on.
    /// Experimental modules wait for <see cref="StartDeferred"/>, which needs the main window.
    /// </summary>
    public void Start()
    {
      started = true;
      foreach (var entry in entries.ToList())
        StartOne(entry, deferredDone: false);
      RaiseChanged();
    }

    /// <summary>First idle after startup: runs the self-check of every Experimental module.</summary>
    public void StartDeferred()
    {
      foreach (var entry in entries.Where(e => e.Tier == ModuleTier.Experimental && !e.Checked).ToList())
        RunCheck(entry);
      RaiseChanged();
    }

    void StartOne(ModuleEntry entry, bool deferredDone)
    {
      if (entry.Module.OwnsSwitch)
      {
        ApplyReport(entry);
        return;
      }
      if (entry.Tier == ModuleTier.Experimental)
      {
        if (deferredDone)
          RunCheck(entry);
        return;
      }
      if (entry.Toggle && entry.State == ModuleState.Off)
        TryEnable(entry);
    }

    /// <summary>The module with this id (case-insensitive; a GUID in any format), or null.</summary>
    public ModuleEntry Find(string id)
    {
      if (string.IsNullOrWhiteSpace(id))
        return null;
      id = id.Trim();
      var byId = entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
      if (byId != null)
        return byId;
      if (Guid.TryParse(id, out var guid))
        return entries.FirstOrDefault(e => Guid.TryParse(e.Id, out var other) && other == guid);
      return null;
    }

    /// <summary>The entry of a registered module instance, or null.</summary>
    public ModuleEntry EntryOf(PowerToysModule module) => entries.FirstOrDefault(e => ReferenceEquals(e.Module, module));

    /// <summary>
    /// Turns a module on or off now and saves the switch. Turning on a stopped module turns
    /// it on again. Returns whether the switch or the state changed.
    /// </summary>
    public bool SetEnabled(string id, bool on)
    {
      var entry = Find(id);
      if (entry == null)
        return false;
      if (entry.Module.OwnsSwitch)
        return SetOwnedSwitch(entry, on);

      bool changed = false;
      if (entry.Toggle != on)
      {
        entry.Toggle = on;
        entry.Context.Settings.UpdateBool(EnabledKey, on);
        changed = true;
      }

      if (on)
      {
        if (entry.State == ModuleState.Off || entry.State == ModuleState.Failed)
        {
          if (entry.Tier == ModuleTier.Experimental)
            RunCheck(entry);
          else
            TryEnable(entry);
          changed = true;
        }
      }
      else if (entry.State == ModuleState.On)
      {
        DisableQuietly(entry);
        SetState(entry, ModuleState.Off, string.Empty);
        changed = true;
      }
      else if (entry.State == ModuleState.Failed)
      {
        SetState(entry, ModuleState.Off, string.Empty);
        changed = true;
      }

      RaiseChanged();
      return changed;
    }

    /// <summary>
    /// A module that owns its switch: Enable or Disable does the switching (an external
    /// plugin's load protection), then the state is read back from the module.
    /// </summary>
    bool SetOwnedSwitch(ModuleEntry entry, bool on)
    {
      if (entry.State == ModuleState.Incompatible)
        return false;
      var before = (entry.Toggle, entry.State, entry.Reason);
      try
      {
        if (on)
          entry.Module.Enable(entry.Context);
        else
          entry.Module.Disable();
        ApplyReport(entry);
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
      }
      RaiseChanged();
      return before != (entry.Toggle, entry.State, entry.Reason);
    }

    /// <summary>Reads every module that owns its switch again, for when something outside changed it.</summary>
    public void RefreshOwned()
    {
      foreach (var entry in entries.Where(e => e.Module.OwnsSwitch).ToList())
        ApplyReport(entry);
      RaiseChanged();
    }

    void ApplyReport(ModuleEntry entry)
    {
      try
      {
        entry.Toggle = entry.Module.ReadSwitch();
        var report = entry.Module.Report();
        if (report != null)
          SetState(entry, report.State, report.Reason);
        else
          SetState(entry, entry.Toggle ? ModuleState.On : ModuleState.Off, string.Empty);
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
      }
    }

    /// <summary>
    /// False only for a module the host has and that is not switched on. An unknown id is
    /// true, so a plugin that asks never turns itself off by mistake.
    /// </summary>
    public bool IsModuleEnabled(string id)
    {
      var entry = Find(id);
      return entry == null || entry.IsSwitchedOn;
    }

    /// <summary>
    /// Runs a command body for a module. An exception turns the module off, prints why, and
    /// returns <paramref name="failed"/> instead of reaching Rhino.
    /// </summary>
    public T Run<T>(PowerToysModule module, Func<T> body, T failed)
    {
      if (body == null)
        throw new ArgumentNullException(nameof(body));
      var entry = EntryOf(module) ?? throw new ArgumentException("The module is not registered.", nameof(module));
      try
      {
        return body();
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
        return failed;
      }
    }

    /// <summary>Runs a command body for a module; false when it threw. See <see cref="Run{T}"/>.</summary>
    public bool Run(PowerToysModule module, Action body)
    {
      if (body == null)
        throw new ArgumentNullException(nameof(body));
      return Run(module, () => { body(); return true; }, false);
    }

    /// <summary>Rhino is closing: turns every running module off.</summary>
    public void Shutdown()
    {
      // A module that owns its switch is left as it is: turning it off here would change
      // the person's choice outside Power Toys.
      foreach (var entry in entries.Where(e => e.State == ModuleState.On && !e.Module.OwnsSwitch).ToList())
      {
        DisableQuietly(entry);
        entry.State = ModuleState.Off;
      }
      started = false;
    }

    internal void Guard(ModuleEntry entry, Action body)
    {
      if (entry.State != ModuleState.On)
        return;
      try
      {
        body();
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
      }
    }

    internal void Recheck(ModuleEntry entry)
    {
      if (entry.State != ModuleState.Waiting)
        return;
      RunCheck(entry);
      RaiseChanged();
    }

    void RunCheck(ModuleEntry entry)
    {
      entry.Checked = true;
      SelfCheck result;
      try
      {
        result = entry.Module.Check() ?? SelfCheck.Pass;
      }
      catch (Exception ex)
      {
        result = SelfCheck.Fail(Describe(ex));
      }

      switch (result.Kind)
      {
        case SelfCheckKind.Pass:
          if (entry.Toggle)
          {
            if (entry.State != ModuleState.On)
              TryEnable(entry);
          }
          else
          {
            if (entry.State == ModuleState.On)
              DisableQuietly(entry);
            SetState(entry, ModuleState.Off, string.Empty);
          }
          break;
        case SelfCheckKind.Fail:
          if (entry.State == ModuleState.On)
            DisableQuietly(entry);
          SetState(entry, ModuleState.NotSupported, result.Reason);
          break;
        default:
          if (entry.State == ModuleState.On)
            DisableQuietly(entry);
          SetState(entry, ModuleState.Waiting, result.Reason);
          break;
      }
    }

    void TryEnable(ModuleEntry entry)
    {
      // On before Enable, so a handler that fires during Enable is not ignored.
      SetState(entry, ModuleState.On, string.Empty);
      try
      {
        entry.Module.Enable(entry.Context);
      }
      catch (Exception ex)
      {
        Fail(entry, ex);
      }
    }

    void Fail(ModuleEntry entry, Exception ex)
    {
      var reason = Describe(ex);
      log.WriteLine(entry.Name + " stopped: " + reason);
      // Failed before Disable, so a handler that fires while detaching is ignored.
      SetState(entry, ModuleState.Failed, reason);
      // A module that owns its switch has no handlers to detach, and its Disable would
      // change the person's choice (load protection), so it is not called.
      if (!entry.Module.OwnsSwitch)
      {
        try
        {
          entry.Module.Disable();
        }
        catch (Exception disableError)
        {
          log.WriteLine(entry.Name + " could not turn off cleanly: " + Describe(disableError));
        }
      }
      RaiseChanged();
    }

    void DisableQuietly(ModuleEntry entry)
    {
      try
      {
        entry.Module.Disable();
      }
      catch (Exception ex)
      {
        log.WriteLine(entry.Name + " could not turn off cleanly: " + Describe(ex));
      }
    }

    static void SetState(ModuleEntry entry, ModuleState state, string reason)
    {
      entry.State = state;
      entry.Reason = reason ?? string.Empty;
    }

    void RaiseChanged()
    {
      var handlers = ModulesChanged;
      if (handlers == null)
        return;
      foreach (EventHandler handler in handlers.GetInvocationList())
      {
        try
        {
          handler(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
          log.WriteLine("a view could not refresh: " + Describe(ex));
        }
      }
    }

    /// <summary>"ExceptionType: message", the form every printed failure uses.</summary>
    public static string Describe(Exception ex)
    {
      while (ex is TargetInvocationException && ex.InnerException != null)
        ex = ex.InnerException;
      return ex.GetType().Name + ": " + ex.Message;
    }

    sealed class PrefixedModuleLog : IModuleLog
    {
      readonly IHostLog log;

      public PrefixedModuleLog(IHostLog log) { this.log = log; }

      public void Info(string message) => log.WriteLine(message);
    }
  }
}
