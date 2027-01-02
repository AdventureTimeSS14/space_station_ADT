using Content.Server.ADT.Silicons.Borgs;
using Content.Server.Administration.Logs;
using Content.Server.Electrocution;
using Content.Server.Power.Components;
using Content.Server.Silicons.Borgs;
using Content.Shared.Actions;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiPerimeterComponent : Component
{
    public readonly HashSet<EntityUid> Occupants = new();
}

[RegisterComponent]
public sealed partial class StationAiProgramActionsComponent : Component
{
    public readonly Dictionary<AiProjectId, EntityUid> Granted = new();
}

public sealed partial class StationAiEffectsSystem : EntitySystem
{
    [Dependency] private StationAiProjectsSystem _projects = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private PowerCellSystem _cells = default!;
    [Dependency] private AiRemoteControlSystem _remote = default!;
    [Dependency] private BorgSwitchableTypeSystem _borgTypes = default!;
    [Dependency] private ElectrocutionSystem _shock = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private StationAiExtensionSystem _extensions = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiBrainComponent, StationAiInductionEvent>(OnInduction);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiUnlockBorgEvent>(OnUnlockBorg);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiResetBorgEvent>(OnResetBorg);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiShockEvent>(OnShock);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiPowerScanEvent>(OnPowerScan);
        InitializeSensors();
        InitializeDiagnostics();
        InitializeIntercom();
        InitializeBorgExtensions();
    }

    internal void SendTelemetry(EntityUid brain, string text)
    {
        if (TryComp<ActorComponent>(brain, out var actor))
            RaiseNetworkEvent(new StationAiHudNoticeEvent(GetNetEntity(brain), text), actor.PlayerSession);
    }

    internal void SetProgram(EntityUid brain, AiProjectDefinition def, bool enabled)
    {
        if (TerminatingOrDeleted(brain))
            return;

        var id = def.Number;
        if (id == AiProjectId.LawHistory)
            _extensions.UpdateLawHistory(brain, enabled);
        if (def.SensorDisplay)
            _extensions.SetSensorProgram(brain, id, enabled);

        if (def.Modifiers.ContainsKey(AiModifier.IntrusionAlert))
        {
            if (enabled)
                EnsureComp<StationAiPerimeterComponent>(brain);
            else
                RemComp<StationAiPerimeterComponent>(brain);
            return;
        }

        if (id == AiProjectId.Firewall)
        {
            if (enabled)
                EnsureComp<StationAiFirewallComponent>(brain);
            else
                RemComp<StationAiFirewallComponent>(brain);
            return;
        }

        if (def.Action is not { } prototype)
            return;

        if (!enabled)
        {
            if (TryComp<StationAiProgramActionsComponent>(brain, out var actions) &&
                actions.Granted.Remove(id, out var old) && !actions.Granted.ContainsValue(old) && !TerminatingOrDeleted(old))
                _actions.RemoveAction(brain, old);
            return;
        }

        var granted = EnsureComp<StationAiProgramActionsComponent>(brain).Granted;
        foreach (var (other, action) in granted)
        {
            if (_projects.Catalog[other].Action != prototype || TerminatingOrDeleted(action))
                continue;
            granted[id] = action;
            return;
        }

        if (_actions.AddAction(brain, prototype) is { } added)
            granted[id] = added;
    }

    internal bool Visible(EntityUid brain, EntityUid target) =>
        CanExamine(brain, target) && _ai.IsOnCamera(brain, target);

    private bool CanExamine(EntityUid brain, EntityUid target)
    {
        if (TerminatingOrDeleted(target) || Transform(brain).GridUid is not { } grid ||
            Transform(target).GridUid != grid || _containers.IsEntityOrParentInContainer(target))
            return false;

        var attempt = new ExamineAttemptEvent(brain);
        RaiseLocalEvent(target, attempt);
        return !attempt.Cancelled;
    }

    private void OnInduction(Entity<StationAiBrainComponent> ent, ref StationAiInductionEvent args)
    {
        if (args.Handled)
            return;

        var id = HasComp<BorgChassisComponent>(args.Target) ? AiProjectId.ChargeBorg : AiProjectId.ChargeApc;
        var pulse = _projects.Modifier(ent, id == AiProjectId.ChargeApc ? AiModifier.ApcPulse : AiModifier.BorgPulse);
        if ((id == AiProjectId.ChargeApc && !HasComp<ApcComponent>(args.Target)) ||
            !_projects.CanUseAbility(ent, id) || !Visible(ent, args.Target) ||
            !_cells.TryGetBatteryFromSlotOrEntity(args.Target, out var cell) ||
            _battery.ChangeCharge(cell.Value.AsNullable(), cell.Value.Comp.MaxCharge * (AiProjects.InductionCharge + pulse)) <= 0)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-induction-failed"), ent, ent);
            return;
        }

        Complete(ent, args.Target, id, args, Loc.GetString("adt-ai-induction-complete", ("target", args.Target)));
    }

    private void OnUnlockBorg(Entity<StationAiBrainComponent> ent, ref StationAiUnlockBorgEvent args)
    {
        if (!args.Handled)
            ServiceBorg(ent, args, AiProjectId.UnlockBorg);
    }

    private void OnResetBorg(Entity<StationAiBrainComponent> ent, ref StationAiResetBorgEvent args)
    {
        if (!args.Handled)
            ServiceBorg(ent, args, AiProjectId.ResetBorg);
    }

    private void ServiceBorg(EntityUid brain, EntityTargetActionEvent args, AiProjectId id)
    {
        var target = args.Target;
        if (!_projects.CanUseAbility(brain, id) || !Visible(brain, target) || !_remote.CanServiceBorg(target) ||
            !(id == AiProjectId.UnlockBorg
                ? TryUnlockBorg(target)
                : TryComp<BorgSwitchableTypeComponent>(target, out var type) && _borgTypes.TryResetBorgType((target, type), brain)))
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-service-failed"), brain, brain);
            return;
        }

        _popup.PopupEntity(Loc.GetString(id == AiProjectId.UnlockBorg ? "adt-ai-borg-unlocked" : "adt-ai-borg-reset"), target, target);
        var message = id == AiProjectId.UnlockBorg ? "adt-ai-unlock-complete" : "adt-ai-reset-complete";
        Complete(brain, target, id, args, Loc.GetString(message, ("target", target)));
    }

    private bool TryUnlockBorg(EntityUid target)
    {
        var frozen = RemComp<ADTBorgFrozenComponent>(target);
        var shutdown = RemComp<ADTBorgShutdownComponent>(target);
        return frozen || shutdown;
    }

    private void Complete(EntityUid brain, EntityUid target, AiProjectId id, BaseActionEvent args, string message)
    {
        args.Handled = _projects.TryConsumeCharge(brain, id);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(brain):user} used {id} on {ToPrettyString(target):target}");
        _popup.PopupEntity(message, brain, brain);
    }

    private readonly HashSet<Entity<MobStateComponent>> _nearbyMobs = new();
    private readonly HashSet<EntityUid> _perimeterTargets = new();

    internal void UpdatePerimeter()
    {
        var query = EntityQueryEnumerator<StationAiPerimeterComponent>();
        while (query.MoveNext(out var brain, out var data))
        {
            if (_projects.Modifier(brain, AiModifier.IntrusionAlert) <= 0 || !_ai.TryGetCore(brain, out var core))
            {
                data.Occupants.Clear();
                continue;
            }

            var targets = PerimeterOccupants(brain, core.Owner);
            if (!data.Occupants.IsSupersetOf(targets))
                SendTelemetry(brain, Loc.GetString("adt-ai-intrusion"));
            data.Occupants.Clear();
            data.Occupants.UnionWith(targets);
        }
    }

    private bool InProgramRange(TransformComponent origin, EntityUid target, float range)
    {
        var xform = Transform(target);
        return xform.GridUid == origin.GridUid &&
               origin.Coordinates.TryDelta(EntityManager, _transform, xform.Coordinates, out var delta) &&
               delta.LengthSquared() <= range * range;
    }

    private HashSet<EntityUid> PerimeterOccupants(EntityUid brain, EntityUid core)
    {
        _perimeterTargets.Clear();
        _nearbyMobs.Clear();
        var origin = Transform(core);
        var radius = AiProjects.ShockRadius + _projects.Modifier(brain, AiModifier.ShockRadius);
        _lookup.GetEntitiesInRange(_transform.GetMapCoordinates(origin), radius, _nearbyMobs, LookupFlags.Dynamic);
        foreach (var (target, state) in _nearbyMobs)
        {
            if (target == brain ||
                _mob.IsDead(target, state) || _containers.IsEntityOrParentInContainer(target) ||
                !InProgramRange(origin, target, radius))
                continue;
            _perimeterTargets.Add(target);
        }
        _nearbyMobs.Clear();
        return _perimeterTargets;
    }

    private void OnShock(Entity<StationAiBrainComponent> ent, ref StationAiShockEvent args)
    {
        if (args.Handled || !_ai.TryGetCore(ent, out var core) || !_projects.CanUseAbility(ent, AiProjectId.Shock))
            return;

        var duration = TimeSpan.FromSeconds(AiProjects.ShockSeconds + _projects.Modifier(ent, AiModifier.ShockDuration));
        var hits = 0;
        foreach (var target in PerimeterOccupants(ent.Owner, core.Owner))
        {
            if (_shock.TryDoElectrocution(target, core.Owner, AiProjects.ShockDamage, duration, true))
                hits++;
        }

        if (hits == 0)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-shock-failed"), ent, ent);
            return;
        }

        Complete(ent, core.Owner, AiProjectId.Shock, args, Loc.GetString("adt-ai-shock-complete", ("count", hits)));
    }
}
