using System;
using Rhino;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>
  /// The only way a module changes a document: every change of one action goes inside one
  /// scope, so it undoes in one step.
  /// <code>
  /// using (UndoScope.Begin(doc, "Power Toys: parent layer color"))
  /// {
  ///   // every change of one action
  /// }
  /// </code>
  /// Inside a running command Rhino already records one undo step for the whole command,
  /// so the scope adds nothing. Anywhere else (an Idle handler, an event of a modeless
  /// window) it opens a record and closes it on Dispose.
  /// </summary>
  public sealed class UndoScope : IDisposable
  {
    RhinoDoc doc;
    uint serial;

    UndoScope(RhinoDoc doc, uint serial)
    {
      this.doc = doc;
      this.serial = serial;
    }

    /// <summary>True when the changes join a record that was already open (a command, or an outer scope).</summary>
    public bool Nested => serial == 0;

    /// <summary>The record this scope opened, or 0 when nested.</summary>
    public uint SerialNumber => serial;

    public static UndoScope Begin(RhinoDoc doc, string name)
    {
      if (doc == null)
        return new UndoScope(null, 0);

      // A command (or an outer scope) is recording: its record takes these changes too.
      // Undo switched off: there is nothing to record into.
      if (doc.UndoRecordingIsActive || !doc.UndoRecordingEnabled)
        return new UndoScope(doc, 0);

      uint opened = doc.BeginUndoRecord(name ?? "Power Toys");
      // Rhino 8.37 has been seen returning 0 while opening a record anyway; the record
      // then shows as the current one and must still be closed.
      if (opened == 0 && doc.UndoRecordingIsActive)
        opened = doc.CurrentUndoRecordSerialNumber;
      return new UndoScope(doc, opened);
    }

    public void Dispose()
    {
      if (doc != null && serial != 0)
        doc.EndUndoRecord(serial);
      serial = 0;
      doc = null;
    }
  }
}
