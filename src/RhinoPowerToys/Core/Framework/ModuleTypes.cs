namespace RhinoPowerToys.Core.Framework
{
  /// <summary>How much a module can be trusted to keep working across Rhino updates.</summary>
  public enum ModuleTier
  {
    /// <summary>Uses public RhinoCommon only.</summary>
    Supported,

    /// <summary>Reaches into Rhino's own user interface; may break after a Rhino update.</summary>
    Experimental,

    /// <summary>Another installed plugin, hosted through Rhino's own load protection.</summary>
    External,
  }

  /// <summary>What a module is doing right now.</summary>
  public enum ModuleState
  {
    Off,
    On,
    Failed,
    NotSupported,
    Waiting,
    RestartRequired,
    Incompatible,
  }

  /// <summary>The state a module that owns its switch reports.</summary>
  public sealed class ModuleReport
  {
    public ModuleReport(ModuleState state, string reason = null)
    {
      State = state;
      Reason = reason ?? string.Empty;
    }

    public ModuleState State { get; }

    public string Reason { get; }
  }

  /// <summary>The kind of result an Experimental module's self-check returns.</summary>
  public enum SelfCheckKind
  {
    Pass,
    Fail,
    NotYet,
  }

  /// <summary>
  /// The result of <see cref="PowerToysModule.Check"/>: Pass, Fail with the missing piece,
  /// or NotYet with what the module is waiting for.
  /// </summary>
  public sealed class SelfCheck
  {
    SelfCheck(SelfCheckKind kind, string reason)
    {
      Kind = kind;
      Reason = reason ?? string.Empty;
    }

    public SelfCheckKind Kind { get; }

    public string Reason { get; }

    public static SelfCheck Pass { get; } = new SelfCheck(SelfCheckKind.Pass, string.Empty);

    public static SelfCheck Fail(string reason) => new SelfCheck(SelfCheckKind.Fail, reason);

    public static SelfCheck NotYet(string reason) => new SelfCheck(SelfCheckKind.NotYet, reason);
  }
}
