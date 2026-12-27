using System.Numerics;
using Robust.Client.UserInterface;

namespace Content.Client.UserInterface.Systems.Storage.Controls;

public sealed class StorageGridViewport : Control
{
    private Vector2i _visible;
    private Vector2i _total;
    private Vector2i _offset;
    private Vector2 _cellSize;

    private bool Collapsed => _visible != _total;

    public void SetView(Vector2i visible, Vector2i total, Vector2 cellSize)
    {
        _visible = visible;
        _total = total;
        _cellSize = cellSize;
        _offset = ClampOffset(_offset);
        RectClipContent = Collapsed;

        InvalidateMeasure();
        InvalidateArrange();
    }

    public void SetOffset(Vector2i offset)
    {
        offset = ClampOffset(offset);
        if (offset == _offset)
            return;

        _offset = offset;
        InvalidateArrange();
    }

    private Vector2i ClampOffset(Vector2i offset)
    {
        return new Vector2i(
            Math.Clamp(offset.X, 0, _total.X - _visible.X),
            Math.Clamp(offset.Y, 0, _total.Y - _visible.Y));
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (!Collapsed)
            return base.MeasureOverride(availableSize);

        base.MeasureOverride(new Vector2(float.PositiveInfinity, float.PositiveInfinity));
        return new Vector2(_visible.X * _cellSize.X, _visible.Y * _cellSize.Y);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        if (!Collapsed)
            return base.ArrangeOverride(finalSize);

        var origin = new Vector2(-_offset.X * _cellSize.X, -_offset.Y * _cellSize.Y);
        foreach (var child in Children)
        {
            child.Arrange(UIBox2.FromDimensions(origin, child.DesiredSize));
        }

        return finalSize;
    }
}
