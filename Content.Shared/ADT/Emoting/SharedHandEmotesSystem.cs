// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Coordinates;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Emoting;

public abstract class SharedHandEmotesSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public const float InteractRange = 1f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<RequestHandEmoteEvent>(OnRequestHandEmote);
        SubscribeLocalEvent<HandEmotesComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<HandEmotesComponent, ComponentShutdown>(OnShutdown);
    }

    protected virtual void OpenWheel(EntityUid user, EntityUid target)
    {
    }

    protected void OnInteractHand(Entity<HandEmotesComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;
        if (user == args.Target || !TryComp(user, out HandEmotesComponent? userComp))
            return;

        if (!ent.Comp.Active || userComp.Active || ent.Comp.Target != user)
        {
            if (!CanOpenWheel(user, ent.Owner))
                return;

            args.Handled = true;
            OpenWheel(user, ent.Owner);
            return;
        }

        args.Handled = true;

        if (ent.Comp.Emote is not { } emoteId || !_prototype.TryIndex(emoteId, out var emote))
        {
            CancelHandEmotes(ent);
            return;
        }

        if (!HasHands(user))
        {
            _popup.PopupClient(Loc.GetString("adt-hand-emotes-no-hands"), user, user);
            return;
        }

        if (!_interaction.InRangeUnobstructed(user, args.Target, InteractRange))
        {
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-get-closer"), user, user);
            return;
        }

        PerformEmote(ent, (user, userComp), emote, user);
    }

    public bool CanOpenWheel(EntityUid user, EntityUid target)
    {
        if (user == target)
            return false;

        if (!TryComp(user, out HandEmotesComponent? userComp) || userComp.Active || !HasHands(user))
            return false;

        if (!TryComp(target, out HandEmotesComponent? targetComp) || targetComp.Active)
            return false;

        if (!_actionBlocker.CanInteract(user, target))
            return false;

        return GetAvailableEmotes(target).Count > 0;
    }

    public List<HandEmotePrototype> GetAvailableEmotes(EntityUid target)
    {
        var matched = new List<HandEmotePrototype>();
        foreach (var emote in _prototype.EnumeratePrototypes<HandEmotePrototype>())
        {
            if (CanTarget(emote, target))
                matched.Add(emote);
        }

        var available = new List<HandEmotePrototype>();
        foreach (var emote in matched)
        {
            if (emote.Fallback && matched.Exists(other => !other.Fallback && other.Name == emote.Name))
                continue;

            available.Add(emote);
        }

        return available;
    }

    private void OnRequestHandEmote(RequestHandEmoteEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user)
            return;

        if (!TryGetEntity(args.Target, out var target) || user == target)
            return;

        if (!TryComp(user, out HandEmotesComponent? userComp) ||
            !TryComp(target, out HandEmotesComponent? targetComp))
            return;

        if (!_actionBlocker.CanInteract(user, target))
            return;

        if (!HasHands(user))
        {
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-no-hands"), user, user);
            return;
        }

        if (!GetAvailableEmotes(target.Value).Exists(emote => emote.ID == args.Emote))
            return;

        if (!_interaction.InRangeUnobstructed(user, target.Value, InteractRange))
        {
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-get-closer"), user, user);
            return;
        }

        AttemptEmote((user, userComp), (target.Value, targetComp), args.Emote);
    }

    private bool HasHands(EntityUid uid)
    {
        return _hands.GetHandCount(uid) > 0;
    }

    private bool CanTarget(HandEmotePrototype emote, EntityUid target)
    {
        if (!_whitelist.IsWhitelistPassOrNull(emote.TargetWhitelist, target))
            return false;

        if (emote.TargetSpecies == null)
            return true;

        return TryComp<HumanoidProfileComponent>(target, out var profile)
               && emote.TargetSpecies.Contains(profile.Species);
    }

    private void OnMoveInput(Entity<HandEmotesComponent> ent, ref MoveInputEvent args)
    {
        if (!ent.Comp.Active || !args.HasDirectionalMovement)
            return;

        CancelHandEmotes(ent);
    }

    private void OnShutdown(Entity<HandEmotesComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsServer && ent.Comp.SpawnedEffect != null)
            QueueDel(ent.Comp.SpawnedEffect);
    }

    public void AttemptEmote(Entity<HandEmotesComponent> ent, Entity<HandEmotesComponent> target, ProtoId<HandEmotePrototype> emoteId)
    {
        if (ent.Comp.Active || target.Comp.Active)
            return;

        if (!_prototype.TryIndex(emoteId, out var emote) || !CanTarget(emote, target.Owner))
            return;

        if (!emote.RequiresConsent)
        {
            PerformEmote(ent, target, emote, ent.Owner);
            return;
        }

        var user = Identity.Entity(ent.Owner, EntityManager);
        var other = Identity.Entity(target.Owner, EntityManager);

        ent.Comp.Active = true;
        ent.Comp.Target = target.Owner;
        ent.Comp.LeaveHangingAt = Timing.CurTime + ent.Comp.LeftHangingDelay;
        ent.Comp.Emote = emoteId;

        if (_net.IsServer)
        {
            if (emote.Effect is { } effect)
                ent.Comp.SpawnedEffect = SpawnAttachedTo(effect, ent.Owner.ToCoordinates());

            EnsureComp<ADTActiveHandEmoteComponent>(ent);
        }

        Dirty(ent);

        if (emote.AttemptSelfMessage is { } selfMessage)
        {
            var popupSelf = Loc.GetString(selfMessage, ("ent", user), ("user", user), ("target", other));
            _popup.PopupEntity(popupSelf, ent.Owner, ent.Owner, PopupType.Medium);
        }

        if (_net.IsServer && emote.AttemptOthersMessage is { } othersMessage)
        {
            var popupOthers = Loc.GetString(othersMessage, ("ent", user), ("user", user), ("target", other));
            _popup.PopupEntity(popupOthers, ent.Owner, Filter.PvsExcept(ent.Owner), true, PopupType.Medium);
        }
    }

    public void CancelHandEmotes(Entity<HandEmotesComponent> ent)
    {
        if (!ent.Comp.Active && ent.Comp.SpawnedEffect == null)
            return;

        ent.Comp.Active = false;
        ent.Comp.Target = null;
        ent.Comp.Emote = null;

        if (_net.IsServer)
        {
            if (ent.Comp.SpawnedEffect != null)
                QueueDel(ent.Comp.SpawnedEffect);

            ent.Comp.SpawnedEffect = null;
            RemCompDeferred<ADTActiveHandEmoteComponent>(ent);
        }

        Dirty(ent);
    }

    private void PerformEmote(Entity<HandEmotesComponent> ent, Entity<HandEmotesComponent> user, HandEmotePrototype emote, EntityUid predictedBy)
    {
        var initiator = ent.Owner;
        var responder = user.Owner;
        var initiatorName = Identity.Entity(initiator, EntityManager);
        var responderName = Identity.Entity(responder, EntityManager);

        _rotate.TryFaceCoordinates(initiator, _transform.GetMapCoordinates(responder).Position);

        if (emote.RequiresConsent)
            _rotate.TryFaceCoordinates(responder, _transform.GetMapCoordinates(initiator).Position);

        var responderMessage = Loc.GetString(emote.ResponderMessage,
            ("ent", initiatorName),
            ("user", initiatorName),
            ("target", initiatorName));

        _popup.PopupEntity(responderMessage, responder, responder, PopupType.Medium);

        var initiatorMessage = Loc.GetString(emote.InitiatorMessage,
            ("ent", initiatorName),
            ("user", initiatorName),
            ("target", responderName));

        _popup.PopupEntity(initiatorMessage, initiator, initiator, PopupType.Medium);

        _audio.PlayPredicted(emote.Sound, responder, predictedBy);

        if (emote.ResponderLunge)
            Lunge(responder, initiator, predictedBy);

        Lunge(initiator, responder, predictedBy);

        if (emote.PerformEffect is { } performEffect)
            PredictedSpawnAttachedTo(performEffect, responder.ToCoordinates());

        if (emote.InitiatorPerformEffect is { } initiatorPerformEffect)
            PredictedSpawnAttachedTo(initiatorPerformEffect, initiator.ToCoordinates());

        if (_net.IsServer)
        {
            var othersMessage = Loc.GetString(emote.OthersMessage,
                ("ent", initiatorName),
                ("user", initiatorName),
                ("target", responderName));

            var others = Filter.PvsExcept(responder).RemovePlayerByAttachedEntity(initiator);
            _popup.PopupEntity(othersMessage, initiator, others, true, PopupType.Medium);
        }

        CancelHandEmotes(ent);
        CancelHandEmotes(user);
    }

    private void Lunge(EntityUid user, EntityUid target, EntityUid predictedBy)
    {
        var userXform = Transform(user);
        var targetPos = _transform.GetWorldPosition(target);
        var localPos = Vector2.Transform(targetPos, _transform.GetInvWorldMatrix(userXform));
        localPos = userXform.LocalRotation.RotateVec(localPos);

        if (_net.IsClient || user == predictedBy)
        {
            _melee.DoLunge(user, target, Angle.Zero, localPos, null, user == predictedBy);
            return;
        }

        var filter = Filter.Pvs(user, entityManager: EntityManager).RemovePlayerByAttachedEntity(predictedBy);
        RaiseNetworkEvent(new MeleeLungeEvent(GetNetEntity(user), GetNetEntity(target), Angle.Zero, localPos, null), filter);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = Timing.CurTime;
        var query = EntityQueryEnumerator<ADTActiveHandEmoteComponent, HandEmotesComponent>();
        while (query.MoveNext(out var uid, out _, out var comp))
        {
            if (time < comp.LeaveHangingAt)
                continue;

            CancelHandEmotes((uid, comp));
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-left-hanging"), uid, uid, PopupType.SmallCaution);
        }
    }
}
