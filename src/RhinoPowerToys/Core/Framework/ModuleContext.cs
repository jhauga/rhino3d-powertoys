using System;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// What the host hands a module: its own settings section, a log, and the guard that
  /// every handler goes through.
  /// </summary>
  public sealed class ModuleContext
  {
    readonly ModuleHost host;
    readonly ModuleEntry entry;

    internal ModuleContext(ModuleHost host, ModuleEntry entry, ISettingsSection settings, IModuleLog log)
    {
      this.host = host;
      this.entry = entry;
      Settings = settings;
      Log = log;
    }

    /// <summary>The module's own section, <c>Module.&lt;Id&gt;</c>.</summary>
    public ISettingsSection Settings { get; }

    public IModuleLog Log { get; }

    /// <summary>
    /// A guarded handler: it runs only while the module is on, and an exception turns the
    /// module off with the exception as the reason.
    /// </summary>
    public EventHandler<T> Wrap<T>(EventHandler<T> handler)
    {
      if (handler == null)
        throw new ArgumentNullException(nameof(handler));
      return (sender, args) => host.Guard(entry, () => handler(sender, args));
    }

    /// <summary>A guarded handler; see <see cref="Wrap{T}(EventHandler{T})"/>.</summary>
    public EventHandler Wrap(EventHandler handler)
    {
      if (handler == null)
        throw new ArgumentNullException(nameof(handler));
      return (sender, args) => host.Guard(entry, () => handler(sender, args));
    }

    /// <summary>A guarded action; see <see cref="Wrap{T}(EventHandler{T})"/>.</summary>
    public Action Wrap(Action action)
    {
      if (action == null)
        throw new ArgumentNullException(nameof(action));
      return () => host.Guard(entry, action);
    }

    /// <summary>
    /// Experimental modules waiting on a control call this when the event they named fires.
    /// The host runs the self-check again and turns the module on when it passes.
    /// </summary>
    public void RequestRecheck() => host.Recheck(entry);
  }
}
