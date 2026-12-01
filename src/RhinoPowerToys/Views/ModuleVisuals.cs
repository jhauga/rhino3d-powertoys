using System;
using System.IO;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Views
{
  /// <summary>
  /// The dashboard's only fixed colors: one per tier. Each carries white text at 4.5:1 or
  /// better (WCAG AA for small text), so the chips read the same in light and dark mode.
  /// Everything else follows the system and Rhino color scheme.
  /// </summary>
  public static class TierColors
  {
    /// <summary>#1A7F37, 5.0:1 against white.</summary>
    public static readonly Color Supported = Color.FromArgb(0x1A, 0x7F, 0x37);

    /// <summary>#9A6700, 4.9:1 against white.</summary>
    public static readonly Color Experimental = Color.FromArgb(0x9A, 0x67, 0x00);

    /// <summary>#0969DA, 5.2:1 against white.</summary>
    public static readonly Color External = Color.FromArgb(0x09, 0x69, 0xDA);

    public static readonly Color Text = Colors.White;

    public static Color For(ModuleTier tier)
    {
      switch (tier)
      {
        case ModuleTier.Experimental:
          return Experimental;
        case ModuleTier.External:
          return External;
        default:
          return Supported;
      }
    }
  }

  /// <summary>A small rounded label naming a tier, such as "Supported".</summary>
  public sealed class TierChip : Drawable
  {
    const float Radius = 4f;
    readonly Font font = SystemFonts.Bold(8f);
    readonly Color fill;
    readonly string text;

    public TierChip(ModuleTier tier)
    {
      fill = TierColors.For(tier);
      text = ModuleStatus.TierLabel(tier);
      var measured = font.MeasureString(text);
      Size = new Size((int)Math.Ceiling(measured.Width) + 12, (int)Math.Ceiling(measured.Height) + 4);
      ToolTip = text + ": " + ModuleStatus.TierSentence(tier);
      Paint += OnPaint;
    }

    void OnPaint(object sender, PaintEventArgs e)
    {
      var g = e.Graphics;
      g.AntiAlias = true;
      var box = new RectangleF(0, 0, Width - 1, Height - 1);
      g.FillPath(fill, GraphicsPath.GetRoundRect(box, Radius));
      var measured = font.MeasureString(text);
      g.DrawText(font, TierColors.Text, (Width - measured.Width) / 2f, (Height - measured.Height) / 2f, text);
    }
  }

  /// <summary>
  /// A module's icon: the embedded picture RhinoPowerToys.Resources.Modules.&lt;Id&gt;-&lt;px&gt;.png
  /// (24, 48 and 96 px) when there is one, else a tile in the tier's color with the module's
  /// first letter.
  /// </summary>
  public sealed class ModuleTile : Drawable
  {
    const float Radius = 4f;
    readonly Bitmap picture;
    readonly Color fill;
    readonly string letter;
    readonly Font font;

    public ModuleTile(string id, string name, ModuleTier tier, int size)
    {
      Size = new Size(size, size);
      picture = LoadPicture(id, size);
      fill = TierColors.For(tier);
      letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
      font = SystemFonts.Bold(size * 0.42f);
      Paint += OnPaint;
    }

    /// <summary>A tile for the General entry: the product's own mark.</summary>
    public static ModuleTile General(int size) => new ModuleTile("General", "General", ModuleTier.Supported, size);

    void OnPaint(object sender, PaintEventArgs e)
    {
      var g = e.Graphics;
      g.AntiAlias = true;
      var box = new RectangleF(0, 0, Width, Height);
      if (picture != null)
      {
        g.ImageInterpolation = ImageInterpolation.High;
        g.DrawImage(picture, box);
        return;
      }
      g.FillPath(fill, GraphicsPath.GetRoundRect(new RectangleF(0, 0, Width - 1, Height - 1), Radius));
      var measured = font.MeasureString(letter);
      g.DrawText(font, TierColors.Text, (Width - measured.Width) / 2f, (Height - measured.Height) / 2f, letter);
    }

    /// <summary>Embedded picture sizes, smallest first.</summary>
    static readonly int[] PictureSizes = { 24, 48, 96 };

    /// <summary>
    /// The smallest embedded picture at least as large as the tile is drawn on this screen,
    /// or the largest there is; null when the module has none.
    /// </summary>
    static Bitmap LoadPicture(string id, int size)
    {
      float scale = 1f;
      try
      {
        scale = Math.Max(1f, Screen.PrimaryScreen?.LogicalPixelSize ?? 1f);
      }
      catch (Exception)
      {
      }
      int wanted = (int)Math.Ceiling(size * scale);
      var order = PictureSizes.Where(px => px >= wanted).Concat(PictureSizes.Where(px => px < wanted).Reverse());
      foreach (int px in order)
      {
        var picture = LoadResource("RhinoPowerToys.Resources.Modules." + id + "-" + px + ".png");
        if (picture != null)
          return picture;
      }
      return null;
    }

    static Bitmap LoadResource(string name)
    {
      try
      {
        using (var stream = typeof(ModuleTile).Assembly.GetManifestResourceStream(name))
        {
          if (stream == null)
            return null;
          var copy = new MemoryStream();
          stream.CopyTo(copy);
          copy.Position = 0;
          return new Bitmap(copy);
        }
      }
      catch (Exception)
      {
        return null;
      }
    }
  }
}
