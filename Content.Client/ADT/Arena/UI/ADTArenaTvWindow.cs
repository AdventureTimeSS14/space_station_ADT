using System.Numerics;
using Content.Client.Viewport;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Graphics;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Arena.UI;

public sealed class ADTArenaTvWindow : DefaultWindow
{
    private const int PixelsPerTile = 32;

    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly ScalingViewport _viewport;
    private readonly ADTArenaTanksScreenCanvas _canvas = new();
    private readonly Robust.Shared.Graphics.Eye _eye = new()
    {
        DrawFov = false,
        DrawLight = true,
    };

    private EntityUid _tv;

    public ADTArenaTvWindow()
    {
        IoCManager.InjectDependencies(this);

        MinSize = new Vector2(480f, 320f);
        SetSize = new Vector2(720f, 460f);

        _viewport = new ScalingViewport
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            StretchMode = ScalingViewportStretchMode.Nearest,
            Eye = _eye,
            Visible = false,
        };

        Contents.AddChild(_viewport);
    }

    public void SetTv(EntityUid tv)
    {
        _tv = tv;
        Title = _entities.GetComponent<MetaDataComponent>(tv).EntityName;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!_entities.TryGetComponent<ADTArenaTvComponent>(_tv, out var tv) || tv.Screen != ADTArenaTvScreen.Live || tv.Camera is not { } camera)
        {
            _viewport.Visible = false;
            return;
        }

        _viewport.Visible = true;
        _viewport.ViewportSize = tv.CameraView * PixelsPerTile;
        _eye.Position = _entities.System<SharedTransformSystem>().GetMapCoordinates(camera);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (_viewport.Visible || !_entities.TryGetComponent<ADTArenaTvComponent>(_tv, out var tv) || tv.Console is not { } console)
            return;

        if (_entities.TryGetComponent<ADTArenaDeltaComponent>(console, out var delta))
        {
            DrawFitted(handle, _entities.System<ADTArenaDeltaSystem>().GetView((console, delta)).Texture, 0.75f);
            return;
        }

        if (_entities.TryGetComponent<ADTArenaRtaComponent>(console, out var rta))
        {
            DrawFitted(handle, _entities.System<ADTArenaRtaSystem>().GetTexture((console, rta)), 9f / 16f);
            return;
        }

        if (!_entities.TryGetComponent<ADTArenaTanksComponent>(console, out var tanks) || tanks.Width == 0)
            return;

        var area = Contents.GlobalPixelRect;
        var origin = new Vector2(area.Left - GlobalPixelPosition.X, area.Top - GlobalPixelPosition.Y);
        var size = new Vector2(area.Width, area.Height);

        handle.DrawRect(UIBox2.FromDimensions(origin, size), Color.Black);

        var cell = MathF.Floor(Math.Min(size.X / tanks.Width, size.Y / tanks.Height));
        var field = new Vector2(tanks.Width, tanks.Height) * cell;
        var system = _entities.System<ADTArenaTanksSystem>();

        _canvas.Handle = handle;
        _canvas.Cell = cell;
        _canvas.Origin = origin + (size - field) / 2f;

        system.Renderer.Draw(_canvas, tanks, system.GetView(console), _timing.CurTime, _timing.RealTime);
    }

    private void DrawFitted(DrawingHandleScreen handle, Texture? texture, float aspect)
    {
        var area = Contents.GlobalPixelRect;
        var origin = new Vector2(area.Left - GlobalPixelPosition.X, area.Top - GlobalPixelPosition.Y);
        var size = new Vector2(area.Width, area.Height);

        handle.DrawRect(UIBox2.FromDimensions(origin, size), Color.Black);

        if (texture == null)
            return;

        var height = MathF.Min(size.Y, size.X * aspect);
        var width = height / aspect;
        handle.DrawTextureRect(texture, UIBox2.FromDimensions(origin + (size - new Vector2(width, height)) / 2f, new Vector2(width, height)));
    }
}
