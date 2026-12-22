using System.Numerics;
using System.Runtime.InteropServices;
using Content.Client.ADT.Shuttles.Systems;
using Content.Client.Graphics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using FixturesComponent = Robust.Shared.Physics.FixturesComponent;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Client.ADT.Shuttles.Overlays;

public sealed partial class ADTGridCloakOverlay : Overlay, IGridOverlay
{
    private const int CloakZIndex = 200;
    private const float RippleMinSpeed = 0.2f;
    private const float RippleMaxSpeed = 12f;
    private const float RippleAngularScale = 5f;
    private const float EdgePixels = 1.5f;

    private static readonly ProtoId<ShaderPrototype> CloakShader = "ADTGridCloak";

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly ADTGridCloakSystem _cloak;
    private readonly SharedTransformSystem _transform;
    private readonly EntityQuery<FixturesComponent> _fixturesQuery;
    private readonly EntityQuery<PhysicsComponent> _physicsQuery;

    private readonly OverlayResourceCache<CachedResources> _resources = new();
    private readonly Dictionary<EntityUid, ShaderInstance> _shaders = new();
    private readonly List<ADTGridCloakCover> _covers = new();
    private readonly List<WorldRect> _rects = new();
    private readonly ShaderInstance _copyShader;

    private bool _drawAbove;

    public override OverlaySpace Space =>
        OverlaySpace.WorldSpaceBelowWorld | OverlaySpace.WorldSpaceGrids | OverlaySpace.WorldSpaceBelowFOV;

    public Entity<MapGridComponent> Grid { get; set; }

    public bool RequiresFlush { get; set; }

    public ADTGridCloakOverlay()
    {
        IoCManager.InjectDependencies(this);

        _cloak = _entMan.System<ADTGridCloakSystem>();
        _transform = _entMan.System<SharedTransformSystem>();
        _fixturesQuery = _entMan.GetEntityQuery<FixturesComponent>();
        _physicsQuery = _entMan.GetEntityQuery<PhysicsComponent>();
        _copyShader = _prototypes.Index(CloakShader).InstanceUnique();
        ZIndex = CloakZIndex;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        switch (args.Space)
        {
            case OverlaySpace.WorldSpaceBelowWorld:
                return PrepareCovers(args);
            case OverlaySpace.WorldSpaceGrids:
                RequestScreenTexture = _covers.Count > 0 && Grid.Owner == args.MapUid;
                return RequestScreenTexture || TryGetGroundCover(Grid.Owner, out _);
            default:
                RequestScreenTexture = false;
                return _drawAbove;
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        switch (args.Space)
        {
            case OverlaySpace.WorldSpaceBelowWorld:
                SaveBackground(args);
                break;
            case OverlaySpace.WorldSpaceGrids:
                DrawGround(args);
                break;
            default:
                DrawAbove(args);
                break;
        }
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        _copyShader.Dispose();

        foreach (var shader in _shaders.Values)
        {
            shader.Dispose();
        }

        _shaders.Clear();
        base.DisposeBehavior();
    }

    private bool PrepareCovers(in OverlayDrawArgs args)
    {
        _covers.Clear();
        _cloak.GetCovers(args, _covers);
        _drawAbove = false;

        foreach (var cover in _covers)
        {
            _drawAbove |= cover.AboveEntities;
        }

        RequestScreenTexture = _covers.Count > 0;
        return RequestScreenTexture;
    }

    private bool TryGetGroundCover(EntityUid grid, out ADTGridCloakCover result)
    {
        foreach (var cover in _covers)
        {
            if (cover.Grid != grid || cover.AboveEntities)
                continue;

            result = cover;
            return true;
        }

        result = default;
        return false;
    }

    private void DrawGround(in OverlayDrawArgs args)
    {
        RequiresFlush = true;

        if (Grid.Owner == args.MapUid)
        {
            SaveBackground(args);
            return;
        }

        if (ScreenTexture == null || !TryGetGroundCover(Grid.Owner, out var cover))
            return;

        DrawCover(args, cover, ScreenTexture);
    }

    private void DrawAbove(in OverlayDrawArgs args)
    {
        var background = _resources.GetForViewport(args.Viewport, static _ => new CachedResources()).Background;
        if (background == null)
            return;

        foreach (var cover in _covers)
        {
            if (cover.AboveEntities)
                DrawCover(args, cover, background.Texture);
        }
    }

    private void SaveBackground(in OverlayDrawArgs args)
    {
        if (!_drawAbove || ScreenTexture == null)
            return;

        var resources = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());
        var size = args.Viewport.RenderTarget.Size;

        if (resources.Background?.Size != size)
        {
            resources.Background?.Dispose();
            resources.Background = _clyde.CreateRenderTarget(
                size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                name: "grid-cloak-background");
        }

        SetShaderParameters(
            _copyShader,
            ScreenTexture,
            Vector2.Zero,
            Vector2.UnitX,
            EyeManager.PixelsPerMeter,
            new ADTGridCloakCover(default, Vector2.Zero, ADTGridCloakSystem.FullCoverRadius, 0f, 0f, true),
            0f);

        var handle = args.WorldHandle;
        handle.RenderInRenderTarget(
            resources.Background,
            () =>
            {
                handle.SetTransform(Matrix3x2.Identity);
                handle.UseShader(_copyShader);
                handle.DrawRect(Box2.FromDimensions(Vector2.Zero, size), Color.White);
                handle.UseShader(null);
            },
            Color.Black);
    }

    private void DrawCover(in OverlayDrawArgs args, ADTGridCloakCover cover, Texture background)
    {
        if (args.Viewport.Eye is not { } eye || !_fixturesQuery.TryComp(cover.Grid, out var fixtures))
            return;

        var scale = EyeManager.PixelsPerMeter * args.Viewport.RenderScale.X * eye.Scale.X;
        if (scale <= 0f)
            return;

        var matrix = _transform.GetWorldMatrix(cover.Grid);
        var view = _transform.GetInvWorldMatrix(cover.Grid).TransformBox(args.WorldBounds);

        _rects.Clear();
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            var bounds = fixture.Shape.ComputeAABB(PhysicsTransform.Empty, 0);
            var tiles = new Box2(
                MathF.Round(bounds.Left),
                MathF.Round(bounds.Bottom),
                MathF.Round(bounds.Right),
                MathF.Round(bounds.Top)).Enlarged(EdgePixels / scale);

            if (tiles.Intersects(view))
                _rects.Add(new WorldRect(tiles, Color.White));
        }

        if (_rects.Count == 0)
            return;

        var origin = WorldToFragment(args.Viewport, matrix.Translation);
        var right = WorldToFragment(args.Viewport, Vector2.Transform(Vector2.UnitX, matrix));
        var shader = GetShader(cover.Grid);
        SetShaderParameters(
            shader,
            background,
            origin,
            Vector2.Normalize(right - origin),
            scale,
            cover,
            GetRipple(cover.Grid));

        var handle = args.WorldHandle;
        handle.SetTransform(matrix);
        handle.UseShader(shader);
        handle.DrawRectsUnmodulated(CollectionsMarshal.AsSpan(_rects));
        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private ShaderInstance GetShader(EntityUid grid)
    {
        if (_shaders.TryGetValue(grid, out var shader))
            return shader;

        shader = _prototypes.Index(CloakShader).InstanceUnique();
        _shaders[grid] = shader;
        return shader;
    }

    private float GetRipple(EntityUid grid)
    {
        if (!_physicsQuery.TryComp(grid, out var body))
            return 0f;

        var speed = body.LinearVelocity.Length() + MathF.Abs(body.AngularVelocity) * RippleAngularScale;
        return Math.Clamp((speed - RippleMinSpeed) / (RippleMaxSpeed - RippleMinSpeed), 0f, 1f);
    }

    private static Vector2 WorldToFragment(IClydeViewport viewport, Vector2 position)
    {
        var local = viewport.WorldToLocal(position);
        local.Y = viewport.Size.Y - local.Y;
        return local;
    }

    private static void SetShaderParameters(
        ShaderInstance shader,
        Texture background,
        Vector2 reference,
        Vector2 axis,
        float pixelsPerMeter,
        ADTGridCloakCover cover,
        float ripple)
    {
        shader.SetParameter("SCREEN_TEXTURE", background);
        shader.SetParameter("reference", reference);
        shader.SetParameter("axis", axis);
        shader.SetParameter("center", cover.Center);
        shader.SetParameter("pixelsPerMeter", pixelsPerMeter);
        shader.SetParameter("radius", cover.Radius);
        shader.SetParameter("edgeWidth", cover.Edge);
        shader.SetParameter("strength", cover.Strength);
        shader.SetParameter("ripple", ripple);
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? Background;

        public void Dispose()
        {
            Background?.Dispose();
        }
    }
}
