using System;
using System.Collections.Generic;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// Follows Rhino's BeginCommand and EndCommand as a stack and says whether any command
  /// from a set (Import, Paste, Undo and so on) is running, however deeply nested. A
  /// command that ends without having been seen to begin is ignored.
  /// </summary>
  public sealed class CommandSkipTracker
  {
    readonly HashSet<string> names;
    readonly List<(Guid Id, string Name, bool Skip)> stack = new List<(Guid, string, bool)>();
    int skipping;

    public CommandSkipTracker(IEnumerable<string> commandNames)
    {
      names = new HashSet<string>(commandNames ?? new string[0], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A command from the set is running.</summary>
    public bool Active => skipping > 0;

    /// <summary>How many commands are running, of any kind.</summary>
    public int Depth => stack.Count;

    public bool IsSkipped(string commandName) => commandName != null && names.Contains(commandName);

    public void Begin(Guid commandId, string commandName)
    {
      bool skip = IsSkipped(commandName);
      stack.Add((commandId, commandName ?? string.Empty, skip));
      if (skip)
        skipping++;
    }

    public void End(Guid commandId, string commandName)
    {
      for (int i = stack.Count - 1; i >= 0; i--)
      {
        var item = stack[i];
        bool sameCommand = commandId != Guid.Empty
          ? item.Id == commandId
          : string.Equals(item.Name, commandName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        if (!sameCommand)
          continue;
        // Anything above it on the stack ended without an EndCommand of its own.
        for (int j = stack.Count - 1; j >= i; j--)
        {
          if (stack[j].Skip)
            skipping--;
          stack.RemoveAt(j);
        }
        return;
      }
    }

    public void Clear()
    {
      stack.Clear();
      skipping = 0;
    }
  }
}
