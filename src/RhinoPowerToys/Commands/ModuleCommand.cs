using Rhino;
using Rhino.Commands;
using RhinoPowerToys.Core.Framework;
using RhinoPowerToys.Core.Runtime;

namespace RhinoPowerToys.Commands
{
  /// <summary>
  /// A command that belongs to a module. Rhino cannot unregister a command, so the command
  /// stays when its module is off: it then says so and cancels. The body runs through the
  /// host's guard, so an exception turns the module off and the command fails cleanly.
  /// </summary>
  public abstract class ModuleCommand : Command
  {
    /// <summary>The id of the module this command belongs to.</summary>
    protected abstract string ModuleId { get; }

    protected abstract Result RunModuleCommand(RhinoDoc doc, RunMode mode);

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
      var host = RhinoPowerToysPlugin.Instance?.Host;
      var entry = host?.Find(ModuleId);
      if (entry == null)
      {
        RhinoLog.Instance.WriteLine(EnglishName + " is not available: its module is not registered.");
        return Result.Failure;
      }
      if (entry.State == ModuleState.Failed)
      {
        RhinoLog.Instance.WriteLine(entry.Name + " stopped after an error. Turn it on again in the PowerToys command.");
        return Result.Cancel;
      }
      if (!entry.IsRunning)
      {
        RhinoLog.Instance.WriteLine(entry.Name + " is turned off. Turn it on in the PowerToys command.");
        return Result.Cancel;
      }
      return host.Run(entry.Module, () => RunModuleCommand(doc, mode), Result.Failure);
    }
  }
}
