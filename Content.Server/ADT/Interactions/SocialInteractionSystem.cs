using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.EUI;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Interactions;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Database;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem : EntitySystem
{
    [Dependency] private EuiManager _euis = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SocialSoundSystem _sounds = default!;

    private SocialPanelPrototype _rules = default!;
    private SocialPanelPrototype Rules => _rules;

    public override void Initialize()
    {
        base.Initialize();
        InitializeGestures();
        InitializeEmotes();
        InitializeQuickActions();
        InitializeRefreshEvents();
        _rules = ProtoMan.Index(SocialPanelPrototype.Default);
        CacheAvailability();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ =>
        {
            _rules = ProtoMan.Index(SocialPanelPrototype.Default);
            CacheAvailability();
            MarkAllPanelsDirty();
        });
        SubscribeLocalEvent<MobStateComponent, PlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<SocialPanelComponent, PlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<SocialPanelComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SocialPanelComponent, SocialCarryDoAfterEvent>(OnCarryFinished);
        SubscribeNetworkEvent<OpenSocialPanelEvent>(OnOpen);
        SubscribeNetworkEvent<SocialPreferencesEvent>(OnPreferences);
        SubscribeNetworkEvent<SetSocialOverrideEvent>(OnSetOverride);
    }

    private void OnAttached(Entity<MobStateComponent> ent, ref PlayerAttachedEvent args)
    {
        EnsureComp<SocialPanelComponent>(ent);
        MarkEntityPanelsDirty(ent.Owner, true);
    }

    private void OnDetached(Entity<SocialPanelComponent> ent, ref PlayerDetachedEvent args)
    {
        CancelGesture(ent.Owner);
        RemComp<SocialPanelComponent>(ent);
    }

    private void OnShutdown(Entity<SocialPanelComponent> ent, ref ComponentShutdown args)
    {
        foreach (var panel in ent.Comp.Panels.Values)
        {
            if (!panel.IsShutDown)
                panel.Close();
        }

        foreach (var action in ent.Comp.QuickActions.Values)
            QueueDel(action);

        MarkEntityPanelsDirty(ent.Owner, true);
    }

    private void OnOpen(OpenSocialPanelEvent msg, EntitySessionEventArgs args)
    {
        if (TryGetEntity(msg.Target, out var target))
            OpenPanel(args.SenderSession, target.Value);
    }

    internal SocialPanelEui? OpenPanel(ICommonSession session, EntityUid target)
    {
        if (session.AttachedEntity is not { } user || !TryComp<SocialPanelComponent>(user, out var comp) ||
            !TryGetContext(user, target, out var context))
            return null;

        if (comp.Panels.TryGetValue(target, out var existing))
        {
            existing.SendMessage(new FocusSocialPanel());
            return existing;
        }

        var panel = new SocialPanelEui(this, user, target);
        comp.Panels.Add(target, panel);
        EnsureComp<SocialPanelParticipantComponent>(user).Panels.Add(panel);
        if (target != user)
            EnsureComp<SocialPanelParticipantComponent>(target).Panels.Add(panel);
        _euis.OpenEui(panel, session);
        RefreshPanel(panel, comp, context);
        ScheduleNextCheck(panel);
        return panel;
    }

    public void PanelClosed(SocialPanelEui panel)
    {
        panel.ScheduledAt = null;
        UntrackPanelParticipant(panel.User, panel);
        if (panel.Target != panel.User)
            UntrackPanelParticipant(panel.Target, panel);

        if (!TryComp<SocialPanelComponent>(panel.User, out var comp))
            return;

        comp.Panels.Remove(panel.Target);
    }

    private void OnPreferences(SocialPreferencesEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user || GetNetEntity(user) != msg.User ||
            !TryComp<SocialPanelComponent>(user, out var comp) || msg.Actions == null || msg.Reactions == null)
            return;

        ApplyPreferences((user, comp), msg);
    }

    internal void ApplyPreferences(Entity<SocialPanelComponent> ent, SocialPreferencesEvent msg)
    {
        var (user, comp) = ent;
        var limit = _config.GetCVar(ADTCCVars.CustomInteractionLimit);
        var incoming = new Dictionary<string, CustomInteraction>();
        foreach (var action in msg.Actions.Take(limit))
        {
            if (action == null || !action.Sanitize(_sounds) || !incoming.TryAdd(action.Id, action))
                continue;

            if (comp.Actions.TryGetValue(action.Id, out var previous) && previous.Matches(action))
            {
                incoming[action.Id] = previous;
                continue;
            }

            if (comp.Loaded)
            {
                var operation = previous == null ? "created" : "edited";
                _adminLog.Add(LogType.Chat, LogImpact.Low,
                    $"{user} {operation} social interaction {action.Id} ({action.Name}): {action.Message}");
            }
        }

        foreach (var (id, previous) in comp.Actions)
        {
            if (!incoming.ContainsKey(id))
                _adminLog.Add(LogType.Chat, LogImpact.Low, $"{user} deleted social interaction {id} ({previous.Name})");
        }

        comp.Loaded = true;
        comp.AllowCustom = msg.AllowCustom;
        comp.Actions = incoming;
        comp.Reactions.Clear();
        foreach (var (kind, selection) in msg.Reactions)
        {
            if (kind == SocialReaction.None || !Enum.IsDefined(kind) || selection.Id == null ||
                !incoming.TryGetValue(selection.Id, out var reaction) || reaction.Scope == SocialScope.Self)
                continue;

            comp.Reactions[kind] = (reaction, selection.Hidden);
        }
        if (msg.Overrides != null)
        {
            comp.Overrides.Clear();
            comp.EmoteOverrides.Clear();
            foreach (var (key, value) in msg.Overrides.Take(_actions.Length + _emotes.Length))
                ApplyOverride(comp, key, value);
        }
        RefreshQuickActions(ent);
        MarkEntityPanelsDirty(user, true);
    }

    private void OnSetOverride(SetSocialOverrideEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user || GetNetEntity(user) != msg.User ||
            !TryComp<SocialPanelComponent>(user, out var comp))
            return;

        ApplyOverride(comp, msg.Key, msg.Value);
    }

    private void ApplyOverride(SocialPanelComponent comp, string key, SocialActionOverride? value)
    {
        if (string.IsNullOrEmpty(key) || key.Length > SocialPanelCommand.MaxKeyLength)
            return;

        var overrides = comp.Overrides;
        var requiresTarget = false;
        if (key.StartsWith(SocialPanelState.EmotePrefix, StringComparison.Ordinal))
        {
            key = key[SocialPanelState.EmotePrefix.Length..];
            if (!ProtoMan.TryIndex<EmotePrototype>(key, out var emote) || !IsPanelEmote(emote))
                return;
            overrides = comp.EmoteOverrides;
        }
        else if (ProtoMan.TryIndex<SocialInteractionPrototype>(key, out var action))
            requiresTarget = action.RequiresTarget;
        else
            return;

        if (value == null)
            overrides.Remove(key);
        else if (value.Sanitize(requiresTarget, _sounds))
            overrides[key] = value;
    }

    public void HandleCommand(SocialPanelEui panel, SocialPanelCommand msg)
    {
        if (!TryComp<SocialPanelComponent>(panel.User, out var comp) ||
            !comp.Panels.TryGetValue(panel.Target, out var current) || current != panel ||
            msg.Key == null || msg.Key.Length > SocialPanelCommand.MaxKeyLength ||
            msg.Revision is { Length: > SocialPanelCommand.MaxRevisionLength })
            return;

        if (msg.Answer)
            TryAnswerCommand((panel.User, comp), panel, msg);
        else
            TryPerform((panel.User, comp), panel.Target, msg.Key, msg.Hidden, panel, msg.Revision);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        UpdateGestures(now);
        RefreshScheduledPanels(now);
    }
}
