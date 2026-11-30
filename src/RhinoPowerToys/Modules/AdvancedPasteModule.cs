using RhinoPowerToys.Core.Framework;

namespace RhinoPowerToys.Modules
{
  /// <summary>
  /// Advanced Paste: the PasteAs and -PasteAs commands, which turn clipboard text into
  /// points, a polyline, a curve, a Text object, a layer color or layers. The module
  /// attaches nothing; switching it off makes the commands say so and cancel.
  /// </summary>
  public sealed class AdvancedPasteModule : PowerToysModule
  {
    public override string Id => ModuleIds.AdvancedPaste;

    public override string Name => "Advanced Paste";

    public override string Description =>
      "PasteAs reads text from the clipboard and shows what it can become: points (one per line, " +
      "x,y,z or x y z, with an optional header), a polyline or an interpolated curve through them, a " +
      "Text object, a layer color (#FF8800 or 255,136,0) for the selected layers, or layers (one path " +
      "per line, :: between levels). It shows the first rows and every line it would skip before " +
      "anything is made, and each paste undoes in one step.";

    public override ModuleTier Tier => ModuleTier.Supported;

    public override bool DefaultEnabled => true;

    protected internal override void Enable(ModuleContext context)
    {
    }

    protected internal override void Disable()
    {
    }
  }
}
