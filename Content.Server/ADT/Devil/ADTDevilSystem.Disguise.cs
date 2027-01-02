using System.Linq;
using Content.Server.PDA;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Devil;
using Content.Shared.Body;
using Content.Shared.Clothing.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Components;
using Content.Shared.PDA;
using Content.Shared.Preferences;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private IComponentFactory _componentFactory = default!;
    [Dependency] private HumanoidProfileSystem _profile = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PdaSystem _pda = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedIdCardSystem _idCards = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    private static readonly HashSet<string> DisguiseComponents = new(StringComparer.Ordinal)
    {
        "MetaData", "Transform", "ContainerManager", "Sprite", "Appearance", "GenericVisualizer", "SpriteMovement",
        "Clickable", "InteractionOutline", "StatusIcon", "Eye", "ContentEye", "CameraRecoil",
        "Input", "InputMover", "MobMover", "MovementSpeedModifier", "MobCollision", "Physics", "Fixtures",
        "GravityAffected", "Actions", "Alerts", "DoAfter", "Examiner", "MindContainer", "LagCompensation",
        "Inventory", "InventorySlots", "Hands", "HeldSpeedModifier", "CombatMode", "ComplexInteraction",
        "RequireProjectileTarget", "StandingState", "RotationVisuals", "FloatingVisuals", "Pullable", "Puller",
        "Climbing", "Cuffable", "Stripping", "Buckle", "Crawler", "VentCrawler", "Blindable", "StatusEffects",
        "StatusEffectsContainer", "StunVisuals", "Stamina", "MobState", "MobThresholds", "Damageable", "Injurable",
        "HealthExaminable", "DamageOverlay", "DamageStateVisuals", "Body", "InitialBody", "VisualBody", "Bloodstream",
        "AtmosExposed", "Barotrauma", "Temperature", "TemperatureDamage", "ThermalRegulator", "Respirator",
        "Metabolizer", "RespirationOrgan", "RadiationReceiver", "Flammable", "FireVisuals", "Reactive",
        "SolutionContainerManager", "Hunger", "Thirst", "Satiation", "SlowOnDamage", "GhostOnMove",
        "Speech", "Emoting", "Vocal", "BodyEmotes", "LanguageSpeaker", "Polymorphable", "IdExaminable",
        "HumanoidProfile", "Dna",
    };

    private static readonly HashSet<string> RoleBodyComponents = new(StringComparer.Ordinal)
    {
        "ADTShadowling",
        "ADTAscendantShadowling",
        "ADTLesserShadowling",
    };

    private void InitializeDisguise()
    {
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilDisguiseActionEvent>(OnDisguise);
    }

    private void OnDisguise(Entity<ADTDevilStatusComponent> ent, ref ADTDevilDisguiseActionEvent args)
    {
        if (args.Handled
            || !TryComp<ActorComponent>(ent, out var actor)
            || GetEconomy(ent) is not { } economy
            || economy.DisguiseReadyAt > _timing.CurTime)
        {
            return;
        }

        var ui = new ADTDevilDisguiseEui(this, ent);
        _euis.OpenEui(ui, actor.PlayerSession);
        ui.StateDirty();
        args.Handled = true;
    }

    public DevilContractTarget[] GetDisguiseTargets(EntityUid devil)
    {
        var candidates = new List<DevilContractTarget>();
        var query = EntityQueryEnumerator<MobStateComponent>();
        while (query.MoveNext(out var candidate, out _))
        {
            if (TryGetDisguiseForm(devil, candidate, out _, out _))
                candidates.Add(new DevilContractTarget(GetNetEntity(candidate), Name(candidate), PreviewPrototype: MetaData(candidate).EntityPrototype?.ID));
        }

        return candidates.OrderBy(candidate => candidate.Name).ToArray();
    }

    private bool TryGetDisguiseForm(EntityUid devil, EntityUid target, out EntProtoId prototype, out HumanoidProfileComponent? appearance)
    {
        prototype = default;
        appearance = null;

        if (target == devil
            || TerminatingOrDeleted(target)
            || !OnSameGrid(devil, target)
            || !HasComp<MobStateComponent>(target)
            || HasComp<GhostComponent>(target)
            || HasComp<ADTDevilPhaseComponent>(target))
        {
            return false;
        }

        var hasMind = _minds.TryGetMind(target, out var targetMind, out var targetData);
        if (TryComp<HumanoidProfileComponent>(target, out var humanoid) && _prototypes.TryIndex(humanoid.Species, out var species))
        {
            if (hasMind && (targetData!.OwnedEntity != target || !_jobs.MindTryGetJob(targetMind, out _)))
                return false;

            prototype = species.Prototype;
            appearance = humanoid;
            return true;
        }

        if (hasMind || !HasComp<PhysicsComponent>(target) || MetaData(target).EntityPrototype is not { } mob)
            return false;

        prototype = mob.ID;
        return true;
    }

    public bool TryDisguise(EntityUid devil, NetEntity netTarget)
    {
        if (!TryGetEntity(netTarget, out var target)
            || !TryGetDisguiseForm(devil, target.Value, out var prototype, out var appearance)
            || !_mobState.IsAlive(devil)
            || HasComp<ADTDevilPhaseComponent>(devil)
            || !_minds.TryGetMind(devil, out var mind, out var mindData)
            || !TryGetDevil(devil, out var economy, out var role)
            || economy.DisguiseReadyAt > _timing.CurTime)
        {
            return false;
        }

        var coordinates = _transform.GetMoverCoordinates(devil);
        var disguise = SpawnDisguise(target.Value, prototype, appearance, coordinates);
        DropEquipment(devil, coordinates);
        ClearDisguiseCopies(economy);
        CopyDisguiseClothing(target.Value, disguise, economy, role);

        if (TryComp<DamageableComponent>(devil, out var oldDamage))
        {
            var health = EnsureComp<DamageableComponent>(disguise);
            if (!HasComp<InjurableComponent>(disguise) && TryComp<InjurableComponent>(devil, out var oldInjurable))
                CopyComp(devil, disguise, oldInjurable);

            CopyThresholds(devil, disguise);
            _damage.SetDamage((disguise, health), new DamageSpecifier(oldDamage.Damage));
        }

        economy.DisguiseStartedAt = _timing.CurTime;
        economy.DisguiseReadyAt = economy.DisguiseStartedAt + role.DisguiseCooldown;

        if (TryComp<ADTDevilSoulSoldComponent>(devil, out var sold))
        {
            MarkSoulSold(disguise, sold.Contract);

            if (TryComp<ADTDevilSoulComponent>(sold.Contract, out var sale))
            {
                if (sale.Body == devil)
                    sale.Body = disguise;

                if (sale.SellerEntity == devil)
                    sale.SellerEntity = disguise;
            }
        }

        _minds.TransferTo(mind, disguise, ghostCheckOverride: true, mind: mindData);
        PlayCue(coordinates, role);
        QueueDel(devil);
        return true;
    }

    private void CopyThresholds(EntityUid source, EntityUid destination)
    {
        if (!TryComp<MobThresholdsComponent>(source, out var original))
            return;

        var thresholds = original.Thresholds;
        var copy = EnsureComp<MobThresholdsComponent>(destination);
        foreach (var (damage, state) in thresholds.ToArray())
        {
            _thresholds.SetMobStateThreshold(destination, damage, state, copy);
        }
    }

    private EntityUid SpawnDisguise(EntityUid target, EntProtoId prototype, HumanoidProfileComponent? appearance, EntityCoordinates coordinates)
    {
        EntityUid disguise;
        var bodyPrototype = _prototypes.Index(prototype);
        var roleBody = bodyPrototype.Components.Keys.Any(RoleBodyComponents.Contains);

        if (appearance != null && !roleBody)
        {
            disguise = SpawnAtPosition(prototype, coordinates);
        }
        else
        {
            disguise = EntityManager.CreateEntityUninitialized(prototype, coordinates);
            foreach (var component in AllComps(disguise).ToArray())
            {
                if (!DisguiseComponents.Contains(_componentFactory.GetComponentName(component.GetType())))
                    RemComp(disguise, component);
            }

            EntityManager.InitializeAndStartEntity(disguise);
            _minds.MakeSentient(disguise);
            EnsureComp<StatusIconComponent>(disguise);
        }

        if (appearance != null)
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(appearance.Species, appearance.Sex)
                .WithAge(appearance.Age)
                .WithGender(appearance.Gender)
                .WithVoice(appearance.Voice);
            _profile.ApplyProfileTo(disguise, profile);
        }

        if (HasComp<BodyComponent>(target) && HasComp<BodyComponent>(disguise))
            _visualBody.CopyAppearanceFrom(target, disguise);

        _meta.SetEntityName(disguise, Name(target));
        return disguise;
    }

    private void CopyDisguiseClothing(EntityUid source, EntityUid disguise, ADTDevilEconomyComponent economy, ADTDevilRoleComponent role)
    {
        if (!_inventory.TryGetSlots(source, out var slots))
            return;

        foreach (var slot in slots)
        {
            if ((slot.SlotFlags & SlotFlags.POCKET) != 0 || !_inventory.TryGetSlotEntity(source, slot.Name, out var original))
                continue;

            if (TryComp<PdaComponent>(original, out var pda))
            {
                CopyDisguisePda(original.Value, pda, disguise, slot.Name, economy, role);
                continue;
            }

            if (slot.Name == "id")
            {
                if (_idCards.TryGetIdCard(original.Value, out var card))
                    EquipCopy(disguise, CreateDisguiseId(card, disguise, role), slot.Name, economy);

                continue;
            }

            if (!HasComp<ClothingComponent>(original) || MetaData(original.Value).EntityPrototype is not { } prototype)
                continue;

            var copy = SpawnAtPosition(prototype.ID, _transform.GetMoverCoordinates(disguise));
            if (TryComp<StorageComponent>(copy, out var storage))
            {
                foreach (var item in storage.Container.ContainedEntities.ToArray())
                {
                    Del(item);
                }
            }

            EquipCopy(disguise, copy, slot.Name, economy);
        }
    }

    private bool EquipCopy(EntityUid disguise, EntityUid copy, string slot, ADTDevilEconomyComponent economy)
    {
        if (!_inventory.TryEquip(disguise, copy, slot, silent: true, force: true))
        {
            QueueDel(copy);
            return false;
        }

        economy.DisguiseCopies.Add(copy);
        return true;
    }

    private void CopyDisguisePda(EntityUid original, PdaComponent source, EntityUid disguise, string slot, ADTDevilEconomyComponent economy, ADTDevilRoleComponent role)
    {
        var copy = SpawnAtPosition(role.DisguisePda, _transform.GetMoverCoordinates(disguise));
        if (!EquipCopy(disguise, copy, slot, economy))
            return;

        EnsureComp<UnremoveableComponent>(copy);
        _meta.SetEntityName(copy, Name(original));
        _pda.SetOwner(copy, Comp<PdaComponent>(copy), disguise, source.OwnerName ?? Name(disguise));

        if (_appearance.TryGetData<string>(original, PdaVisuals.PdaType, out var pdaType))
            _appearance.SetData(copy, PdaVisuals.PdaType, pdaType);

        if (source.ContainedId is { } originalId && _idCards.TryGetIdCard(originalId, out var id))
        {
            var copyId = CreateDisguiseId(id, disguise, role);
            if (_itemSlots.TryInsert(copy, PdaComponent.PdaIdSlotId, copyId, null))
                economy.DisguiseCopies.Add(copyId);
            else
                QueueDel(copyId);
        }

        _itemSlots.SetLock(copy, PdaComponent.PdaIdSlotId, true);
    }

    private EntityUid CreateDisguiseId(Entity<IdCardComponent> original, EntityUid disguise, ADTDevilRoleComponent role)
    {
        var copy = SpawnAtPosition(role.DisguiseIdCard, _transform.GetMoverCoordinates(disguise));
        if (TryComp<IdCardComponent>(copy, out var id))
        {
            _idCards.TryChangeFullName(copy, original.Comp.FullName, id);
            _idCards.TryChangeJobTitle(copy, original.Comp.LocalizedJobTitle, id);
            id.JobIcon = original.Comp.JobIcon;
            Dirty(copy, id);
        }

        if (TryComp<AccessComponent>(original, out var access) && access.Enabled && _access.TryGetTags(original, access) is { } tags)
            _access.TrySetTags(copy, tags);

        EnsureComp<UnremoveableComponent>(copy);
        return copy;
    }

    private void DropEquipment(EntityUid body, EntityCoordinates coordinates)
    {
        foreach (var held in _hands.EnumerateHeld(body).ToArray())
        {
            if (HasComp<VirtualItemComponent>(held))
                continue;

            DropStoredItems(held, coordinates);

            if (!_hands.TryDrop(body, held, coordinates, checkActionBlocker: false, doDropInteraction: false)
                && _containers.TryGetContainingContainer(held, out var hand)
                && hand.Owner == body)
            {
                _containers.Remove(held, hand, force: true, destination: coordinates);
            }
        }

        if (!_inventory.TryGetSlots(body, out var slots))
            return;

        foreach (var slot in slots)
        {
            if (!_inventory.TryGetSlotEntity(body, slot.Name, out var item))
                continue;

            DropStoredItems(item.Value, coordinates);

            if (_inventory.TryUnequip(body, slot.Name, silent: true, force: true))
                _transform.SetCoordinates(item.Value, coordinates);
            else if (_containers.TryGetContainingContainer(item.Value, out var container) && container.Owner == body)
                _containers.Remove(item.Value, container, force: true, destination: coordinates);
        }
    }

    private void DropStoredItems(EntityUid item, EntityCoordinates coordinates, bool includeItemSlots = false, HashSet<EntityUid>? copies = null)
    {
        if (TryComp<StorageComponent>(item, out var storage))
            DropContents(storage.Container, coordinates, copies);

        if ((!includeItemSlots && !HasComp<ClothingComponent>(item)) || !TryComp<ItemSlotsComponent>(item, out var slots))
            return;

        foreach (var slot in slots.Slots.Values)
        {
            if (slot.ContainerSlot is { } container)
                DropContents(container, coordinates, copies);
        }
    }

    private void DropContents(BaseContainer container, EntityCoordinates coordinates, HashSet<EntityUid>? copies)
    {
        foreach (var content in container.ContainedEntities.ToArray())
        {
            if (TerminatingOrDeleted(content) || copies?.Contains(content) == true)
                continue;

            DropStoredItems(content, coordinates, copies: copies);
            _containers.Remove(content, container, force: true, destination: coordinates);
        }
    }

    private void ClearDisguiseCopies(ADTDevilEconomyComponent economy)
    {
        var copies = economy.DisguiseCopies.ToHashSet();
        foreach (var copy in copies)
        {
            if (!TerminatingOrDeleted(copy))
                DropStoredItems(copy, _transform.GetMoverCoordinates(copy), true, copies);
        }

        foreach (var copy in copies)
        {
            QueueDel(copy);
        }

        economy.DisguiseCopies.Clear();
    }
}
