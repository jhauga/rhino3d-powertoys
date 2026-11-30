using System;
using System.Collections.Generic;
using Rhino;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>
  /// Runs actions on the next RhinoApp.Idle, outside the event that queued them. Attached
  /// to Idle only while something is waiting. Each action is guarded: one that throws is
  /// printed and the others still run. Module actions should come from
  /// ModuleContext.Wrap, so a throw also turns their module off.
  /// </summary>
  public sealed class IdleQueue
  {
    readonly Queue<Action> pending = new Queue<Action>();
    readonly IHostLog log;
    bool attached;

    public IdleQueue(IHostLog log)
    {
      this.log = log;
    }

    public int Count => pending.Count;

    public void Enqueue(Action action)
    {
      if (action == null)
        return;
      pending.Enqueue(action);
      if (!attached)
      {
        RhinoApp.Idle += OnIdle;
        attached = true;
      }
    }

    /// <summary>Drops everything still waiting and detaches from Idle.</summary>
    public void Clear()
    {
      pending.Clear();
      Detach();
    }

    void Detach()
    {
      if (attached)
      {
        RhinoApp.Idle -= OnIdle;
        attached = false;
      }
    }

    void OnIdle(object sender, EventArgs e)
    {
      // Actions queued while these run wait for the next Idle.
      int count = pending.Count;
      for (int i = 0; i < count && pending.Count > 0; i++)
      {
        var action = pending.Dequeue();
        try
        {
          action();
        }
        catch (Exception ex)
        {
          log.WriteLine("an idle task stopped: " + ModuleHost.Describe(ex));
        }
      }
      if (pending.Count == 0)
        Detach();
    }
  }
}
