using System.Linq;
using Content.Shared.ADT.Emoting;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Emoting;
using Content.Shared.Hands;
using Content.Shared.Humanoid;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs;
using Content.Shared.Movement.Events;
using Content.Shared.Speech;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    private readonly PriorityQueue<SocialPanelEui, TimeSpan> _scheduledPanelRefreshes = new();
    private readonly Dictionary<SocialPanelEui, TimeSpan> _panelRefreshTimes = new();

    private void InitializeRefreshEvents()
    {
        SubscribeLocalEvent<SocialPanelParticipantComponent, MoveEvent>(OnParticipantMoved);
        SubscribeLocalEvent<SocialPanelParticipantComponent, ComponentShutdown>(OnParticipantShutdown);

        SubscribeLocalEvent<SocialPanelParticipantComponent, DidEquipEvent>(OnParticipantEvent<DidEquipEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, DidUnequipEvent>(OnParticipantEvent<DidUnequipEvent>);
        SubscribeLocalEvent<SocialPanelParticipantComponent, HandCountChangedEvent>(OnParticipantEvent<HandCountChangedEvent>);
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

    private void MarkPanelDirty(SocialPanelEui panel, bool immediate = false)
    {
        if (panel.IsShutDown)
            return;

        if (immediate)
            panel.NextRefresh = TimeSpan.Zero;

        var now = _timing.CurTime;
        var refreshTime = immediate || panel.NextRefresh <= now ? now : panel.NextRefresh;
        if (_panelRefreshTimes.TryGetValue(panel, out var scheduled) && scheduled <= refreshTime)
            return;

        _panelRefreshTimes[panel] = refreshTime;
        _scheduledPanelRefreshes.Enqueue(panel, refreshTime);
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
        var rules = Rules;
        while (_scheduledPanelRefreshes.TryPeek(out var panel, out var refreshTime) && refreshTime <= now)
        {
            _scheduledPanelRefreshes.Dequeue();
            if (!_panelRefreshTimes.TryGetValue(panel, out var scheduled) || scheduled != refreshTime)
                continue;

            _panelRefreshTimes.Remove(panel);
            if (panel.IsShutDown)
                continue;

            if (!TryComp<SocialPanelComponent>(panel.User, out var comp) ||
                !comp.Panels.TryGetValue(panel.Target, out var current) || current != panel)
                continue;

            if (panel.Player.AttachedEntity != panel.User || !TryGetContext(panel.User, panel.Target, out var context))
            {
                panel.Close();
                continue;
            }

            RefreshPanel(panel, comp, context);
            panel.NextRefresh = now + rules.CheckInterval;
        }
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
