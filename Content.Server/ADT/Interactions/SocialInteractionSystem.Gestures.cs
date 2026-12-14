// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14
// Copyright (c) 2026 AdventureTimeSS14

using System.Numerics;
using Content.Server._RMC14.Atmos;
using Content.Server.Buckle.Systems;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Interactions;
using Content.Shared.Bed.Sleep;
using Content.Shared.Coordinates;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Whitelist;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private SharedMeleeWeaponSystem _animations = default!;

    private void InitializeGestures()
    {
        SubscribeLocalEvent<HandEmotesComponent, InteractHandEvent>(OnAnswerGesture,
            after: [typeof(BuckleSystem), typeof(RMCFlammableSystem), typeof(SleepingSystem)]);
        SubscribeLocalEvent<PendingGestureComponent, MoveInputEvent>(OnGestureMove);
        // Expired offers are removed after the panel refresh for this tick.
        SubscribeLocalEvent<PendingGestureComponent, ComponentRemove>(OnGestureRemoved);
    }

    private bool TryGetGestureState(EntityUid user, EntityUid target, out SocialGestureState state)
    {
        state = default;
        if (user == target || !HasComp<HandEmotesComponent>(user) || !HasComp<HandEmotesComponent>(target) ||
            !_blocker.CanInteract(user, target))
            return false;

        if (HasComp<PendingGestureComponent>(user))
            state = new(true);
        else if (TryComp<PendingGestureComponent>(target, out var offer))
        {
            var canAnswer = offer.Target == user && offer.Expires > _timing.CurTime;
            state = canAnswer ? new(true, offer.Action) : new(true);
        }

        return true;
    }

    private HandEmotePrototype? ResolveGesture(ProtoId<HandEmotePrototype> id, EntityUid target)
    {
        var basis = ProtoMan.Index(id);
        if (basis.Variants.Count != 0 && TryComp<HumanoidProfileComponent>(target, out var profile) &&
            basis.Variants.TryGetValue(profile.Species, out var variantId) &&
            ProtoMan.TryIndex(variantId, out var variant) && _whitelist.IsWhitelistPassOrNull(variant.TargetWhitelist, target))
            return variant;

        return _whitelist.IsWhitelistPassOrNull(basis.TargetWhitelist, target) ? basis : null;
    }

    private bool TryGesture(SocialPanelEui panel, SocialInteractionPrototype action, HandEmotePrototype gesture, bool hidden)
    {
        var user = panel.User;
        var target = panel.Target;
        if (TryComp<PendingGestureComponent>(target, out var incoming))
            return incoming.Action.Id == action.ID && TryAnswerGesture(target, user, incoming, hidden);

        if (!gesture.RequiresConsent)
        {
            FinishGesture(user, target, action, gesture, hidden);
            return true;
        }

        var offer = EnsureComp<PendingGestureComponent>(user);
        offer.Action = action.ID;
        offer.Target = target;
        offer.Hidden = hidden;
        offer.Expires = _timing.CurTime + Comp<HandEmotesComponent>(user).LeftHangingDelay;
        if (!hidden && gesture.Effect is { } effect)
            offer.Effect = SpawnAttachedTo(effect, user.ToCoordinates());
        RefreshParticipants(user, target);

        var from = Identity.Entity(user, EntityManager);
        var to = Identity.Entity(target, EntityManager);
        string Message(LocId key) => Loc.GetString(key, ("ent", from), ("user", from), ("target", to));
        if (gesture.AttemptSelfMessage is { } self)
            _popup.PopupEntity(Message(self), user, user, PopupType.Medium);
        if (gesture.AttemptOthersMessage is { } others)
        {
            var message = Message(others);
            if (hidden)
            {
                _popup.PopupEntity(message, user, target, PopupType.Medium);
                _adminLog.Add(LogType.Chat, LogImpact.Low, $"{user} offered hidden gesture {action.ID} to {target}: {message}");
            }
            else
                _popup.PopupEntity(message, user, Filter.PvsExcept(user), true, PopupType.Medium);
        }
        return true;
    }

    private void OnAnswerGesture(Entity<HandEmotesComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !TryComp<PendingGestureComponent>(ent, out var offer) || offer.Target != args.User)
            return;

        args.Handled = true;
        TryAnswerGesture(ent.Owner, args.User, offer, false);
    }

    private bool TryAnswerGesture(EntityUid user, EntityUid target, PendingGestureComponent offer, bool hidden)
    {
        if (offer.Target != target)
            return false;

        if (!TryGetContext(user, target, out var context) || !context.InReach ||
            !_interaction.InRangeUnobstructed(target, user))
        {
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-get-closer"), target, target);
            return false;
        }

        if (!context.CanAct || !TryGetGestureState(target, user, out var gestures) || gestures.Incoming != offer.Action ||
            !_blocker.CanInteract(user, target) || !_blocker.CanEmote(target) ||
            !ProtoMan.TryIndex(offer.Action, out var action) || action.HandEmote is not { } id ||
            ResolveGesture(id, target) is not { RequiresConsent: true } gesture ||
            !MeetsRequirements(context, action))
            return false;

        hidden |= offer.Hidden;
        CancelGesture(user);
        FinishGesture(user, target, action, gesture, hidden);
        return true;
    }

    private void FinishGesture(EntityUid user, EntityUid target, SocialInteractionPrototype action,
        HandEmotePrototype gesture, bool hidden)
    {
        var from = Identity.Entity(user, EntityManager);
        var to = Identity.Entity(target, EntityManager);
        string Message(LocId key, EntityUid other) => Loc.GetString(key, ("ent", from), ("user", from), ("target", other));
        _popup.PopupEntity(Message(gesture.InitiatorMessage, to), user, user, PopupType.Medium);
        _popup.PopupEntity(Message(gesture.ResponderMessage, from), target, target, PopupType.Medium);
        if (!hidden)
        {
            var others = Filter.PvsExcept(target).RemovePlayerByAttachedEntity(user);
            _popup.PopupEntity(Message(gesture.OthersMessage, to), user, others, true, PopupType.Medium);
            _rotate.TryFaceCoordinates(user, _transform.GetMapCoordinates(target).Position);
            if (gesture.RequiresConsent)
                _rotate.TryFaceCoordinates(target, _transform.GetMapCoordinates(user).Position);
            if (gesture.ResponderLunge)
                GestureAnimation(target, user);
            GestureAnimation(user, target);
            if (gesture.PerformEffect is { } effect)
                SpawnAttachedTo(effect, target.ToCoordinates());
            if (gesture.InitiatorPerformEffect is { } selfEffect)
                SpawnAttachedTo(selfEffect, user.ToCoordinates());
        }

        DisplayAction(user, target, action, hidden, gesture);
    }

    private void GestureAnimation(EntityUid user, EntityUid target)
    {
        var xform = Transform(user);
        var local = Vector2.Transform(_transform.GetWorldPosition(target), _transform.GetInvWorldMatrix(xform));
        _animations.DoLunge(user, target, Angle.Zero, xform.LocalRotation.RotateVec(local), null, predicted: false);
    }

    private void OnGestureMove(Entity<PendingGestureComponent> ent, ref MoveInputEvent args)
    {
        if (args.HasDirectionalMovement)
            CancelGesture(ent.Owner);
    }

    private void CancelGesture(EntityUid user)
    {
        RemComp<PendingGestureComponent>(user);
    }

    private void OnGestureRemoved(Entity<PendingGestureComponent> ent, ref ComponentRemove args)
    {
        if (ent.Comp.Effect is { } effect)
            QueueDel(effect);
        RefreshParticipants(ent.Owner, ent.Comp.Target);
    }

    private void RefreshParticipants(EntityUid user, EntityUid target)
    {
        MarkEntityPanelsDirty(user, true);
        MarkEntityPanelsDirty(target, true);
    }

    private void UpdateGestures(TimeSpan now)
    {
        var query = EntityQueryEnumerator<PendingGestureComponent>();
        while (query.MoveNext(out var uid, out var offer))
        {
            if (now < offer.Expires && !TerminatingOrDeleted(offer.Target))
                continue;
            RemCompDeferred<PendingGestureComponent>(uid);
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-left-hanging"), uid, uid, PopupType.SmallCaution);
        }
    }
}
