using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using RhinoPowerToys.Core.Paste;
using RhinoPowerToys.Modules;

namespace RhinoPowerToys.Core.Runtime
{
  /// <summary>What a paste made.</summary>
  public sealed class PasteOutcome
  {
    public bool Ok { get; internal set; }

    /// <summary>The line to print, starting with what was made.</summary>
    public string Message { get; internal set; } = string.Empty;

    public List<Guid> Objects { get; } = new List<Guid>();

    public List<Guid> NewLayers { get; } = new List<Guid>();

    /// <summary>The degree of a pasted curve, for the record.</summary>
    public int CurveDegree { get; internal set; }
  }

  /// <summary>
  /// Makes what Advanced Paste offers, inside whatever undo record is open (the PasteAs
  /// command's), so every paste undoes in one step. Coordinates are world coordinates.
  /// </summary>
  public static class PasteOutputs
  {
    public static PasteParse Read(string text) => ClipboardParser.Parse(text, LayerRename.IsValidLayerName);

    /// <param name="textPoint">Where a Text object goes; only Text needs it.</param>
    public static PasteOutcome Make(RhinoDoc doc, PasteParse parse, PasteFormat format, Point3d? textPoint = null)
    {
      var outcome = new PasteOutcome();
      var points = parse.Points.Select(p => new Point3d(p.X, p.Y, p.Z)).ToList();
      switch (format)
      {
        case PasteFormat.Points:
          foreach (var point in points)
          {
            var id = doc.Objects.AddPoint(point);
            if (id != Guid.Empty)
              outcome.Objects.Add(id);
          }
          outcome.Ok = outcome.Objects.Count > 0;
          outcome.Message = "Pasted " + Plural(outcome.Objects.Count, "point") + ".";
          break;

        case PasteFormat.Polyline:
          if (points.Count >= 2)
          {
            var id = doc.Objects.AddPolyline(points);
            if (id != Guid.Empty)
              outcome.Objects.Add(id);
          }
          outcome.Ok = outcome.Objects.Count > 0;
          outcome.Message = outcome.Ok ? "Pasted a polyline through " + Plural(points.Count, "point") + "." : "A polyline needs at least 2 points.";
          break;

        case PasteFormat.Curve:
          {
            Curve curve = null;
            if (points.Count == 2)
              curve = new LineCurve(points[0], points[1]);
            else if (points.Count > 2)
              curve = Curve.CreateInterpolatedCurve(points, 3);
            if (curve != null)
            {
              var id = doc.Objects.AddCurve(curve);
              if (id != Guid.Empty)
              {
                outcome.Objects.Add(id);
                outcome.CurveDegree = curve.Degree;
              }
            }
            outcome.Ok = outcome.Objects.Count > 0;
            outcome.Message = outcome.Ok
              ? (points.Count == 2 ? "Pasted a line through 2 points." : "Pasted an interpolated curve (degree " + outcome.CurveDegree + ") through " + points.Count + " points.")
              : "A curve needs at least 2 points.";
            break;
          }

        case PasteFormat.Text:
          {
            var viewport = doc.Views.ActiveView?.ActiveViewport;
            var plane = viewport?.ConstructionPlane() ?? Plane.WorldXY;
            plane.Origin = textPoint ?? plane.Origin;
            var entity = TextEntity.Create(parse.Text, plane, doc.DimStyles.Current, false, 0, 0);
            if (entity != null)
            {
              var id = doc.Objects.AddText(entity);
              if (id != Guid.Empty)
                outcome.Objects.Add(id);
            }
            outcome.Ok = outcome.Objects.Count > 0;
            outcome.Message = outcome.Ok ? "Pasted the text." : "Could not make a Text object from the clipboard text.";
            break;
          }

        case PasteFormat.LayerColor:
          {
            if (!parse.Color.HasValue)
            {
              outcome.Message = "The clipboard holds no color.";
              break;
            }
            var color = Color.FromArgb(parse.Color.Value);
            var ids = LayerRename.SelectedIds(doc);
            if (ids.Count == 0)
              ids.Add(doc.Layers.CurrentLayer.Id);
            int count = 0;
            foreach (var id in ids)
            {
              var layer = doc.Layers.FindId(id);
              if (layer == null || layer.IsDeleted || layer.IsReference)
                continue;
              layer.Color = color;
              count++;
            }
            doc.Views.Redraw();
            outcome.Ok = count > 0;
            outcome.Message = "Set the color of " + Plural(count, "layer") + " to " + ClipboardParser.ColorHex(parse.Color.Value) + ".";
            break;
          }

        case PasteFormat.Layers:
          {
            int reused = 0;
            foreach (var path in parse.LayerPaths)
              reused += MakePath(doc, path, outcome.NewLayers) ? 1 : 0;
            int colored = ParentLayerColorModule.ApplyParentColor(doc, outcome.NewLayers);
            outcome.Ok = outcome.NewLayers.Count > 0 || reused > 0;
            outcome.Message = "Made " + Plural(outcome.NewLayers.Count, "layer")
              + (reused > 0 ? ", " + Plural(reused, "path") + " already there" : string.Empty)
              + (colored > 0 ? "; " + Plural(colored, "new sublayer") + " took the parent's color" : string.Empty) + ".";
            break;
          }
      }
      return outcome;
    }

    /// <summary>Makes every missing level of a path; returns true when the whole path was already there.</summary>
    static bool MakePath(RhinoDoc doc, string path, List<Guid> made)
    {
      var parent = Guid.Empty;
      string prefix = string.Empty;
      bool existed = true;
      foreach (var part in path.Split(new[] { "::" }, StringSplitOptions.None))
      {
        var full = prefix.Length == 0 ? part : prefix + "::" + part;
        int index = doc.Layers.FindByFullPath(full, -1);
        if (index < 0)
        {
          existed = false;
          var layer = new Layer { Name = part, ParentLayerId = parent };
          index = doc.Layers.Add(layer);
          if (index < 0)
            return false;
          made.Add(doc.Layers[index].Id);
        }
        parent = doc.Layers[index].Id;
        prefix = full;
      }
      return existed;
    }

    static string Plural(int count, string noun) => count + " " + noun + (count == 1 ? string.Empty : "s");

    /// <summary>The words the dialog and the command line use for a format.</summary>
    public static string Describe(PasteParse parse, PasteFormat format)
    {
      int points = parse.Points.Count;
      switch (format)
      {
        case PasteFormat.Points:
          return "Points (" + points + ")";
        case PasteFormat.Polyline:
          return "Polyline through " + points + " points";
        case PasteFormat.Curve:
          return points == 2 ? "Line through 2 points" : "Interpolated curve through " + points + " points";
        case PasteFormat.Text:
          return "Text, at a point you pick";
        case PasteFormat.LayerColor:
          return "Layer color " + (parse.Color.HasValue ? ClipboardParser.ColorHex(parse.Color.Value) : string.Empty) + ", for the selected layers or the current one";
        case PasteFormat.Layers:
          return "Layers (" + parse.LayerPaths.Count + ")";
        default:
          return format.ToString();
      }
    }
  }
}
