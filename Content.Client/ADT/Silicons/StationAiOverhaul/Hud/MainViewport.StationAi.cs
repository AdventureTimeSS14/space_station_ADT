using Content.Client.Viewport;

namespace Content.Client.UserInterface.Controls;

public sealed partial class MainViewport
{
    private bool _fillViewport;

    public bool FillViewport
    {
        get => _fillViewport;
        set
        {
            if (_fillViewport == value)
                return;

            _fillViewport = value;
            UpdateCfg();
        }
    }

    private bool TryConfigureStationAiViewport(bool renderScaleUp, string filterMode)
    {
        if (!FillViewport)
            return false;

        Viewport.FixedStretchSize = null;
        Viewport.StretchMode = filterMode == "bilinear"
            ? ScalingViewportStretchMode.Bilinear
            : ScalingViewportStretchMode.Nearest;
        Viewport.IgnoreDimension = PixelSize.X * (float) Viewport.ViewportSize.Y >= PixelSize.Y * (float) Viewport.ViewportSize.X
            ? ScalingViewportIgnoreDimension.Vertical
            : ScalingViewportIgnoreDimension.Horizontal;
        Viewport.RenderScaleMode = renderScaleUp
            ? ScalingViewportRenderScaleMode.CeilInt
            : ScalingViewportRenderScaleMode.Fixed;
        if (!renderScaleUp)
            Viewport.FixedRenderScale = 1;

        return true;
    }
}
