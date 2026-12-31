using System.Numerics;
using Content.Client.ADT.Medical.CrewMonitoring;
using Content.Client.Graphics;
using Content.Client.Silicons.StationAi;
using Content.Client.Viewport;
using Content.Shared.ADT.Medical.CrewMonitoring;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiSensorDisplaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IEyeManager _eyes = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ContainerSystem _containers = default!;
    [Dependency] private StationAiSystem _ai = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public const string OutlineId = "adt-ai-sensor-outline";
    private static readonly ProtoId<ShaderPrototype> OutlinePrototype = "SelectionOutline";
    private HashSet<EntityUid> _outlined = new();
    private HashSet<EntityUid> _visibleOutlines = new();
    private readonly Dictionary<(bool Threat, int Scale), ShaderInstance> _outlineShaders = new();
    private StationAiSensorDisplayComponent? _display;
    private StationAiReadingsOverlay? _readings;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiSensorDisplayComponent, LocalPlayerAttachedEvent>(OnDisplayChanged);
        SubscribeLocalEvent<StationAiSensorDisplayComponent, ComponentStartup>(OnDisplayChanged);
        SubscribeLocalEvent<StationAiSensorDisplayComponent, AfterAutoHandleStateEvent>(OnDisplayChanged);
        SubscribeLocalEvent<StationAiSensorDisplayComponent, ComponentShutdown>(OnDisplayStopped);
        SubscribeLocalEvent<StationAiSensorDisplayComponent, LocalPlayerDetachedEvent>(OnDisplayStopped);
    }

    private void OnDisplayChanged<T>(Entity<StationAiSensorDisplayComponent> ent, ref T args)
    {
        if (_player.LocalEntity == ent.Owner)
            SetDisplay(ent.Owner, ent.Comp);
    }

    private void OnDisplayStopped<T>(Entity<StationAiSensorDisplayComponent> ent, ref T args)
    {
        if (_display == ent.Comp)
            SetDisplay(ent.Owner, null);
    }

    private void SetDisplay(EntityUid uid, StationAiSensorDisplayComponent? display)
    {
        var powerDisplay = display is { Dormant: false, PowerVision: true } ? display : null;
        if (_display != display || powerDisplay == null)
            RemoveReadings();
        _display = display;
        if (_ui.TryGetOpenUi<ADTCrewMonitoringBoundUserInterface>(uid, ADTCrewMonitoringUIKey.Key, out var monitor))
            monitor.UpdateAiWatch(display);

        if (_readings != null || powerDisplay == null)
            return;
        var overlay = new StationAiReadingsOverlay(EntityManager, _transform, (uid, powerDisplay));
        if (_overlays.AddOverlay(overlay))
            _readings = overlay;
        else
            overlay.Dispose();
    }

    private void RemoveReadings()
    {
        if (_readings == null)
            return;
        _overlays.RemoveOverlay(_readings);
        _readings.Dispose();
        _readings = null;
    }

    public override void FrameUpdate(float frameTime)
    {
        var display = _display;
        var showBorgs = display?.BorgTelemetry == true || _ai.BorgTelemetry;
        var active = display?.Dormant != true && (showBorgs || display?.Threats.Count > 0);
        if (!active && _outlined.Count == 0)
            return;

        _visibleOutlines.Clear();
        if (active && _player.LocalEntity is { } local)
        {
            var bounds = _eyes.GetWorldViewbounds();
            var viewportMap = _eyes.CurrentEye.Position.MapId;
            var scale = _eyes.MainViewport is ScalingViewport scaling ? scaling.CurrentRenderScale : 1;
            var checkCameras = showBorgs && HasComp<StationAiHeldComponent>(local);
            if (display != null)
            {
                foreach (var threat in display.Threats)
                {
                    if (TryGetEntity(threat, out var uid) && TryComp<SpriteComponent>(uid, out var sprite) &&
                        TryComp<TransformComponent>(uid, out var xform))
                        Outline(uid.Value, sprite, xform, true);
                }
            }
            if (showBorgs)
            {
                var borgs = EntityQueryEnumerator<BorgChassisComponent, StationAiBorgProgramsComponent, SpriteComponent, TransformComponent>();
                while (borgs.MoveNext(out var uid, out _, out _, out var sprite, out var xform))
                {
                    if (uid != local)
                        Outline(uid, sprite, xform, false);
                }
            }

            void Outline(EntityUid uid, SpriteComponent sprite, TransformComponent xform, bool threat)
            {
                if (!threat && _visibleOutlines.Contains(uid))
                    return;
                var position = _transform.GetWorldPosition(xform);
                if (!OnScreen(viewportMap, bounds, xform.MapID, position) ||
                    _containers.IsEntityInContainer(uid) ||
                    !threat && checkCameras && !_ai.IsBorgVisible(local, xform, position))
                    return;
                _visibleOutlines.Add(uid);
                var shader = OutlineShader(threat, scale);
                if (_sprites.TryGetPostShader(sprite, OutlineId, out var current) && current.Shader == shader)
                    return;
                _sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(OutlineId, shader)
                {
                    After = ContentPostShaderIds.AfterBaseEffects,
                    Before = ContentPostShaderIds.BeforeOutlines,
                });
            }
        }
        foreach (var uid in _outlined)
        {
            if (!_visibleOutlines.Contains(uid) && TryComp<SpriteComponent>(uid, out var sprite))
                _sprites.RemovePostShader(sprite, OutlineId);
        }
        (_outlined, _visibleOutlines) = (_visibleOutlines, _outlined);
    }

    private ShaderInstance OutlineShader(bool threat, int scale)
    {
        if (_outlineShaders.TryGetValue((threat, scale), out var shader))
            return shader;
        shader = _prototypes.Index(OutlinePrototype).InstanceUnique();
        shader.SetParameter("outline_color", threat ? Color.Red : Color.FromHex("#408CFF"));
        shader.SetParameter("outline_width", 1f * scale);
        shader.SetParameter("outline_fullbright", true);
        _outlineShaders[(threat, scale)] = shader;
        return shader;
    }

    public static bool OnScreen(in OverlayDrawArgs args, TransformComponent xform, Vector2 position) =>
        OnScreen(args.MapId, args.WorldBounds, xform.MapID, position);

    public static bool OnScreen(MapId viewportMap, Box2Rotated bounds, MapId entityMap, Vector2 position) =>
        entityMap == viewportMap && bounds.Contains(position);

    public override void Shutdown()
    {
        foreach (var uid in _outlined)
        {
            if (TryComp<SpriteComponent>(uid, out var sprite))
                _sprites.RemovePostShader(sprite, OutlineId);
        }
        foreach (var shader in _outlineShaders.Values)
            shader.Dispose();
        _outlined.Clear();
        _outlineShaders.Clear();
        RemoveReadings();
        base.Shutdown();
    }
}

public sealed partial class StationAiReadingsOverlay : Overlay
{
    private static readonly Vector2 CableMarkerSize = new(0.14f);
    private readonly IEntityManager _entities;
    private readonly SharedTransformSystem _transform;
    private readonly Entity<StationAiSensorDisplayComponent> _display;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public StationAiReadingsOverlay(IEntityManager entities, SharedTransformSystem transform, Entity<StationAiSensorDisplayComponent> display)
    {
        _entities = entities;
        _transform = transform;
        _display = display;
        ZIndex = 110;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_entities.TryGetComponent<EyeComponent>(_display.Owner, out var eye) || args.Viewport.Eye != eye.Eye)
            return;

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        foreach (var reading in _display.Comp.Cables)
        {
            if (!_entities.TryGetEntity(reading.Cable, out var cable) || !_entities.TryGetComponent<TransformComponent>(cable, out var xform))
                continue;
            var position = _transform.GetWorldPosition(xform);
            if (!StationAiSensorDisplaySystem.OnScreen(args, xform, position))
                continue;
            var color = !reading.Connected ? Color.Red : reading.Load > reading.Supply ? Color.Orange : Color.Cyan;
            handle.DrawRect(Box2.CenteredAround(position, CableMarkerSize), color);
            foreach (var neighbor in reading.Neighbors)
            {
                if (_entities.TryGetEntity(neighbor, out var other) && _entities.TryGetComponent<TransformComponent>(other, out var otherXform))
                    handle.DrawLine(position, _transform.GetWorldPosition(otherXform), color);
            }
        }
    }
}
