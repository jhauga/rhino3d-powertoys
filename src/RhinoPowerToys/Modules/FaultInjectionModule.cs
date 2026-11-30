using System;
using Rhino;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// A hidden module for the test suites, registered only when Rhino starts with the
  /// environment variable _RHINO_POWERTOYS_TEST_MODULES=1. It counts Idle ticks while it is
  /// on, and throws on request in Enable, in its Idle handler, in Disable or in a command
  /// body, so the suites can show that a failing module is turned off while Rhino and the
  /// other modules carry on.
  /// </summary>
  public sealed class FaultInjectionModule : PowerToysModule
  {
    readonly string id;
    readonly string name;
    EventHandler idleHandler;

    public FaultInjectionModule(string id, string name)
    {
      this.id = id;
      this.name = name;
    }

    public override string Id => id;

    public override string Name => name;

    public override string Description => "A hidden test module that throws on request.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => false;

    public override bool Hidden => true;

    public bool ThrowInEnable { get; set; }

    public bool ThrowInIdle { get; set; }

    public bool ThrowInDisable { get; set; }

    public bool ThrowInCommand { get; set; }

    /// <summary>Idle ticks seen while on. Stops growing once the handler is detached.</summary>
    public int IdleTicks { get; private set; }

    public int EnableCount { get; private set; }

    public int DisableCount { get; private set; }

    /// <summary>The Idle handler is attached.</summary>
    public bool Attached => idleHandler != null;

    /// <summary>Clears every fault and counter.</summary>
    public void Reset()
    {
      ThrowInEnable = ThrowInIdle = ThrowInDisable = ThrowInCommand = false;
      IdleTicks = EnableCount = DisableCount = 0;
    }

    /// <summary>Runs a command body through the host's guard, as a module command does. False when it threw.</summary>
    public bool RunCommand(ModuleHost host)
    {
      return host.Run(this, () =>
      {
        if (ThrowInCommand)
          throw new InvalidOperationException("fault injected in a command");
      });
    }

    protected internal override void Enable(ModuleContext context)
    {
      EnableCount++;
      // Attached before the throw, so a failed Enable shows that Disable detaches it again.
      idleHandler = context.Wrap(OnIdle);
      RhinoApp.Idle += idleHandler;
      if (ThrowInEnable)
        throw new InvalidOperationException("fault injected in Enable");
    }

    protected internal override void Disable()
    {
      DisableCount++;
      if (idleHandler != null)
      {
        RhinoApp.Idle -= idleHandler;
        idleHandler = null;
      }
      if (ThrowInDisable)
        throw new InvalidOperationException("fault injected in Disable");
    }

    void OnIdle(object sender, EventArgs e)
    {
      IdleTicks++;
      if (ThrowInIdle)
        throw new InvalidOperationException("fault injected in an Idle handler");
    }
  }
}
