using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Cloning.Events;
using Content.Shared.Gravity;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared.ADT.Leap;

public sealed class ADTTargetedLeapSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedGravitySystem _gravity = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTTargetedLeapComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTTargetedLeapComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTTargetedLeapComponent, ADTTargetedLeapEvent>(OnLeap);
        SubscribeLocalEvent<ADTTargetedLeapComponent, CloningEvent>(OnClone);

        SubscribeLocalEvent<ADTActiveLeaperComponent, StartCollideEvent>(OnLeaperCollide);
        SubscribeLocalEvent<ADTActiveLeaperComponent, StopThrowEvent>(OnLeaperStopThrow);
    }

    private void OnMapInit(Entity<ADTTargetedLeapComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<ActionsComponent>(ent, out var actions))
            return;

        _actions.AddAction(ent, ref ent.Comp.ActionEntity, ent.Comp.Action, component: actions);
    }

    private void OnShutdown(Entity<ADTTargetedLeapComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnLeap(Entity<ADTTargetedLeapComponent> ent, ref ADTTargetedLeapEvent args)
    {
        if (args.Handled)
            return;

        var performer = args.Performer;
        if (_gravity.IsWeightless(performer) || _standing.IsDown(performer))
        {
            if (ent.Comp.FailedPopup != null)
                _popup.PopupClient(Loc.GetString(ent.Comp.FailedPopup.Value), performer, performer);

            return;
        }

        var delta = _transform.ToMapCoordinates(args.Target).Position - _transform.GetMapCoordinates(performer).Position;
        if (delta.IsLengthZero())
            return;

        var direction = delta.Normalized();
        if (delta.Length() > ent.Comp.MaxDistance)
            delta = direction * ent.Comp.MaxDistance;

        if (!_throwing.TryThrow(performer, delta, ent.Comp.Speed))
            return;

        _audio.PlayPredicted(ent.Comp.Sound, performer, performer);

        var leaper = EnsureComp<ADTActiveLeaperComponent>(performer);
        leaper.Direction = direction;
        leaper.Collided = false;
        Dirty(performer, leaper);

        args.Handled = true;
    }

    private void OnLeaperCollide(Entity<ADTActiveLeaperComponent> ent, ref StartCollideEvent args)
    {
        if (ent.Comp.Collided || !args.OtherFixture.Hard || args.OtherEntity == ent.Owner)
            return;

        if (!TryComp<ADTTargetedLeapComponent>(ent, out var leap))
            return;

        if (args.OurFixture.Hard)
        {
            if (args.OtherBody.BodyType != BodyType.Static && args.OtherBody.Mass < leap.MinCollideMass)
                return;
        }
        else
        {
            if (!HasComp<MobStateComponent>(args.OtherEntity)
                || args.OtherBody.Mass < leap.MinCollideMass
                || _standing.IsDown(args.OtherEntity))
                return;
        }

        ent.Comp.Collided = true;
        Dirty(ent);

        _stun.TryKnockdown(ent.Owner, leap.CollideKnockdown, force: true);
    }

    private void OnLeaperStopThrow(Entity<ADTActiveLeaperComponent> ent, ref StopThrowEvent args)
    {
        if (!ent.Comp.Collided
            && TryComp<ADTTargetedLeapComponent>(ent, out var leap)
            && leap.InertiaSpeed > 0f
            && !_gravity.IsWeightless(ent.Owner))
        {
            _physics.SetLinearVelocity(ent, ent.Comp.Direction * leap.InertiaSpeed);
        }

        RemCompDeferred<ADTActiveLeaperComponent>(ent);
    }

    private void OnClone(Entity<ADTTargetedLeapComponent> ent, ref CloningEvent args)
    {
        if (!args.Settings.EventComponents.Contains(Factory.GetRegistration(ent.Comp.GetType()).Name))
            return;

        var target = Factory.GetComponent<ADTTargetedLeapComponent>();
        target.Action = ent.Comp.Action;
        target.MaxDistance = ent.Comp.MaxDistance;
        target.Speed = ent.Comp.Speed;
        target.InertiaSpeed = ent.Comp.InertiaSpeed;
        target.MinCollideMass = ent.Comp.MinCollideMass;
        target.CollideKnockdown = ent.Comp.CollideKnockdown;
        target.Sound = ent.Comp.Sound;
        target.FailedPopup = ent.Comp.FailedPopup;
        AddComp(args.CloneUid, target, true);
    }
}
