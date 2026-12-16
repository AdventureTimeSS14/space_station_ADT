using System.Linq;
using Content.Server.Heretic.Abilities;
using Content.Server.Roles;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Heretic;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Content.Shared.StatusEffectNew;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

// Временное решение
// В случае добавления хирургии break glass
// (revert https://github.com/AdventureTimeSS14/space_station_ADT/pull/3815)

namespace Content.Server.Heretic.EntitySystems;

public sealed partial class GhoulRevertSystem : EntitySystem
{
    private static readonly ProtoId<ReagentPrototype> HolyWater = "Holywater";
    private const int HolyWaterCost = 5;

    private static readonly EntProtoId Muted = "StatusEffectMuted";
    private static readonly SoundSpecifier RevertSound = new SoundPathSpecifier("/Audio/Effects/holy.ogg");

    private static readonly Type[] Overwritten = [typeof(NpcFactionMemberComponent), typeof(MobThresholdsComponent)];

    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private HereticSystem _heretic = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private AudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GhoulComponent, ComponentInit>(OnGhoulInit);
        SubscribeLocalEvent<ADTGhoulRevertComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
    }

    private void OnGhoulInit(Entity<GhoulComponent> ent, ref ComponentInit args)
    {
        if (!_mind.TryGetMind(ent.Owner, out _, out _))
            return;

        EnsureComp<ADTGhoulRevertComponent>(ent);
        RemComp<PerishableComponent>(ent);
        RemComp<RottingComponent>(ent);
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (!_heretic.TryGetHereticComponent(args.Target, out var heretic, out _))
            return;

        foreach (var minion in heretic.Minions.ToArray())
        {
            if (TryComp<ADTGhoulRevertComponent>(minion, out var revert))
                Revert((minion, revert));
        }
    }

    private void OnInteractUsing(Entity<ADTGhoulRevertComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_mobState.IsDead(ent))
            return;

        if (!_solution.TryGetDrainableSolution(args.Used, out var soln, out var solution)
            || solution.GetTotalPrototypeQuantity(HolyWater) < HolyWaterCost)
            return;

        _solution.RemoveReagent(soln.Value, HolyWater, HolyWaterCost);
        Revert(ent);

        _popup.PopupEntity(Loc.GetString("adt-ghoul-revert-holy-water"), ent, args.User);
        args.Handled = true;
    }

    public void Revert(Entity<ADTGhoulRevertComponent> ent)
    {
        var uid = ent.Owner;

        if (MetaData(uid).EntityPrototype is { } proto)
        {
            EntityManager.AddComponents(uid, proto, removeExisting: false);

            foreach (var type in Overwritten)
            {
                var name = Factory.GetComponentName(type);
                if (proto.Components.TryGetValue(name, out var entry))
                    EntityManager.AddComponents(uid, new ComponentRegistry { [name] = entry });
            }
        }

        if (TryComp<ActiveRadioComponent>(uid, out var radio))
            radio.Channels.Remove(HereticAbilitySystem.MansusLinkChannel);
        if (TryComp<IntrinsicRadioTransmitterComponent>(uid, out var transmitter))
            transmitter.Channels.Remove(HereticAbilitySystem.MansusLinkChannel);

        RemComp<HolyDamageMultiplierComponent>(uid);
        RemComp<HereticBladeUserBonusDamageComponent>(uid);
        _statusEffects.TryRemoveStatusEffect(uid, Muted);

        if (TryComp<HereticMinionComponent>(uid, out var minion))
        {
            if (minion.BoundHeretic is { } master
                && _heretic.TryGetHereticComponent(master, out var heretic, out var mind))
            {
                heretic.Minions.Remove(uid);
                Dirty(mind, heretic);
            }

            RemComp<HereticMinionComponent>(uid);
        }

        if (_mind.TryGetMind(uid, out var mindId, out _))
            _role.MindRemoveRole<GhoulRoleComponent>(mindId);

        _audio.PlayPvs(RevertSound, uid);

        RemComp<GhoulComponent>(uid);
        RemComp<ADTGhoulRevertComponent>(uid);
    }
}
