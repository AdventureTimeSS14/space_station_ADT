using Content.Client.ADT.Paint;

namespace Content.Client.Clothing.Systems;

public sealed partial class ChameleonClothingSystem
{
    [Dependency] private PaintedVisualizerSystem _adtPaint = default!;

    private void RefreshAdtPaint(EntityUid uid)
    {
        _adtPaint.RefreshPaintAfterSpriteChange(uid);
    }
}
