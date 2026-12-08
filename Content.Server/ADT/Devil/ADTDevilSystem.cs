using Content.Server.Antag;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.Roles;
using Content.Shared.ADT.Chaplain.Systems;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.ADT.Language;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Antag;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antags = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private AlertsSystem _devilAlerts = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedChaplainSystem _chaplain = default!;

    private static readonly EntProtoId PhaseAction = "ADTActionDevilPhase";
    private static readonly EntProtoId DisguiseAction = "ADTActionDevilDisguise";
    private static readonly EntProtoId[] DevilActions =
    [
        "ADTActionDevilContract", DisguiseAction, PhaseAction,
        "ADTActionDevilSight", "ADTActionDevilHearing",
    ];

    private static readonly SoundSpecifier BriefingSound =
        new SoundPathSpecifier("/Audio/Ambience/Antag/traitor_start.ogg", AudioParams.Default.WithVolume(-8f));

    public override void Initialize()
    {
        SubscribeLocalEvent<RoleAddingEvent>(OnRoleAdding);
        SubscribeLocalEvent<RoleRemovedEvent>(OnRoleRemoved);
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<ADTDevilStatusComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<ADTDevilResourcesComponent, MindRemovedMessage>(OnResourceMindRemoved);
        SubscribeLocalEvent<ADTDevilResourcesComponent, ComponentStartup>(OnResourcesStarted);
        SubscribeLocalEvent<ADTDevilResourcesComponent, ComponentShutdown>(OnResourcesStopped);
        SubscribeLocalEvent<ADTDevilStatusComponent, ComponentStartup>(OnDevilBodyStarted);
        SubscribeLocalEvent<ADTDevilStatusComponent, ComponentShutdown>(OnDevilBodyStopped);
        InitializeContracts();
        InitializeAbilities();
    }

    private void OnRoleAdding(RoleAddingEvent args)
    {
        if (!HasComp<ADTDevilRoleComponent>(args.RoleUid))
            return;

        var economy = EnsureComp<ADTDevilEconomyComponent>(args.MindId);

        if (args.MindComponent.OwnedEntity is { } body)
        {
            EnsureComp<ADTDevilStatusComponent>(body);
            SyncResources(body, economy);
        }

        if (_players.TryGetSessionById(args.MindComponent.UserId, out var session))
            _antags.SendBriefing(session, Loc.GetString("adt-devil-role-briefing"), Color.DarkRed, BriefingSound);
    }

    private void OnRoleRemoved(RoleRemovedEvent args)
    {
        if (args.Mind.OwnedEntity is { } body &&
            HasComp<ADTDevilStatusComponent>(body) &&
            !_roles.MindHasRole<ADTDevilRoleComponent>(args.MindId))
            RemComp<ADTDevilStatusComponent>(body);

        if (!_roles.MindHasRole<ADTDevilRoleComponent>(args.MindId) &&
            TryComp<ADTDevilEconomyComponent>(args.MindId, out var economy))
        {
            if (economy.SuspendedBody is { } suspended && !TerminatingOrDeleted(suspended))
                RemComp<ADTDevilStatusComponent>(suspended);
            if (args.Mind.OwnedEntity is { } current)
                RemComp<ADTDevilResourcesComponent>(current);
            ClearDisguiseCopies(economy);
            RemComp<ADTDevilEconomyComponent>(args.MindId);
        }
    }

    private void OnMindAdded(Entity<MindContainerComponent> ent, ref MindAddedMessage args)
    {
        if (!_roles.MindHasRole<ADTDevilRoleComponent>(args.Mind.Owner))
            return;

        if (!TryComp<ADTDevilEconomyComponent>(args.Mind.Owner, out var economy))
            return;

        if (!HasComp<ADTDevilPhaseComponent>(ent))
        {
            if (economy.SuspendedBody is { } suspended && suspended != ent.Owner && !TerminatingOrDeleted(suspended))
                RemComp<ADTDevilStatusComponent>(suspended);
            economy.SuspendedBody = null;
            var status = EnsureComp<ADTDevilStatusComponent>(ent);
            SyncAbilityCooldowns(status, economy);
        }

        SyncResources(ent, economy);
    }

    private void OnResourceMindRemoved(Entity<ADTDevilResourcesComponent> ent, ref MindRemovedMessage args)
    {
        RemComp<ADTDevilResourcesComponent>(ent);
    }

    private void OnResourcesStarted(Entity<ADTDevilResourcesComponent> ent, ref ComponentStartup args)
    {
        var alerts = EnsureComp<AlertsComponent>(ent);
        _devilAlerts.ShowAlert((ent.Owner, alerts), ADTDevilResourcesComponent.SoulsAlert);
    }

    private void OnResourcesStopped(Entity<ADTDevilResourcesComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _devilAlerts.ClearAlert(ent.Owner, ADTDevilResourcesComponent.SoulsAlert);
    }

    private void SyncResources(EntityUid body, ADTDevilEconomyComponent economy)
    {
        var resources = EnsureComp<ADTDevilResourcesComponent>(body);
        if (resources.Souls == economy.Souls)
            return;

        resources.Souls = economy.Souls;
        Dirty(body, resources);
    }

    internal bool SetSouls(EntityUid body, int souls)
    {
        if (GetEconomy(body) is not { } economy)
            return false;

        economy.Souls = souls;
        SyncResources(body, economy);
        return true;
    }

    private void OnMindRemoved(Entity<ADTDevilStatusComponent> ent, ref MindRemovedMessage args)
    {
        // The phase returns to this body. Keep its action IDs and hotbar slots.
        if (HasComp<ADTDevilPhaseComponent>(args.TransferEntity) &&
            TryComp<ADTDevilEconomyComponent>(args.Mind.Owner, out var economy))
        {
            economy.SuspendedBody = ent.Owner;
            return;
        }

        RemComp<ADTDevilStatusComponent>(ent);
    }

    private void OnDevilBodyStarted(Entity<ADTDevilStatusComponent> ent, ref ComponentStartup args)
    {
        if (HasComp<Content.Shared.Mobs.Components.MobStateComponent>(ent))
            _chaplain.SetHolyAffected(ent.Owner, false, true, true);

        var reactive = EnsureComp<ReactiveComponent>(ent);
        reactive.ReactiveGroups ??= new();
        ent.Comp.AddedUnholyReaction = reactive.ReactiveGroups.TryAdd("Unholy", [ReactionMethod.Touch]);
        EnsureComp<LanguageSpeakerComponent>(ent);
        ent.Comp.AddedUniversalLanguage = !HasComp<UniversalLanguageSpeakerComponent>(ent);
        EnsureComp<UniversalLanguageSpeakerComponent>(ent);
        ent.Comp.AddedAntagVision = !HasComp<ShowAntagIconsComponent>(ent);
        EnsureComp<ShowAntagIconsComponent>(ent);

        foreach (var prototype in DevilActions)
        {
            if (_actions.AddAction(ent, prototype) is not { } action)
                continue;

            ent.Comp.Actions.Add(action);
            if (GetEconomy(ent) is not { } economy)
                continue;

            SyncAbilityCooldown(action, prototype.Id, economy);

            if (prototype == "ADTActionDevilSight")
                _actions.SetToggled(action, economy.SpiritSight);
            else if (prototype == "ADTActionDevilHearing")
                _actions.SetToggled(action, economy.SpiritHearing);
        }
    }

    private void SyncAbilityCooldowns(ADTDevilStatusComponent status, ADTDevilEconomyComponent economy)
    {
        foreach (var action in status.Actions)
        {
            if (TryComp<MetaDataComponent>(action, out var meta) && meta.EntityPrototype is { } prototype)
                SyncAbilityCooldown(action, prototype.ID, economy);
        }
    }

    private void SyncAbilityCooldown(EntityUid action, string prototype, ADTDevilEconomyComponent economy)
    {
        if (prototype != PhaseAction.Id && prototype != DisguiseAction.Id)
            return;

        var (start, end) = prototype == PhaseAction.Id
            ? (economy.PhaseStartedAt, economy.PhaseReadyAt)
            : (economy.DisguiseStartedAt, economy.DisguiseReadyAt);
        if (end > _timing.CurTime)
            _actions.SetCooldown(action, start, end);
        else
            _actions.RemoveCooldown(action);
    }

    private void OnDevilBodyStopped(Entity<ADTDevilStatusComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.AddedUniversalLanguage)
            RemComp<UniversalLanguageSpeakerComponent>(ent);
        if (ent.Comp.AddedAntagVision)
            RemComp<ShowAntagIconsComponent>(ent);
        if (ent.Comp.AddedUnholyReaction && !HasComp<Content.Shared.ADT.Vampire.Components.VampireComponent>(ent) &&
            TryComp<ReactiveComponent>(ent, out var reactive))
            reactive.ReactiveGroups?.Remove("Unholy");

        if (!HasComp<Content.Shared.ADT.Vampire.Components.VampireComponent>(ent) &&
            !HasComp<Content.Shared.Heretic.HereticComponent>(ent))
            RemComp<HolyAffectedComponent>(ent);

        foreach (var action in ent.Comp.Actions)
        {
            _actions.RemoveAction(ent.Owner, action);
            QueueDel(action);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTDevilEconomyComponent>();
        while (query.MoveNext(out var mind, out var economy))
        {
            if (economy.RebirthPending)
            {
                economy.RebirthPending = false;
                if (TryComp<MindComponent>(mind, out var rebirthMind) && rebirthMind.OwnedEntity is { } deceased)
                    BeginRebirth(deceased, economy);
            }

        }

        UpdateContracts(now);
        UpdateAbilities(now);
        UpdateBodyModifiers(now);
        UpdateRelationships(now);
    }

    private ADTDevilEconomyComponent? GetEconomy(EntityUid body)
    {
        return (HasComp<ADTDevilStatusComponent>(body) || HasComp<ADTDevilPhaseComponent>(body)) &&
            _minds.TryGetMind(body, out var mind, out var state) &&
            state.OwnedEntity == body && TryComp<ADTDevilEconomyComponent>(mind, out var economy)
            ? economy
            : null;
    }
}
