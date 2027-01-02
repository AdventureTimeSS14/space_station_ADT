using Content.Shared.ADT.Grab;
using Content.Shared.DoAfter;
using Content.Shared.Movement.Systems;
using Content.Shared.Gravity;
using Content.Shared.Maps;
using Content.Shared.Materials;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Map.Components;
using Content.Shared.Power;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class StationAiBorgProgramsComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool LowCharge;

    [DataField, AutoNetworkedField]
    public Dictionary<AiModifier, float> Modifiers = new();

    public float Modifier(AiModifier modifier) => Modifiers.GetValueOrDefault(modifier);
}

public sealed partial class StationAiBorgProgramsSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    private static readonly ProtoId<MaterialPrototype> Steel = "Steel";
    private static readonly ProtoId<MaterialPrototype> Plasteel = "Plasteel";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiBorgProgramsComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, RefreshChargeRateEvent>(OnChargeRate);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, GetDoAfterDelayMultiplierEvent>(OnWork);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, IsWeightlessEvent>(OnWeightless);
        SubscribeLocalEvent<StationAiBorgProgramsComponent, GrabSlowdownAttemptEvent>(OnGrabSlowdown);
    }

    private void OnGrabSlowdown(Entity<StationAiBorgProgramsComponent> ent, ref GrabSlowdownAttemptEvent args)
    {
        if (ent.Comp.Modifier(AiModifier.BorgStrongArms) > 0)
            args.Cancelled = true;
    }

    private void OnSpeed(Entity<StationAiBorgProgramsComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (TryComp<BorgChassisComponent>(ent, out var borg) && !borg.Active)
            args.ModifySpeed(1f + ent.Comp.Modifier(AiModifier.BorgEmergencyDrive));
    }

    private void OnChargeRate(Entity<StationAiBorgProgramsComponent> ent, ref RefreshChargeRateEvent args)
    {
        if (!TryComp<PowerCellDrawComponent>(ent, out var draw) || !draw.Enabled)
            return;

        var saving = ent.Comp.Modifier(AiModifier.BorgEfficiency);
        if (ent.Comp.LowCharge)
            saving += ent.Comp.Modifier(AiModifier.BorgPowerReserve);
        args.NewChargeRate += draw.DrawRate * MathF.Min(1f, saving) + ent.Comp.Modifier(AiModifier.BorgTrickleCharge);
        if (TryComp<BorgChassisComponent>(ent, out var chassis) && chassis.Active)
            args.NewChargeRate -= ent.Comp.Modifier(AiModifier.BorgComputeWatts);
    }

    private void OnWeightless(Entity<StationAiBorgProgramsComponent> ent, ref IsWeightlessEvent args)
    {
        if (args.Handled || ent.Comp.Modifier(AiModifier.BorgMagboots) <= 0 ||
            Transform(ent).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map) ||
            !_maps.TryGetTileRef(grid, map, _transform.GetGridOrMapTilePosition(ent), out var tile) || tile.Tile.IsEmpty ||
            _tiles[tile.Tile.TypeId] is not ContentTileDefinition { ItemDropPrototypeName: { } drop } ||
            !ProtoMan.TryIndex(drop, out var item) ||
            !item.TryComp<PhysicalCompositionComponent>(out var composition, EntityManager.ComponentFactory) ||
            !composition.MaterialComposition.ContainsKey(Steel) && !composition.MaterialComposition.ContainsKey(Plasteel))
            return;
        args.IsWeightless = false;
        args.Handled = true;
    }

    private void OnWork(Entity<StationAiBorgProgramsComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        if (args.Action is SharedToolSystem.ToolDoAfterEvent or SimpleToolDoAfterEvent)
            args.Multiplier *= 1f - ent.Comp.Modifier(AiModifier.BorgToolSpeed);
    }
}
