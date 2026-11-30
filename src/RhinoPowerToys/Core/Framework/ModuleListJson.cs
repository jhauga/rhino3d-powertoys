using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace RhinoPowerToys.Core.Framework
{
  /// <summary>The JSON that the scripting object's ListModules returns.</summary>
  public static class ModuleListJson
  {
    /// <summary>
    /// An array with one object per module: id, name, tier, state, enabled (the person's
    /// switch), switchedOn (what IsModuleEnabled answers), reason and hidden.
    /// </summary>
    public static string Write(IEnumerable<ModuleEntry> entries)
    {
      using (var stream = new MemoryStream())
      {
        using (var writer = new Utf8JsonWriter(stream))
        {
          writer.WriteStartArray();
          foreach (var entry in entries)
          {
            writer.WriteStartObject();
            writer.WriteString("id", entry.Id);
            writer.WriteString("name", entry.Name);
            writer.WriteString("tier", entry.Tier.ToString());
            writer.WriteString("state", entry.State.ToString());
            writer.WriteBoolean("enabled", entry.Toggle);
            writer.WriteBoolean("switchedOn", entry.IsSwitchedOn);
            writer.WriteString("reason", entry.Reason ?? string.Empty);
            writer.WriteBoolean("hidden", entry.Module.Hidden);
            writer.WriteEndObject();
          }
          writer.WriteEndArray();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
      }
    }
  }
}
