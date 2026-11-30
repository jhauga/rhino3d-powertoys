namespace RhinoPowerToys.Core.Layers
{
  /// <summary>What a new sublayer's colors become, in ARGB integers.</summary>
  public readonly struct ParentColorResult
  {
    public ParentColorResult(bool changeColor, int color, bool changePrintColor, int printColor)
    {
      ChangeColor = changeColor;
      Color = color;
      ChangePrintColor = changePrintColor;
      PrintColor = printColor;
    }

    public bool ChangeColor { get; }

    public int Color { get; }

    public bool ChangePrintColor { get; }

    public int PrintColor { get; }

    public bool Changes => ChangeColor || ChangePrintColor;

    public static ParentColorResult None => new ParentColorResult(false, 0, false, 0);
  }

  /// <summary>
  /// The Preserve Parent Layer Color rule. A new sublayer that still has Rhino's default
  /// new-layer color takes its parent's color; one that came with a color of its own (Rhino
  /// 8's random color, or a color a script chose) keeps it unless overriding is on. The print
  /// color follows the same way when copying it is on.
  /// </summary>
  public static class ParentColorRule
  {
    public static ParentColorResult Decide(
      int layerColor, int layerPrintColor,
      int defaultColor, int defaultPrintColor,
      int parentColor, int parentPrintColor,
      bool copyPrintColor, bool overrideOwnColors)
    {
      bool hasDefaultColor = SameRgb(layerColor, defaultColor);
      if (!hasDefaultColor && !overrideOwnColors)
        return ParentColorResult.None;

      bool changeColor = !SameRgb(layerColor, parentColor);
      bool changePrint = copyPrintColor
        && (overrideOwnColors || SameRgb(layerPrintColor, defaultPrintColor))
        && !SameRgb(layerPrintColor, parentPrintColor);
      return new ParentColorResult(changeColor, parentColor, changePrint, parentPrintColor);
    }

    /// <summary>Compares red, green and blue; Rhino keeps layer colors opaque.</summary>
    public static bool SameRgb(int a, int b) => (a & 0x00FFFFFF) == (b & 0x00FFFFFF);
  }
}
