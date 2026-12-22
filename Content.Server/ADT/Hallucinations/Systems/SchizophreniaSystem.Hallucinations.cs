using Content.Server.ADT.Chat;
using Content.Server.ADT.Dissociative.Components;
using Content.Server.ADT.Pointing;
using Content.Server.Chat.Systems;
using Content.Server.Radio.EntitySystems;
using Content.Shared.ADT.Actions;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Eye;
using Content.Shared.StepTrigger.Components;
using Robust.Server.GameStates;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Hallucinations.Components;
using Content.Shared.ADT.Radio.Components;
using Content.Shared.Chat;
using Content.Shared.Follower;
using Content.Shared.Ghost.Components;
using Content.Shared.Radio.Components;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;

namespace Content.Server.ADT.Hallucinations.Systems;

public sealed partial class SchizophreniaSystem
{
    [Dependency] private FollowerSystem _follower = default!;

    private void InitializeHallucinations()
    {
        SubscribeLocalEvent<HallucinationComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<HallucinationComponent, PlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<SchizophreniaComponent, ExpandPvsEvent>(OnSchizophrenicExpandPvs);
        SubscribeLocalEvent<HallucinationComponent, ExpandPvsEvent>(OnHallucinationExpandPvs);

        SubscribeLocalEvent<HallucinationComponent, ActionAddedDirectEvent>(OnActionAdded);
        SubscribeLocalEvent<HallucinationComponent, EntityStartedFollowingEvent>(OnStartedFollowing);

        SubscribeLocalEvent<HallucinationComponent, MapInitEvent>(OnHallucinationInit);
        SubscribeLocalEvent<HallucinationComponent, ComponentShutdown>(OnHallucinationShutdown);

        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnBeforeChatMessage);
        SubscribeLocalEvent<HallucinationComponent, EntitySpokeEvent>(OnHallucinationSpoke,
            before: new[] { typeof(HeadsetSystem), typeof(RadioSystem) });
        SubscribeLocalEvent<ActiveListenerComponent, ListenAttemptEvent>(OnRadioListenAttempt);
        SubscribeLocalEvent<ActorComponent, CanHearVoiceEvent>(OnListenerCanHearVoice);
        SubscribeLocalEvent<HallucinationComponent, OverrideEmoteSoundEvent>(OverrideEmoteSound);
        SubscribeLocalEvent<HallucinationComponent, SetupPointingArrowEvent>(OnSetupPointer);

        SubscribeLocalEvent<HallucinationComponent, AttemptMobCollideEvent>(OnMobCollision);
        SubscribeLocalEvent<HallucinationComponent, AttemptMobTargetCollideEvent>(OnMobCollisionTarget);
        SubscribeLocalEvent<HallucinationComponent, PreventCollideEvent>(OnPreventCollision);
        SubscribeLocalEvent<HallucinationComponent, InteractionAttemptEvent>(OnInteractionAttempt);
    }

    #region Pvs overrides
    private void OnPlayerAttached(Entity<HallucinationComponent> ent, ref PlayerAttachedEvent args)
    {
        if (!TryComp<SchizophreniaComponent>(ent.Comp.Ent, out var schizophrenia))
            return;

        foreach (var item in schizophrenia.Hallucinations)
            _pvsOverride.AddForceSend(item, args.Player);
    }

    private void OnPlayerDetached(Entity<HallucinationComponent> ent, ref PlayerDetachedEvent args)
    {
        if (!TryComp<SchizophreniaComponent>(ent.Comp.Ent, out var schizophrenia))
            return;

        foreach (var item in schizophrenia.Hallucinations)
            _pvsOverride.RemoveForceSend(item, args.Player);
    }
    private void OnSchizophrenicExpandPvs(Entity<SchizophreniaComponent> ent, ref ExpandPvsEvent args)
    {
        AddHallucinationsToPvs(ent.Comp, ref args);
    }

    private void OnHallucinationExpandPvs(Entity<HallucinationComponent> ent, ref ExpandPvsEvent args)
    {
        if (_schizQuery.TryGetComponent(ent.Comp.Ent, out var schizophrenia))
            AddHallucinationsToPvs(schizophrenia, ref args);
    }

    private void AddHallucinationsToPvs(SchizophreniaComponent comp, ref ExpandPvsEvent args)
    {
        args.VisMask |= (int) VisibilityFlags.Hallucination;
        args.RecursiveEntities ??= new();

        foreach (var item in comp.Hallucinations)
        {
            if (!TerminatingOrDeleted(item))
                args.RecursiveEntities.Add(item);
        }
    }

    private void OnStartedFollowing(Entity<HallucinationComponent> ent, ref EntityStartedFollowingEvent args)
    {
        if (!HasComp<GhostComponent>(args.Follower) || TerminatingOrDeleted(ent.Comp.Ent) || _hallucinationQuery.HasComp(ent.Comp.Ent))
            return;

        _follower.StartFollowingEntity(args.Follower, ent.Comp.Ent);
    }

    private void OnActionAdded(Entity<HallucinationComponent> ent, ref ActionAddedDirectEvent args)
    {
        AddAsHallucination(ent.Comp.Ent, args.Action);

        if (_player.TryGetSessionByEntity(ent.Owner, out var ourSession))
            _pvsOverride.AddForceSend(args.Action, ourSession);
    }
    private void OnHallucinationInit(Entity<HallucinationComponent> ent, ref MapInitEvent args)
    {
        foreach (var action in _actions.GetActions(ent.Owner))
        {
            AddAsHallucination(ent.Comp.Ent, action);

            if (_player.TryGetSessionByEntity(ent.Owner, out var ourSession))
                _pvsOverride.AddForceSend(action, ourSession);
        }
    }

    private void OnHallucinationShutdown(Entity<HallucinationComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<SchizophreniaComponent>(ent.Comp.Ent, out var schizophrenia))
            return;

        schizophrenia.Hallucinations.Remove(ent.Owner);

        if (_player.TryGetSessionByEntity(ent.Comp.Ent, out var session))
            _pvsOverride.RemoveForceSend(ent.Owner, session);

        // For sounds that are deleted really fast but need to be heard by hallucinations
        foreach (var item in schizophrenia.Hallucinations)
        {
            if (_player.TryGetSessionByEntity(item, out var hallucinationSession))
                _pvsOverride.RemoveForceSend(ent.Owner, hallucinationSession);
        }

        if (schizophrenia.Hallucinations.Count <= 0)
            RemComp(ent.Comp.Ent, schizophrenia);
    }
    #endregion

    private void OnBeforeChatMessage(ExpandICChatRecipientsEvent args)
    {
        if (_hallucinationQuery.TryGetComponent(args.Source, out var source))
        {
            List<ICommonSession> toRemove = new();

            foreach (var recipient in args.Recipients)
            {
                if (_schizQuery.TryGetComponent(recipient.Key.AttachedEntity, out var schiz) && schiz.Idx == source.Idx)
                    continue;

                if (_hallucinationQuery.TryGetComponent(recipient.Key.AttachedEntity, out var hallucination) && hallucination.Idx == source.Idx)
                    continue;

                toRemove.Add(recipient.Key);
            }

            foreach (var item in toRemove)
                args.Recipients.Remove(item);

            return;
        }

        List<ICommonSession> hallucinationRecipients = new();

        foreach (var recipient in args.Recipients)
        {
            if (!_hallucinationQuery.TryGetComponent(recipient.Key.AttachedEntity, out var hallucination))
                continue;

            if (hallucination.Ent == args.Source)
                continue;

            var hostHeard = false;
            foreach (var session in args.Recipients.Keys)
            {
                if (session.AttachedEntity != hallucination.Ent)
                    continue;

                hostHeard = true;
                break;
            }

            if (!hostHeard)
                hallucinationRecipients.Add(recipient.Key);
        }

        foreach (var item in hallucinationRecipients)
            args.Recipients.Remove(item);
    }

    private void OnHallucinationSpoke(Entity<HallucinationComponent> ent, ref EntitySpokeEvent args)
    {
        args.Channel = null;
    }

    private void OnRadioListenAttempt(Entity<ActiveListenerComponent> ent, ref ListenAttemptEvent args)
    {
        if (!_hallucinationQuery.HasComp(args.Source))
            return;

        args.Cancel();
    }

    private void OnListenerCanHearVoice(Entity<ActorComponent> ent, ref CanHearVoiceEvent args)
    {
        if (_hallucinationQuery.TryGetComponent(args.Source, out var source))
        {
            if (_schizQuery.TryGetComponent(ent.Owner, out var schiz) && schiz.Idx == source.Idx)
                return;

            if (_hallucinationQuery.TryGetComponent(ent.Owner, out var hallucination) && hallucination.Idx == source.Idx)
                return;

            args.Cancelled = true;
            return;
        }

        if (!_hallucinationQuery.TryGetComponent(ent.Owner, out var listener))
            return;

        if (listener.Ent == args.Source)
            return;

        var range = args.Whisper ? ChatSystem.WhisperMuffledRange : ChatSystem.VoiceRange;
        if (!_transform.InRange(Transform(args.Source).Coordinates, Transform(listener.Ent).Coordinates, range))
            args.Cancelled = true;
    }

    private void OverrideEmoteSound(Entity<HallucinationComponent> ent, ref OverrideEmoteSoundEvent args)
    {
        args.Cancelled = true;

        var filter = Filter.Entities(ent.Owner, ent.Comp.Ent);
        var sound = _audio.PlayEntity(args.Sound, filter, ent.Owner, false, args.Params);

        if (!sound.HasValue)
            return;

        AddAsHallucination(ent.Comp.Ent, sound.Value.Entity, false);

        foreach (var recipient in filter.Recipients)
            _pvsOverride.AddForceSend(sound.Value.Entity, recipient);
    }

    private void OnSetupPointer(Entity<HallucinationComponent> ent, ref SetupPointingArrowEvent args)
    {
        if (_player.TryGetSessionByEntity(ent.Owner, out var hallucinationSession))
            _pvsOverride.AddForceSend(args.Arrow, hallucinationSession);

        AddAsHallucination(ent.Comp.Ent, args.Arrow, false);
    }

    #region Everything interaction-related
    private void OnMobCollision(Entity<HallucinationComponent> ent, ref AttemptMobCollideEvent args)
        => args.Cancelled = true;

    private void OnMobCollisionTarget(Entity<HallucinationComponent> ent, ref AttemptMobTargetCollideEvent args)
        => args.Cancelled = true;

    private void OnPreventCollision(Entity<HallucinationComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<StepTriggerComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnInteractionAttempt(Entity<HallucinationComponent> ent, ref InteractionAttemptEvent args)
    {
        if (args.Target == ent.Owner)
            return;

        if (HasComp<DissociativeAlterComponent>(ent.Owner) && (args.Target == null || (!TerminatingOrDeleted(args.Target.Value) && Transform(args.Target.Value).ParentUid == ent.Owner)))
            return;

        args.Cancelled = true;
    }
    #endregion
}
