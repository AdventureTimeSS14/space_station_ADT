using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Messages;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems;

public sealed class MawedCrucibleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MawedCrucibleComponent, InteractUsingEvent>(OnInteract);
        SubscribeLocalEvent<MawedCrucibleComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<MawedCrucibleComponent, ActivatableUIOpenAttemptEvent>(OnUiAttempt);
        SubscribeLocalEvent<MawedCrucibleComponent, MawedCrucibleMessage>(OnBrewMessage);
        SubscribeLocalEvent<MawedCrucibleComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(Entity<MawedCrucibleComponent> ent, ref ComponentShutdown args)
    {
        if (!ent.Comp.AlertReady)
            return;

        ent.Comp.AlertReady = false;
        UpdateNearbyAlerts(ent, false);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MawedCrucibleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            UpdateAlertState((uid, comp), xform.Anchored, now);

            if (!xform.Anchored || comp.CurrentMass >= comp.MaxMass)
            {
                comp.NextMassGain = now + comp.MassGainTime;
                continue;
            }

            if (now < comp.NextMassGain)
                continue;

            comp.NextMassGain = now + comp.MassGainTime;
            SetMass((uid, comp), comp.CurrentMass + 1);
            _audio.PlayPvs(comp.MassGainSound, uid);
        }
    }

    private void OnUiAttempt(Entity<MawedCrucibleComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!Transform(ent).Anchored || ent.Comp.CurrentMass < ent.Comp.BrewMassCost)
            args.Cancel();
    }

    private void OnBrewMessage(Entity<MawedCrucibleComponent> ent, ref MawedCrucibleMessage args)
    {
        if (_net.IsClient)
            return;

        if (!_heretic.IsHereticOrGhoul(args.Actor) || !ent.Comp.Potions.Contains(args.Proto))
            return;

        var xform = Transform(ent);
        if (!xform.Anchored || ent.Comp.CurrentMass < ent.Comp.BrewMassCost)
            return;

        if (_timing.CurTime < ent.Comp.NextBrewTime)
        {
            _popup.PopupEntity(Loc.GetString("heretic-ability-fail-cooldown"), ent, args.Actor);
            return;
        }

        ent.Comp.NextBrewTime = _timing.CurTime + ent.Comp.BrewCooldown;
        Spawn(args.Proto, xform.Coordinates);
        SetMass(ent, ent.Comp.CurrentMass - ent.Comp.BrewMassCost);
        _audio.PlayPvs(ent.Comp.BrewSound, ent);
    }

    private void OnExamine(Entity<MawedCrucibleComponent> ent, ref ExaminedEvent args)
    {
        if (!_heretic.IsHereticOrGhoul(args.Examiner))
            return;

        if (ent.Comp.CurrentMass > 0)
            args.PushMarkup(Loc.GetString("mawed-crucible-examine-can-refill-flask"));

        if (ent.Comp.CurrentMass < ent.Comp.MaxMass)
        {
            args.PushMarkup(Loc.GetString("mawed-crucible-examine-not-full",
                ("to-fill", ent.Comp.MaxMass - ent.Comp.CurrentMass)));
        }
        else
        {
            args.PushMarkup(Loc.GetString("mawed-crucible-examine-full"));
        }

        args.PushMarkup(Loc.GetString(Transform(ent).Anchored
            ? "mawed-crucible-examine-anchored"
            : "mawed-crucible-examine-unanchored"));
    }

    private void OnInteract(Entity<MawedCrucibleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_heretic.IsHereticOrGhoul(args.User))
            return;

        var xform = Transform(ent);

        if (_tag.HasTag(args.Used, ent.Comp.AnchorTag))
        {
            ToggleAnchor((ent, xform), ref args);
            return;
        }

        if (!xform.Anchored)
            return;

        if (HasComp<EdibleComponent>(args.Used) && HasComp<OrganComponent>(args.Used))
        {
            RefuelCrucible(ent, ref args);
            return;
        }

        if (_tag.HasTag(args.Used, ent.Comp.EldritchFlaskTag))
            RefillFlask(ent, ref args);
    }

    private void RefillFlask(Entity<MawedCrucibleComponent> ent, ref InteractUsingEvent args)
    {
        if (ent.Comp.CurrentMass <= 0)
        {
            _popup.PopupClient(Loc.GetString("mawed-crucible-not-enough-fuel-message"), ent, args.User);
            return;
        }

        if (!_solution.TryGetSolution(args.Used, ent.Comp.FlaskSolution, out var solution))
            return;

        if (solution.Value.Comp.Solution.AvailableVolume == FixedPoint2.Zero)
        {
            _popup.PopupClient(Loc.GetString("mawed-crucible-flask-full-message"), ent, args.User);
            return;
        }

        if (!_solution.TryAddReagent(solution.Value, ent.Comp.EldritchEssence, ent.Comp.EldritchEssencePerMass, out _))
            return;

        _audio.PlayPredicted(ent.Comp.BrewSound, ent, args.User);
        SetMass(ent, ent.Comp.CurrentMass - 1);
        args.Handled = true;
    }

    private void RefuelCrucible(Entity<MawedCrucibleComponent> ent, ref InteractUsingEvent args)
    {
        if (ent.Comp.CurrentMass >= ent.Comp.MaxMass)
        {
            _popup.PopupClient(Loc.GetString("mawed-crucible-full-message"), ent, args.User);
            return;
        }

        args.Handled = true;
        SetMass(ent, ent.Comp.CurrentMass + 1);
        _audio.PlayPredicted(ent.Comp.MassGainSound, ent, args.User);
        PredictedQueueDel(args.Used);
    }

    private void ToggleAnchor(Entity<TransformComponent> ent, ref InteractUsingEvent args)
    {
        if (ent.Comp.Anchored)
        {
            _transform.Unanchor(ent, ent.Comp);
            _popup.PopupClient(Loc.GetString("anchorable-unanchored"), ent, args.User);
            args.Handled = true;
            return;
        }

        if (!_transform.AnchorEntity(ent))
        {
            _popup.PopupClient(Loc.GetString("anchorable-occupied"), ent, args.User);
            return;
        }

        _popup.PopupClient(Loc.GetString("anchorable-anchored"), ent, args.User);
        args.Handled = true;
    }

    private void SetMass(Entity<MawedCrucibleComponent> ent, int mass)
    {
        ent.Comp.CurrentMass = Math.Clamp(mass, 0, ent.Comp.MaxMass);
        Dirty(ent);

        _appearance.SetData(ent, CrucibleVisuals.Empty, ent.Comp.CurrentMass == 0);
        UpdateAlertState(ent, Transform(ent).Anchored, _timing.CurTime);
    }

    private bool IsReady(MawedCrucibleComponent comp, bool anchored, TimeSpan now)
        => anchored && comp.CurrentMass >= comp.BrewMassCost && now >= comp.NextBrewTime;

    private void UpdateAlertState(Entity<MawedCrucibleComponent> ent, bool anchored, TimeSpan now)
    {
        if (_net.IsClient)
            return;

        var ready = IsReady(ent.Comp, anchored, now);
        if (ready == ent.Comp.AlertReady)
            return;

        ent.Comp.AlertReady = ready;
        UpdateNearbyAlerts(ent, ready);
    }

    private void UpdateNearbyAlerts(Entity<MawedCrucibleComponent> ent, bool ready)
    {
        if (_net.IsClient)
            return;

        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.AlertRange, _mobs);

        foreach (var mob in _mobs)
        {
            if (!_heretic.IsHereticOrGhoul(mob))
                continue;

            if (ready)
                _alerts.ShowAlert(mob.Owner, ent.Comp.ReadyAlert, autoRemove: false, showCooldown: false);
            else if (!HasOtherReadyCrucible(mob.Owner, ent.Owner, ent.Comp.ReadyAlert))
                _alerts.ClearAlert(mob.Owner, ent.Comp.ReadyAlert);
        }
    }

    private bool HasOtherReadyCrucible(EntityUid mob, EntityUid excluded, ProtoId<AlertPrototype> alert)
    {
        var mobCoords = Transform(mob).Coordinates;
        var query = EntityQueryEnumerator<MawedCrucibleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (uid == excluded || !comp.AlertReady || !xform.Anchored || comp.ReadyAlert != alert)
                continue;

            if (_transform.InRange(mobCoords, xform.Coordinates, comp.AlertRange))
                return true;
        }

        return false;
    }
}
