namespace RhinoPowerToys.Core.Framework
{
  /// <summary>A registered module with its live state, as the host tracks it.</summary>
  public sealed class ModuleEntry
  {
    internal ModuleEntry(PowerToysModule module)
    {
      Module = module;
    }

    public PowerToysModule Module { get; }

    public string Id => Module.Id;

    public string Name => Module.Name;

    public ModuleTier Tier => Module.Tier;

    public ModuleState State { get; internal set; } = ModuleState.Off;

    /// <summary>Why the module is in its state: the exception, the missing control, what it waits for.</summary>
    public string Reason { get; internal set; } = string.Empty;

    /// <summary>The person's switch, as saved. A failure does not change it.</summary>
    public bool Toggle { get; internal set; }

    /// <summary>The module's handlers are attached.</summary>
    public bool IsRunning => State == ModuleState.On;

    /// <summary>
    /// Switched on and not stopped: running, or waiting for a control with the switch on.
    /// What <see cref="ModuleHost.IsModuleEnabled"/> answers for a hosted module.
    /// </summary>
    public bool IsSwitchedOn => State == ModuleState.On || (State == ModuleState.Waiting && Toggle);

    internal ModuleContext Context { get; set; }

    /// <summary>Experimental modules: the self-check has run at least once.</summary>
    internal bool Checked { get; set; }
  }
}
