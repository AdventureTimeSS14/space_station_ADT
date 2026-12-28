using System.Numerics;
using Content.Client.UserInterface.Systems.Storage;
using Content.Client.UserInterface.Systems.Storage.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Options.UI;

public sealed class StorageSizePreview : BoxContainer
{
    private const float SidebarWidth = 32f;

    private static readonly Vector2 SpriteScale = new(2f, 2f);
    private static readonly Color TileColor = Color.FromHex("#222222");

    private readonly GridContainer _sidebar = new()
    {
        HSeparationOverride = 0,
        VSeparationOverride = 0,
        Columns = 1,
    };

    private readonly GridContainer _tiles = new()
    {
        HSeparationOverride = 0,
        VSeparationOverride = 0,
    };

    private readonly VScrollBar _verticalScroll = new()
    {
        ReservesSpace = false,
        MouseFilter = MouseFilterMode.Ignore,
    };

    private readonly HScrollBar _horizontalScroll = new()
    {
        ReservesSpace = false,
        MouseFilter = MouseFilterMode.Ignore,
        Margin = new Thickness(SidebarWidth, 0f, 0f, 0f),
    };

    private Vector2i _windowSize;
    private bool _opaque;

    public StorageSizePreview()
    {
        Orientation = LayoutOrientation.Vertical;

        AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            Children =
            {
                _sidebar,
                _tiles,
                _verticalScroll,
            },
        });
        AddChild(_horizontalScroll);
    }

    public void SetWindow(Vector2i size, bool opaque)
    {
        if (size == _windowSize && opaque == _opaque)
            return;

        _windowSize = size;
        _opaque = opaque;
        Rebuild();
    }

    protected override void OnThemeUpdated()
    {
        base.OnThemeUpdated();
        Rebuild();
    }

    private void Rebuild()
    {
        if (_windowSize.X <= 0 || _windowSize.Y <= 0)
            return;

        var full = new Vector2i(StorageUIController.MaxCompactColumns, StorageUIController.MaxCompactRows);
        var last = _windowSize.Y - 1;

        _sidebar.RemoveAllChildren();
        for (var y = 0; y <= last; y++)
        {
            var part = y == 0 ? "sidebar_top" : y == last ? "sidebar_bottom" : "sidebar_mid";
            _sidebar.AddChild(CreateSprite(GetSprite(part)));
        }

        _sidebar.GetChild(0).AddChild(CreateSprite(GetSprite("exit")));
        if (_windowSize != full)
            _sidebar.GetChild(last).AddChild(CreateSprite(Theme.ResolveTexture(StorageWindow.ExpandTexturePath)));

        _tiles.RemoveAllChildren();
        _tiles.Columns = _windowSize.X;
        var tile = GetSprite(_opaque ? "tile_empty_opaque" : "tile_empty");
        for (var i = 0; i < _windowSize.X * _windowSize.Y; i++)
        {
            var sprite = CreateSprite(tile);
            sprite.ModulateSelfOverride = TileColor;
            _tiles.AddChild(sprite);
        }

        StorageWindow.SetScrollRange(_verticalScroll, _windowSize.Y, full.Y);
        StorageWindow.SetScrollRange(_horizontalScroll, _windowSize.X, full.X);
    }

    private Texture? GetSprite(string name)
    {
        return Theme.ResolveTextureOrNull($"Storage/{name}")?.Texture;
    }

    private static TextureRect CreateSprite(Texture? texture)
    {
        return new TextureRect
        {
            Texture = texture,
            TextureScale = SpriteScale,
        };
    }
}
