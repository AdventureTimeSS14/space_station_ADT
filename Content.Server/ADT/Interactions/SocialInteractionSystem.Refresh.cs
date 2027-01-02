using System.Linq;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Emoting;
using Content.Shared.Hands;
using Content.Shared.Humanoid;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Movement.Events;
using Content.Shared.Speech;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    private readonly PriorityQueue<SocialPanelEui, TimeSpan> _panelChecks = new();

    private void InitializeRefreshEvents()
    {
        SubscribeLocalEvent<SocialPanelParticipantComponent, MoveEvent>(OnParticipantMoved);
        SubscribeLocalEvent<SocialPanelParticipantComponent, ComponentShutdown>(OnParticipantShutdown);

        SubscribeLocalEvent<SocialPanelParticipantComponent, DidEquipEvent>(OnParticipantEvent<DidEquipEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, DidUnequipEvent>(OnParticipantEvent<DidUnequipEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, DidEquipHandEvent>(OnParticipantEvent<DidEquipHandEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, DidUnequipHandEvent>(OnParticipantEvent<DidUnequipHandEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, HandCountChangedEvent>(OnParticipantEvent<HandCountChangedEvent>);
        SubscribeLocalEvent<ItemComponent, HandSelectedEvent>((_, _, args) => MarkEntityPanelsDirty(args.User));
        SubscribeLocalEvent<ItemComponent, HandDeselectedEvent>((_, _, args) => MarkEntityPanelsDirty(args.User));
        SubscribeLocalEvent<SocialPanelParticipantComponent, OrganInsertedIntoEvent>(OnParticipantEvent<OrganInsertedIntoEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, OrganRemovedFromEvent>(OnParticipantEvent<OrganRemovedFromEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, ApplyOrganMarkingsEvent>(OnParticipantEvent<ApplyOrganMarkingsEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, MobStateChangedEvent>(OnParticipantEvent<MobStateChangedEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, SleepStateChangedEvent>(OnParticipantEvent<SleepStateChangedEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, HumanoidProfileLoadedEvent>(OnParticipantEvent<HumanoidProfileLoadedEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, SpeechAllowedEmotesChangedEvent>(OnParticipantEvent<SpeechAllowedEmotesChangedEvent>);

        SubscribeRefreshComponent<EmotingComponent>();
        SubscribeRefreshComponent<HandEmotesComponent>();
        SubscribeRefreshComponent<SleepingComponent>();
    }

    private void SubscribeRefreshComponent<T>() where T : Component
    {
        SubscribeLocalEvent<T, ComponentStartup>(OnRelevantComponentStartup<T>);
        SubscribeLocalEvent<T, ComponentShutdown>(OnRelevantComponentShutdown<T>);
    }

    private void OnRelevantComponentStartup<T>(Entity<T> ent, ref ComponentStartup args) where T : Component =>
        MarkEntityPanelsDirty(ent.Owner);

    private void OnRelevantComponentShutdown<T>(Entity<T> ent, ref ComponentShutdown args) where T : Component =>
        MarkEntityPanelsDirty(ent.Owner);

    private void OnParticipantEvent<TEvent>(Entity<SocialPanelParticipantComponent> ent, ref TEvent args) =>
        MarkEntityPanelsDirty(ent.Owner);

    private void ScheduleNextCheck(SocialPanelEui panel)
    {
        panel.NextRefresh = _timing.CurTime + Rules.CheckInterval;
        if (panel.User != panel.Target || HasComp<ADTPaiProjectorComponent>(panel.User))
            ScheduleCheck(panel, panel.NextRefresh);
    }

    private void MarkPanelDirty(SocialPanelEui panel, bool immediate = false)
    {
        if (panel.IsShutDown)
            return;

        panel.RefreshRequested = true;
        ScheduleCheck(panel, immediate ? _timing.CurTime : panel.NextRefresh);
    }

    private void ScheduleCheck(SocialPanelEui panel, TimeSpan when)
    {
        if (panel.ScheduledAt <= when)
            return;

        panel.ScheduledAt = when;
        _panelChecks.Enqueue(panel, when);
    }

    private void MarkEntityPanelsDirty(EntityUid entity, bool immediate = false)
    {
        if (!TryComp<SocialPanelParticipantComponent>(entity, out var participant))
            return;

        foreach (var panel in participant.Panels)
            MarkPanelDirty(panel, immediate);
    }

    private void MarkMovementPanelsDirty(EntityUid entity)
    {
        if (!TryComp<SocialPanelParticipantComponent>(entity, out var participant))
            return;

        foreach (var panel in participant.Panels)
        {
            if (panel.User != entity || panel.Target != entity)
                MarkPanelDirty(panel);
        }
    }

    private void MarkAllPanelsDirty()
    {
        var query = EntityQueryEnumerator<SocialPanelComponent>();
        while (query.MoveNext(out _, out var comp))
        {
            foreach (var panel in comp.Panels.Values)
                MarkPanelDirty(panel, true);
        }
    }

    private void RefreshScheduledPanels(TimeSpan now)
    {
        while (_panelChecks.TryPeek(out var panel, out var time) && time <= now)
        {
            _panelChecks.Dequeue();
            if (panel.IsShutDown || panel.ScheduledAt != time)
                continue;

            panel.ScheduledAt = null;
            if (panel.Player.AttachedEntity != panel.User || !TryRefreshPanel(panel))
            {
                panel.Close();
                continue;
            }

            ScheduleNextCheck(panel);
        }
    }

    private bool TryRefreshPanel(SocialPanelEui panel)
    {
        if (!panel.RefreshRequested && panel.EmoteSource == GetEmoteSource(panel.User))
            return _interaction.InRangeAndAccessible(panel.User, panel.Target, _panelRange);

        panel.RefreshRequested = false;
        if (!TryComp<SocialPanelComponent>(panel.User, out var comp) ||
            !comp.Panels.TryGetValue(panel.Target, out var current) || current != panel ||
            !TryGetContext(panel.User, panel.Target, out var context))
            return false;

        RefreshPanel(panel, comp, context);
        return true;
    }

    private void OnParticipantMoved(EntityUid uid, SocialPanelParticipantComponent component, ref MoveEvent args) =>
        MarkMovementPanelsDirty(uid);

    private void OnParticipantShutdown(Entity<SocialPanelParticipantComponent> ent, ref ComponentShutdown args)
    {
        foreach (var panel in ent.Comp.Panels.ToArray())
        {
            if (!panel.IsShutDown)
                panel.Close();
        }
    }

    private void UntrackPanelParticipant(EntityUid entity, SocialPanelEui panel)
    {
        if (!TryComp<SocialPanelParticipantComponent>(entity, out var participant) || !participant.Panels.Remove(panel))
            return;

        if (participant.Panels.Count == 0 && !TerminatingOrDeleted(entity))
            RemCompDeferred<SocialPanelParticipantComponent>(entity);
    }

}
