using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace RhinoPowerToys.Core.Plugins
{
  public enum MarkerKind
  {
    /// <summary>A plugin file with no .NET metadata, such as Rhino's own C++ plugins.</summary>
    NotDotNet,

    /// <summary>A .NET plugin without the module marker.</summary>
    NoMarker,

    /// <summary>Marked with the contract version this release reads.</summary>
    Compatible,

    /// <summary>Marked with another contract version.</summary>
    Incompatible,

    /// <summary>The file could not be read.</summary>
    Unreadable,
  }

  /// <summary>What the marker reader found in one file.</summary>
  public sealed class MarkerResult
  {
    public MarkerResult(MarkerKind kind, string version = null, string error = null)
    {
      Kind = kind;
      Version = version ?? string.Empty;
      Error = error ?? string.Empty;
    }

    public MarkerKind Kind { get; }

    /// <summary>The contract version the marker names, when there is a marker.</summary>
    public string Version { get; }

    public string Error { get; }

    public bool IsModule => Kind == MarkerKind.Compatible || Kind == MarkerKind.Incompatible;
  }

  /// <summary>
  /// Reads the module marker,
  /// <c>[assembly: AssemblyMetadata("RhinoPowerToys.Module", "1")]</c>, straight from a
  /// plugin file's metadata, without loading or running the plugin.
  /// </summary>
  public static class ModuleMarkerReader
  {
    public const string MarkerKey = "RhinoPowerToys.Module";

    /// <summary>The module contract version this release reads.</summary>
    public const string ContractVersion = "1";

    public static MarkerResult Read(string path)
    {
      try
      {
        using (var stream = File.OpenRead(path))
        using (var pe = new PEReader(stream))
        {
          if (!pe.HasMetadata)
            return new MarkerResult(MarkerKind.NotDotNet);
          var md = pe.GetMetadataReader();
          if (!md.IsAssembly)
            return new MarkerResult(MarkerKind.NotDotNet);
          foreach (var handle in md.GetAssemblyDefinition().GetCustomAttributes())
          {
            var attribute = md.GetCustomAttribute(handle);
            if (!IsAssemblyMetadata(md, attribute))
              continue;
            if (!TryReadPair(md, attribute, out var key, out var value) || key != MarkerKey)
              continue;
            return value == ContractVersion
              ? new MarkerResult(MarkerKind.Compatible, value)
              : new MarkerResult(MarkerKind.Incompatible, value);
          }
          return new MarkerResult(MarkerKind.NoMarker);
        }
      }
      catch (BadImageFormatException)
      {
        return new MarkerResult(MarkerKind.NotDotNet);
      }
      catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
      {
        return new MarkerResult(MarkerKind.Unreadable, null, ex.GetType().Name + ": " + ex.Message);
      }
    }

    static bool IsAssemblyMetadata(MetadataReader md, CustomAttribute attribute)
    {
      EntityHandle type;
      if (attribute.Constructor.Kind == HandleKind.MemberReference)
        type = md.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
      else if (attribute.Constructor.Kind == HandleKind.MethodDefinition)
        type = md.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType();
      else
        return false;

      string name, space;
      if (type.Kind == HandleKind.TypeReference)
      {
        var reference = md.GetTypeReference((TypeReferenceHandle)type);
        name = md.GetString(reference.Name);
        space = md.GetString(reference.Namespace);
      }
      else if (type.Kind == HandleKind.TypeDefinition)
      {
        var definition = md.GetTypeDefinition((TypeDefinitionHandle)type);
        name = md.GetString(definition.Name);
        space = md.GetString(definition.Namespace);
      }
      else
      {
        return false;
      }
      return name == "AssemblyMetadataAttribute" && space == "System.Reflection";
    }

    /// <summary>The two string arguments of AssemblyMetadataAttribute(string key, string value).</summary>
    static bool TryReadPair(MetadataReader md, CustomAttribute attribute, out string key, out string value)
    {
      key = value = null;
      try
      {
        var blob = md.GetBlobReader(attribute.Value);
        if (blob.ReadUInt16() != 1)
          return false;
        key = blob.ReadSerializedString();
        value = blob.ReadSerializedString();
        return true;
      }
      catch (BadImageFormatException)
      {
        return false;
      }
    }
  }

  /// <summary>Marker results by path, kept while the file's size and write time stay the same.</summary>
  public sealed class MarkerCache
  {
    readonly Dictionary<string, (long Length, DateTime Written, MarkerResult Result)> entries =
      new Dictionary<string, (long, DateTime, MarkerResult)>(StringComparer.OrdinalIgnoreCase);

    public int Reads { get; private set; }

    public MarkerResult Read(string path)
    {
      FileInfo file;
      try
      {
        file = new FileInfo(path);
        if (!file.Exists)
          return new MarkerResult(MarkerKind.Unreadable, null, "the file does not exist");
      }
      catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
      {
        return new MarkerResult(MarkerKind.Unreadable, null, ex.Message);
      }
      if (entries.TryGetValue(path, out var cached) && cached.Length == file.Length && cached.Written == file.LastWriteTimeUtc)
        return cached.Result;
      Reads++;
      var result = ModuleMarkerReader.Read(path);
      entries[path] = (file.Length, file.LastWriteTimeUtc, result);
      return result;
    }
  }

  /// <summary>The plugins Power Toys has seen, so a new one is announced once.</summary>
  public sealed class SeenList
  {
    readonly HashSet<Guid> ids = new HashSet<Guid>();

    public static SeenList Load(IEnumerable<string> saved)
    {
      var list = new SeenList();
      foreach (var text in saved ?? Enumerable.Empty<string>())
        if (Guid.TryParse(text, out var id))
          list.ids.Add(id);
      return list;
    }

    public int Count => ids.Count;

    public bool Contains(Guid id) => ids.Contains(id);

    /// <summary>True when the plugin was not seen before.</summary>
    public bool Add(Guid id) => ids.Add(id);

    public string[] Save() => ids.Select(i => i.ToString("D")).OrderBy(s => s, StringComparer.Ordinal).ToArray();
  }
}
