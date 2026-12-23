//

using Content.Shared.Body;
using Content.Shared.Administration.Systems;
using Content.Shared.Roles.Components;
using Content.Server.Administration.Systems;
using Content.Server.Antag;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Dragon;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Hands.Components;
using Content.Server.Hands.Systems;
using Content.Server.Humanoid;
using Content.Server.Mind.Commands;
using Content.Server.Storage.EntitySystems;
using Content.Shared.Temperature.Components;
using Content.Shared.Body.Systems;
using Content.Shared.CombatMode;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Examine;
using Content.Shared.Ghost.Roles.Components;
using Content.Shared.Heretic;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Server.ADT.NPC;
using Content.Server.ADT.Heretic.Components;
using Content.Shared.NPC;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.AnimalHusbandry;
using Content.Shared.Nutrition.Components;
using Content.Shared.RatKing;
using Robust.Server.Audio;
using Content.Shared.ADT.Chaplain.Components;
using Content.Server.GameTicking.Rules;
using Content.Server.Heretic.Abilities;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Roles;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Body.Components;
using Content.Shared.Coordinates;
using Content.Shared.Gibbing;
using Content.Shared.Eye;
using Content.Shared.Roles;
using Content.Shared.Species.Components;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Heretic.EntitySystems;

public sealed class GhoulSystem : EntitySystem
{
    private static readonly ProtoId<HTNCompoundPrototype> Compound = "HereticSummonCompound";
    private static readonly EntProtoId<MindRoleComponent> GhoulRole = "MindRoleGhoul";
    private const float FollowRefreshInterval = 2f;

    private float _followRefresh;

    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private StorageSystem _storage = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private HereticSystem _heretic = default!;
    [Dependency] private HereticAbilitySystem _hereticAbility = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GhoulComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<GhoulComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<GhoulComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<GhoulComponent, MobStateChangedEvent>(OnMobStateChange);

        SubscribeLocalEvent<GhoulRoleComponent, GetBriefingEvent>(OnGetBriefing);

        SubscribeLocalEvent<GhoulWeaponComponent, ExaminedEvent>(OnWeaponExamine);

        SubscribeLocalEvent<HereticMinionComponent, AttackAttemptEvent>(OnTryAttack);
        SubscribeLocalEvent<HereticMinionComponent, TakeGhostRoleEvent>(OnTakeGhostRole);
        SubscribeLocalEvent<HereticMinionComponent, PlayerDetachedEvent>(OnMinionPlayerDetached);

        SubscribeLocalEvent<GhoulComponent, GetVisMaskEvent>(OnGhoulGetVis);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _followRefresh -= frameTime;

        if (_followRefresh > 0f)
            return;

        _followRefresh = FollowRefreshInterval;

        var query = EntityQueryEnumerator<HereticMinionComponent, HTNComponent, ActiveNPCComponent>();

        while (query.MoveNext(out var uid, out var minion, out var htn, out _))
        {
            if (minion.BoundHeretic is not { } heretic || TerminatingOrDeleted(heretic))
                continue;

            _npc.SetBlackboard(uid, NPCBlackboard.FollowTarget, heretic.ToCoordinates(), htn);
        }
    }

    private void OnGhoulGetVis(Entity<GhoulComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.HereticCarving;
    }

    private void OnGetBriefing(Entity<GhoulRoleComponent> ent, ref GetBriefingEvent args)
    {
        var uid = args.Mind.Comp.OwnedEntity;

        if (!TryComp(uid, out HereticMinionComponent? minion))
            return;

        var start = Loc.GetString("heretic-ghoul-briefing-start-noname");
        var master = minion.BoundHeretic;

        if (Exists(master))
        {
            start = Loc.GetString("heretic-ghoul-briefing-start",
                ("ent", Identity.Entity(master.Value, EntityManager)));
        }

        args.Append(start);
        args.Append(Loc.GetString("heretic-ghoul-briefing-end"));
    }

    private void OnWeaponExamine(Entity<GhoulWeaponComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.ExamineMessage));
    }

    public void SetBoundHeretic(Entity<HereticMinionComponent?> ent, EntityUid heretic, bool dirty = true)
    {
        if (!_heretic.TryGetHereticComponent(heretic, out var hereticComp, out var mind))
            return;

        hereticComp.Minions.Add(ent);
        Dirty(mind, hereticComp);

        if (!Resolve(ent, ref ent.Comp, false))
            ent.Comp = AddComp<HereticMinionComponent>(ent);

        ent.Comp.BoundHeretic = heretic;
        _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, heretic.ToCoordinates());

        if (dirty)
            Dirty(ent);
    }

    public void GhoulifyEntity(Entity<GhoulComponent> ent)
    {
        RemComp<RespiratorComponent>(ent);
        RemComp<BarotraumaComponent>(ent);
        RemComp<SatiationComponent>(ent);
        RemComp<ReproductiveComponent>(ent);
        RemComp<ReproductivePartnerComponent>(ent);
        RemComp<TemperatureComponent>(ent);
        RemComp<PacifiedComponent>(ent);
        RemComp<RatKingComponent>(ent);
        RemComp<DragonComponent>(ent);
        RemComp<CursedHeartComponent>(ent);
        EnsureComp<CombatModeComponent>(ent);

        _hereticAbility.AddMansusLink(ent);

        if (TryComp(ent.Owner, out HereticMinionComponent? minion) && minion.BoundHeretic is { } heretic)
            SetBoundHeretic((ent.Owner, minion), heretic, false);

        _faction.ClearFactions(ent.Owner);
        _faction.AddFaction(ent.Owner, HereticSystem.HereticFactionId);

        var hasMind = _mind.TryGetMind(ent, out var mindId, out var mind);
        if (hasMind)
        {
            _mind.UnVisit(mindId, mind);
            if (!_role.MindHasRole<GhoulRoleComponent>(mindId))
            {
                SendBriefing(ent.Owner);
                _role.MindAddRole(mindId, GhoulRole, mind);
            }
        }

        if (!HasComp<ActorComponent>(ent))
        {
            var htn = EnsureComp<HTNComponent>(ent);
            htn.RootTask = new HTNCompoundTask { Task = Compound };
            _htn.Replan(htn);

            EnsureComp<ADTNpcGearComponent>(ent);
            EnsureComp<ADTNpcCombatMemoryComponent>(ent);

            if (TryComp<HereticMinionComponent>(ent.Owner, out var minionComp) &&
                minionComp.BoundHeretic is { } boundHeretic)
                _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, boundHeretic.ToCoordinates(), htn);

            _npc.WakeNPC(ent, htn);
        }

        // ADT: no gray-skin recolor, appearance uses HumanoidProfile now

        _rejuvenate.PerformRejuvenate(ent);
        if (TryComp<MobThresholdsComponent>(ent, out var th))
        {
            _threshold.SetMobStateThreshold(ent, ent.Comp.TotalHealth, MobState.Dead, th);
            _threshold.SetMobStateThreshold(ent, ent.Comp.TotalHealth * 0.99f, MobState.Critical, th);
            _threshold.SetMobStateThreshold(ent, ent.Comp.TotalHealth * 0.98f, MobState.SoftCritical, th);
        }

        _mind.MakeSentient(ent);

        if (!hasMind)
        {
            var ghostRole = EnsureComp<GhostRoleComponent>(ent);
            ghostRole.RoleName = Loc.GetString(ent.Comp.GhostRoleName);
            ghostRole.RoleDescription = Loc.GetString(ent.Comp.GhostRoleDesc);
            ghostRole.RoleRules = Loc.GetString(ent.Comp.GhostRoleRules);
            ghostRole.MindRoles = [GhoulRole];
        }

        if (!HasComp<GhostRoleMobSpawnerComponent>(ent) && !HasComp<ActorComponent>(ent))
            EnsureComp<GhostTakeoverAvailableComponent>(ent);

        if (TryComp(ent, out FleshMimickedComponent? mimicked))
        {
            foreach (var mimic in mimicked.FleshMimics)
            {
                if (!Exists(mimic))
                    continue;

                _faction.DeAggroEntity(mimic, ent);
            }

            RemCompDeferred(ent, mimicked);
        }

        if (!ent.Comp.GiveBlade || !TryComp(ent, out HandsComponent? hands))
            return;

        var blade = Spawn(ent.Comp.BladeProto, Transform(ent).Coordinates);
        EnsureComp<GhoulWeaponComponent>(blade);
        ent.Comp.BoundWeapon = blade;

        if (!_hands.TryPickup(ent, blade, animate: false, handsComp: hands) &&
            _inventory.TryGetSlotEntity(ent, "back", out var slotEnt) &&
            _storage.CanInsert(slotEnt.Value, blade, out _))
            _storage.Insert(slotEnt.Value, blade, out _, out _, playSound: false);
    }

    private void SendBriefing(Entity<HereticMinionComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var brief = Loc.GetString("heretic-ghoul-greeting-noname");
        var master = ent.Comp.BoundHeretic;

        if (Exists(master))
            brief = Loc.GetString("heretic-ghoul-greeting", ("ent", Identity.Entity(master.Value, EntityManager)));

        var sound = new SoundPathSpecifier("/Audio/ADT/Heretic/Ambience/Antag/Heretic/heretic_gain.ogg");
        _antag.SendBriefing(ent, brief, Color.MediumPurple, sound);
    }

    private void OnStartup(Entity<GhoulComponent> ent, ref ComponentStartup args)
    {
        GhoulifyEntity(ent);
        // ADT: holy damage multiplier instead of Goob's WeakToHolyComponent
        EnsureComp<HolyDamageMultiplierComponent>(ent);
    }

    private void OnShutdown(Entity<GhoulComponent> ent, ref ComponentShutdown args)
    {
        DeleteMimicGear(ent);

        if (ent.Comp.BoundWeapon == null || TerminatingOrDeleted(ent.Comp.BoundWeapon.Value))
            return;

        _audio.PlayPvs(ent.Comp.BladeDeleteSound, Transform(ent.Comp.BoundWeapon.Value).Coordinates);
        QueueDel(ent.Comp.BoundWeapon.Value);
    }

    private void OnTakeGhostRole(Entity<HereticMinionComponent> ent, ref TakeGhostRoleEvent args)
    {
        SendBriefing(ent.AsNullable());
    }

    private void OnMinionPlayerDetached(Entity<HereticMinionComponent> ent, ref PlayerDetachedEvent args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<HTNComponent>(ent, out var htn))
            return;

        if (TryComp<MobStateComponent>(ent, out var mobState) && mobState.CurrentState != MobState.Alive)
            return;

        _npc.WakeNPC(ent, htn);
    }

    private void OnTryAttack(Entity<HereticMinionComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Target == null)
            return;

        if (args.Target == ent.Comp.BoundHeretic || HasComp<ShadowCloakEntityComponent>(args.Target.Value) &&
            Transform(args.Target.Value).ParentUid == ent.Comp.BoundHeretic)
            args.Cancel();
    }

    private void OnExamine(Entity<GhoulComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.ExamineMessage == null)
            return;

        args.PushMarkup(Loc.GetString(ent.Comp.ExamineMessage));
    }

    private void OnMobStateChange(Entity<GhoulComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (HasComp<ADTGhoulRevertComponent>(ent))
            return;

        if (ent.Comp.SpawnOnDeathPrototype != null)
            Spawn(ent.Comp.SpawnOnDeathPrototype.Value, Transform(ent).Coordinates);

        DeleteMimicGear(ent);

        // ADT: no shitmed BodySystem, gib via GibbingSystem
        _gibbing.Gib(ent, dropGiblets: ent.Comp.DropOrgansOnDeath);
    }

    private void DeleteMimicGear(EntityUid mimic)
    {
        if (!TryComp(mimic, out FleshMimicGearComponent? gear))
            return;

        foreach (var item in gear.Gear)
        {
            if (!TerminatingOrDeleted(item))
                QueueDel(item);
        }

        gear.Gear.Clear();
    }
}
