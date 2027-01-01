using Content.Client.Clothing;
using Content.Client.Graphics;
using Content.Client.Items.Systems;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.ADT.PAI.Systems;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Content.Shared.Movement.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.PAI;

public sealed partial class ADTPaiProjectorSystem : SharedADTPaiProjectorSystem
{
    private const string ShaderId = "adt-pai-hologram";
    private const string BaseLayer = "base";
    private const float RevealTime = 0.4f;
    private const float GlitchTime = 0.5f;
    private const float HeldAlpha = 0.85f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTPaiHologramComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTPaiHologramComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ADTPaiHologramComponent, EntGotInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ADTPaiHologramComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<ADTPaiHologramComponent, BeforePostShaderRenderEvent>(OnShaderRender);
        SubscribeLocalEvent<ADTPaiHologramComponent, GetInhandVisualsEvent>(OnGetInhandVisuals, after: [typeof(ItemSystem)]);
        SubscribeLocalEvent<ADTPaiHologramComponent, GetEquipmentVisualsEvent>(OnGetEquipmentVisuals, after: [typeof(ClientClothingSystem)]);
    }

    protected override void OnRestingChanged(Entity<ADTPaiHologramComponent> ent)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            UpdateSprite(ent, sprite);
    }

    private void OnStartup(Entity<ADTPaiHologramComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var shader = _proto.Index<ShaderPrototype>(ent.Comp.Shader).InstanceUnique();
        _sprite.SetPostShader((ent.Owner, sprite), new SpriteComponent.PostShaderArgs(ShaderId, shader)
        {
            RaiseShaderEvent = true,
            Before = ContentPostShaderIds.BeforeOutlines,
        });

        UpdateSprite(ent, sprite);
    }

    private void OnState(Entity<ADTPaiHologramComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            UpdateSprite(ent, sprite);
    }

    private void OnInserted(Entity<ADTPaiHologramComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            UpdateSprite(ent, sprite);
    }

    private void OnRemoved(Entity<ADTPaiHologramComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            UpdateSprite(ent, sprite);
    }

    private void OnShaderRender(Entity<ADTPaiHologramComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ShaderId)
            return;

        args.Shader.SetParameter("tint", ent.Comp.Color);
        args.Shader.SetParameter("reveal", GetProgress(ent.Comp.ProjectedAt, RevealTime));
        args.Shader.SetParameter("glitch", ent.Comp.LastHit is { } hit ? 1f - GetProgress(hit, GlitchTime) : 0f);
    }

    private void OnGetInhandVisuals(Entity<ADTPaiHologramComponent> ent, ref GetInhandVisualsEvent args)
    {
        TintLayers(ent.Comp.Color, args.Layers);
    }

    private void OnGetEquipmentVisuals(Entity<ADTPaiHologramComponent> ent, ref GetEquipmentVisualsEvent args)
    {
        TintLayers(ent.Comp.Color, args.Layers);
    }

    private float GetProgress(TimeSpan start, float duration)
    {
        return Math.Clamp((float) (_timing.CurTime - start).TotalSeconds / duration, 0f, 1f);
    }

    private static void TintLayers(Color color, List<(string, PrototypeLayerData)> layers)
    {
        foreach (var (_, layer) in layers)
        {
            layer.Color = color.WithAlpha(HeldAlpha);
            layer.Shader = "unshaded";
        }
    }

    private void UpdateSprite(Entity<ADTPaiHologramComponent> ent, SpriteComponent sprite)
    {
        if (!_proto.TryIndex(ent.Comp.Chassis, out var chassis))
            return;

        var color = _container.IsEntityInContainer(ent) ? ent.Comp.Color : Color.White;
        var idle = new PrototypeLayerData
        {
            RsiPath = chassis.Sprite.ToString(),
            State = ent.Comp.Resting ? chassis.RestState : chassis.State,
            Color = color,
        };
        var moving = new PrototypeLayerData
        {
            RsiPath = chassis.Sprite.ToString(),
            State = chassis.MovingState ?? chassis.State,
            Color = color,
        };

        var isMoving = false;
        if (TryComp<SpriteMovementComponent>(ent, out var movement))
        {
            movement.NoMovementLayers[BaseLayer] = idle;
            movement.MovementLayers[BaseLayer] = moving;
            isMoving = movement.IsMoving && !ent.Comp.Resting;
        }

        _sprite.LayerSetData((ent.Owner, sprite), BaseLayer, isMoving ? moving : idle);
    }
}
