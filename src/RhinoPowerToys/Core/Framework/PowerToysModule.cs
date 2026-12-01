namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// One switchable piece of Power Toys. The host calls <see cref="Enable"/> when the module
  /// is turned on and <see cref="Disable"/> when it is turned off, at once, so a toggle is
  /// live. Every handler a module attaches goes through <see cref="ModuleContext.Wrap(System.Action)"/>
  /// so an exception turns the module off instead of reaching Rhino.
  /// </summary>
  public abstract class PowerToysModule
  {
    /// <summary>Letters and digits only. Never changes: settings and macros use it.</summary>
    public abstract string Id { get; }

    public abstract string Name { get; }

    public abstract string Description { get; }

    public abstract ModuleTier Tier { get; }

    /// <summary>Whether the module is on before the person has ever switched it.</summary>
    public abstract bool DefaultEnabled { get; }

    /// <summary>Hidden modules work like the others but do not appear on the dashboard.</summary>
    public virtual bool Hidden => false;

    /// <summary>
    /// Experimental modules: can the controls this module needs be found? The host calls it
    /// before <see cref="Enable"/>, and again whenever the module asks for a recheck.
    /// </summary>
    public virtual SelfCheck Check() => SelfCheck.Pass;

    /// <summary>
    /// Called once when the host registers the module, on or off, with the same context
    /// Enable gets. A module that shows settings on the dashboard keeps it, so the settings
    /// can be changed while the module is off.
    /// </summary>
    protected internal virtual void OnRegistered(ModuleContext context)
    {
    }

    /// <summary>
    /// True for a module whose on and off live somewhere else, such as an external plugin's
    /// load protection in Rhino. The host then stores no switch for it, never calls
    /// <see cref="Enable"/> at startup, and never calls <see cref="Disable"/> on a failure or
    /// at shutdown; it calls them only when the person flips the switch, and reads the
    /// state back from <see cref="Report"/>.
    /// </summary>
    public virtual bool OwnsSwitch => false;

    /// <summary>When <see cref="OwnsSwitch"/>: whether the module is switched on, as read now.</summary>
    protected internal virtual bool ReadSwitch() => DefaultEnabled;

    /// <summary>When <see cref="OwnsSwitch"/>: the state and reason the module is in now.</summary>
    protected internal virtual ModuleReport Report() => null;

    /// <summary>Attaches the module's handlers. Called on Rhino's UI thread.</summary>
    protected internal abstract void Enable(ModuleContext context);

    /// <summary>
    /// Detaches every handler <see cref="Enable"/> attached. Also called after a failure,
    /// possibly after a partial Enable, so it must tolerate handlers that were never attached.
    /// </summary>
    protected internal abstract void Disable();
  }
}
