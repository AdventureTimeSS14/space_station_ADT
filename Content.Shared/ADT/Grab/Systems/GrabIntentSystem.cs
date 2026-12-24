using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Grab;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.CombatMode;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Effects;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Grab;

public sealed partial class GrabIntentSystem : EntitySystem
{
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedVirtualItemSystem _virtualSystem = default!;
    [Dependency] private AlertsSystem _alertsSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private MovementSpeedModifierSystem _modifierSystem = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;
    [Dependency] private HeldSpeedModifierSystem _clothingMoveSpeed = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private GrabThrownSystem _grabThrown = default!;
    [Dependency] private InventorySystem _inventory = default!;

    private readonly SoundPathSpecifier _thudswoosh = new("/Audio/Effects/thudswoosh.ogg");

    #region Initialization

    public override void Initialize()
    {
        InitializeCoreEvents();
        InitializeGrabStageEvents();
        InitializeReleaseAndThrowEvents();
    }

    private void InitializeCoreEvents()
    {
        SubscribeLocalEvent<PullableComponent, MoveInputEvent>(OnPullableMoveInput);
        SubscribeLocalEvent<GrabbableComponent, CheckGrabbedEvent>(OnCheckGrabbed);
        SubscribeLocalEvent<GrabbableComponent, GrabAttemptEvent>(OnGrabAttempt);
        SubscribeLocalEvent<GrabbableComponent, PullStoppedMessage>(OnPullStoppedGrabbable);
        SubscribeLocalEvent<GrabIntentComponent, PullStoppedMessage>(OnPullStoppedGrabIntent);
    }

    #endregion

    #region Core Events

    private void OnPullStoppedGrabbable(EntityUid uid, GrabbableComponent component, ref PullStoppedMessage args)
    {
        if (args.PulledUid != uid)
            return;

        component.GrabStage = GrabStage.No;
        component.GrabEscapeChance = 1f;
        component.EscapeAttemptModifier = 1f;
        _blocker.UpdateCanMove(uid);
        _alertsSystem.ClearAlert(uid, component.PulledAlert);
        _modifierSystem.RefreshMovementSpeedModifiers(uid);
        Dirty(uid, component);
    }

    private void OnPullStoppedGrabIntent(EntityUid uid, GrabIntentComponent component, ref PullStoppedMessage args)
    {
        if (args.PullerUid != uid)
            return;

        component.GrabStage = GrabStage.No;

        foreach (var item in GetGrabVirtualItems(uid, args.PulledUid).ToList())
        {
            if (TryComp<VirtualItemComponent>(item, out var vi))
                _virtualSystem.DeleteVirtualItem((item, vi), uid);
            else
                QueueDel(item);
        }

        _modifierSystem.RefreshMovementSpeedModifiers(uid);
        Dirty(uid, component);
    }

    private void OnCheckGrabbed(EntityUid uid, GrabbableComponent component, ref CheckGrabbedEvent args)
    {
        args.IsGrabbed = component.GrabStage != GrabStage.No;
    }

    private void OnGrabAttempt(Entity<GrabbableComponent> ent, ref GrabAttemptEvent args)
    {
        if (!TryComp<PullableComponent>(ent, out var pullable))
            return;

        args.Grabbed = TryGrab((ent.Owner, pullable, ent.Comp),
            args.Puller,
            args.IgnoreCombatMode,
            args.GrabStageOverride,
            args.EscapeAttemptModifier);
    }

    private void OnPullableMoveInput(Entity<PullableComponent> ent, ref MoveInputEvent args)
    {
        if (!ent.Comp.BeingPulled)
            return;

        if (TryComp<GrabbableComponent>(ent, out var grabbable)
            && grabbable.GrabStage == GrabStage.Soft
            && _blocker.CanInteract(ent, null))
        {
            _pulling.TryStopPull(ent, ent.Comp, ent);
        }

        if (!ent.Comp.BeingPulled || !_blocker.CanMove(args.Entity))
            return;

        _pulling.TryStopPull(ent, ent.Comp, user: ent);
    }

    #endregion

    #region Public API

    public bool CanGrab(EntityUid puller, EntityUid pullable)
    {
        return !HasComp<PacifiedComponent>(puller) && HasComp<MobStateComponent>(pullable);
    }

    public void ThrowGrabbedEntity(Entity<PullerComponent?, GrabIntentComponent?, PhysicsComponent?> ent, Vector2 dir)
    {
        if (!dir.IsValid() || dir.IsLengthZero())
            return;

        if (!Resolve(ent.Owner, ref ent.Comp1, ref ent.Comp2, ref ent.Comp3, false)
            || ent.Comp1.Pulling is not { } pulling
            || !TryComp(pulling, out PullableComponent? pullingPullableComp))
            return;

        if (!_combatMode.IsInCombatMode(ent.Owner)
            || HasComp<GrabThrownComponent>(pulling)
            || ent.Comp2.GrabStage <= GrabStage.Soft)
            return;

        var distanceToCursor = dir.Length();
        var direction = dir.Normalized() * MathF.Min(distanceToCursor, ent.Comp2.ThrowingDistance);

        var damage = new DamageSpecifier();
        damage.DamageDict.Add(ent.Comp2.GrabThrowDamageType, ent.Comp2.GrabThrowDamage);

        _pulling.TryStopPull(pulling, pullingPullableComp, ent.Owner, true);
        _grabThrown.Throw(pulling,
            ent.Owner,
            direction,
            ent.Comp2.GrabThrownSpeed,
            damage * ent.Comp2.GrabThrowDamageModifier);
        _throwing.TryThrow(ent.Owner, -direction * ent.Comp3.InvMass);
        _audio.PlayPredicted(ent.Comp2.GrabSoundEffect, pulling, ent.Owner);
        ent.Comp2.NextStageChange = _timing.CurTime.Add(TimeSpan.FromSeconds(3f));
        Dirty(ent.Owner, ent.Comp2);
    }

    #endregion
}
