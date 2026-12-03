// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using System.Numerics;
using Content.Shared.Bed.Sleep;
using Content.Shared.Coordinates;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Emoting;

public sealed class HandEmotesSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly VerbCategory HandEmotesCategory = new("adt-verb-categories-hand-emotes", null);

    private static readonly ResPath EmotesRsi = new("ADT/Effects/hand_emotes.rsi");

    private const float InteractRange = 1f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandEmotesComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<HandEmotesComponent, GetVerbsEvent<InteractionVerb>>(OnGetEmoteVerbs);
        SubscribeLocalEvent<HandEmotesComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<HandEmotesComponent, ComponentShutdown>(OnShutdown);

        SubscribeLocalEvent<ADTPettableComponent, GetVerbsEvent<InteractionVerb>>(OnGetPetVerbs);
    }

    private void OnInteractHand(Entity<HandEmotesComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;
        if (user == args.Target || !TryComp(user, out HandEmotesComponent? userComp))
            return;

        if (!ent.Comp.Active || userComp.Active || ent.Comp.Target != user)
            return;

        args.Handled = true;

        if (!_interaction.InRangeUnobstructed(user, args.Target, InteractRange))
        {
            _popup.PopupEntity(Loc.GetString("adt-hand-emotes-get-closer"), user, user);
            return;
        }

        PerformEmote(ent, (user, userComp));
    }

    private void OnGetEmoteVerbs(Entity<HandEmotesComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        if (user == ent.Owner || !TryComp(user, out HandEmotesComponent? userComp))
            return;

        if (ent.Comp.Active || userComp.Active)
            return;

        AddEmoteVerb(ref args, (user, userComp), ent, ADTHandEmoteState.Hug, "adt-hand-emotes-hug-perform", "emote_hug", 4);
        AddEmoteVerb(ref args, (user, userComp), ent, ADTHandEmoteState.Handshake, "adt-hand-emotes-handshake-perform", "emote_handshake", 3);
        AddEmoteVerb(ref args, (user, userComp), ent, ADTHandEmoteState.Highfive, "adt-hand-emotes-highfive-perform", "emote_highfive", 2);
        AddEmoteVerb(ref args, (user, userComp), ent, ADTHandEmoteState.Fistbump, "adt-hand-emotes-fistbump-perform", "emote_fistbump", 1);
    }

    private void AddEmoteVerb(
        ref GetVerbsEvent<InteractionVerb> args,
        Entity<HandEmotesComponent> user,
        Entity<HandEmotesComponent> target,
        ADTHandEmoteState state,
        string text,
        string icon,
        int priority)
    {
        args.Verbs.Add(new InteractionVerb
        {
            Act = () => AttemptEmote(user, target, state),
            Text = Loc.GetString(text),
            Category = HandEmotesCategory,
            Priority = priority,
            Icon = new SpriteSpecifier.Rsi(EmotesRsi, icon),
        });
    }

    private void OnGetPetVerbs(Entity<ADTPettableComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        if (user == ent.Owner || !CanBePetted(ent))
            return;

        args.Verbs.Add(new InteractionVerb
        {
            Act = () => Pet(user, ent),
            Text = Loc.GetString("adt-hand-emotes-pet-perform"),
            Category = HandEmotesCategory,
            Priority = 5,
            Icon = new SpriteSpecifier.Rsi(new ResPath("Effects/hearts.rsi"), "hearts"),
        });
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

    public void AttemptEmote(Entity<HandEmotesComponent> ent, Entity<HandEmotesComponent> target, ADTHandEmoteState state)
    {
        if (ent.Comp.Active || target.Comp.Active)
            return;

        var (effect, key) = state switch
        {
            ADTHandEmoteState.Fistbump => (ent.Comp.FistBumpEffect, "fistbump"),
            ADTHandEmoteState.Highfive => (ent.Comp.HighFiveEffect, "highfive"),
            ADTHandEmoteState.Hug => (ent.Comp.HugEffect, "hug"),
            ADTHandEmoteState.Handshake => (ent.Comp.HandshakeEffect, "handshake"),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };

        var user = Identity.Entity(ent.Owner, EntityManager);
        var other = Identity.Entity(target.Owner, EntityManager);
        var popupSelf = Loc.GetString($"adt-hand-emotes-{key}-attempt-self", ("ent", user), ("target", other));
        var popupOthers = Loc.GetString($"adt-hand-emotes-{key}-attempt", ("ent", user), ("target", other));

        ent.Comp.Active = true;
        ent.Comp.Target = target.Owner;
        ent.Comp.LeaveHangingAt = _timing.CurTime + ent.Comp.LeftHangingDelay;
        ent.Comp.State = state;

        if (_net.IsServer)
        {
            ent.Comp.SpawnedEffect = SpawnAttachedTo(effect, ent.Owner.ToCoordinates());
            EnsureComp<ADTActiveHandEmoteComponent>(ent);
        }

        Dirty(ent);

        _popup.PopupEntity(popupSelf, ent.Owner, ent.Owner, PopupType.Medium);

        if (_net.IsServer)
            _popup.PopupEntity(popupOthers, ent.Owner, Filter.PvsExcept(ent.Owner), true, PopupType.Medium);
    }

    public void CancelHandEmotes(Entity<HandEmotesComponent> ent)
    {
        if (!ent.Comp.Active && ent.Comp.SpawnedEffect == null)
            return;

        ent.Comp.Active = false;
        ent.Comp.Target = null;

        if (_net.IsServer)
        {
            if (ent.Comp.SpawnedEffect != null)
                QueueDel(ent.Comp.SpawnedEffect);

            ent.Comp.SpawnedEffect = null;
            RemCompDeferred<ADTActiveHandEmoteComponent>(ent);
        }

        Dirty(ent);
    }

    private void PerformEmote(Entity<HandEmotesComponent> ent, Entity<HandEmotesComponent> user)
    {
        var (sound, key) = ent.Comp.State switch
        {
            ADTHandEmoteState.Fistbump => (ent.Comp.FistBumpSound, "fistbump"),
            ADTHandEmoteState.Highfive => (ent.Comp.HighFiveSound, "highfive"),
            ADTHandEmoteState.Hug => (ent.Comp.HugSound, "hug"),
            ADTHandEmoteState.Handshake => (ent.Comp.HandshakeSound, "handshake"),
            _ => throw new ArgumentOutOfRangeException(),
        };

        var initiator = ent.Owner;
        var responder = user.Owner;
        var initiatorName = Identity.Entity(initiator, EntityManager);
        var responderName = Identity.Entity(responder, EntityManager);

        _popup.PopupEntity(Loc.GetString($"adt-hand-emotes-{key}-self", ("target", initiatorName)), responder, responder, PopupType.Medium);
        _audio.PlayPredicted(sound, responder, responder);

        FaceEachOther(responder, initiator);
        Lunge(responder, initiator, true);

        if (_net.IsServer)
        {
            _popup.PopupEntity(Loc.GetString($"adt-hand-emotes-{key}-self", ("target", responderName)), initiator, initiator, PopupType.Medium);

            var others = Filter.PvsExcept(responder).RemovePlayerByAttachedEntity(initiator);
            _popup.PopupEntity(Loc.GetString($"adt-hand-emotes-{key}", ("ent", initiatorName), ("target", responderName)), initiator, others, true, PopupType.Medium);

            Lunge(initiator, responder, false);
        }

        CancelHandEmotes(ent);
        CancelHandEmotes(user);
    }

    private bool CanBePetted(EntityUid uid)
    {
        if (HasComp<SleepingComponent>(uid))
            return false;

        return _mobState.IsAlive(uid);
    }

    private void Pet(EntityUid user, Entity<ADTPettableComponent> target)
    {
        if (!CanBePetted(target))
            return;

        var time = _timing.CurTime;
        if (time < target.Comp.NextPet)
            return;

        target.Comp.NextPet = time + target.Comp.Delay;
        Dirty(target);

        var userName = Identity.Entity(user, EntityManager);
        var targetName = Identity.Entity(target.Owner, EntityManager);

        _popup.PopupEntity(Loc.GetString(target.Comp.SelfMessage, ("target", targetName)), target, user);
        _audio.PlayPredicted(target.Comp.Sound, target, user);
        _rotate.TryFaceCoordinates(user, _transform.GetMapCoordinates(target.Owner).Position);

        if (!_net.IsServer)
            return;

        _popup.PopupEntity(Loc.GetString(target.Comp.TargetMessage, ("user", userName)), target, target);

        var others = Filter.PvsExcept(user).RemovePlayerByAttachedEntity(target);
        _popup.PopupEntity(Loc.GetString(target.Comp.OthersMessage, ("user", userName), ("target", targetName)), target, others, true);

        if (target.Comp.Effect is { } effect)
            Spawn(effect, _transform.GetMapCoordinates(target.Owner));
    }

    private void FaceEachOther(EntityUid first, EntityUid second)
    {
        _rotate.TryFaceCoordinates(first, _transform.GetMapCoordinates(second).Position);
        _rotate.TryFaceCoordinates(second, _transform.GetMapCoordinates(first).Position);
    }

    private void Lunge(EntityUid user, EntityUid target, bool predicted)
    {
        var userXform = Transform(user);
        var targetPos = _transform.GetWorldPosition(target);
        var localPos = Vector2.Transform(targetPos, _transform.GetInvWorldMatrix(userXform));
        localPos = userXform.LocalRotation.RotateVec(localPos);
        _melee.DoLunge(user, target, Angle.Zero, localPos, null, predicted);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = _timing.CurTime;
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
