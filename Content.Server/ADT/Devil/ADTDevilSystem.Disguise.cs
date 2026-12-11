using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.ADT.Devil;
using Content.Shared.Body;
using Content.Shared.Clothing.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Ghost.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.PDA;
using Content.Server.PDA;
using Content.Shared.Preferences;
using Content.Shared.Roles.Jobs;
using Content.Shared.Storage;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Content.Shared.Inventory.VirtualItem;
using Robust.Shared.Player;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private SharedContainerSystem _devilContainers = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private HumanoidProfileSystem _profile = default!;
    [Dependency] private SharedIdCardSystem _cards = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedJobSystem _devilJobs = default!;
    [Dependency] private IComponentFactory _disguiseComponents = default!;
    [Dependency] private ItemSlotsSystem _disguiseSlots = default!;
    [Dependency] private PdaSystem _disguisePdas = default!;
    [Dependency] private SharedAppearanceSystem _disguiseAppearance = default!;
    [Dependency] private Content.Shared.Mobs.Systems.MobThresholdSystem _disguiseHealth = default!;

    private static readonly EntProtoId DevilIdCard = "ADTDevilImitationId";
    private static readonly EntProtoId DevilPda = "ADTDevilImitationPda";

    // NPC prototypes can run role, AI, equipment and spawn logic on initialization.
    // Retain the components used for their body, appearance and ordinary player controls.
    private static readonly HashSet<string> NpcDisguiseComponents = new(StringComparer.Ordinal)
    {
        "MetaData", "Transform", "ContainerManager", "Sprite", "Appearance", "GenericVisualizer", "SpriteMovement",
        "Clickable", "InteractionOutline", "StatusIcon", "Eye", "ContentEye", "CameraRecoil",
        "Input", "InputMover", "MobMover", "MovementSpeedModifier", "MobCollision", "Physics", "Fixtures",
        "GravityAffected", "Actions", "Alerts", "DoAfter", "Examiner", "MindContainer", "LagCompensation",
        "Inventory", "InventorySlots", "Hands", "HeldSpeedModifier", "CombatMode", "ComplexInteraction",
        "RequireProjectileTarget", "StandingState", "RotationVisuals", "FloatingVisuals", "Pullable", "Puller",
        "Climbing", "Cuffable", "Stripping", "Buckle", "Crawler", "VentCrawler", "Blindable", "StatusEffects",
        "StatusEffectsContainer",
        "StunVisuals", "Stamina", "MobState", "MobThresholds", "Damageable", "Injurable", "HealthExaminable",
        "DamageOverlay", "DamageStateVisuals", "Body", "InitialBody", "VisualBody", "Bloodstream",
        "AtmosExposed", "Barotrauma", "Temperature", "TemperatureDamage", "ThermalRegulator", "Respirator",
        "Metabolizer", "RespirationOrgan", "RadiationReceiver", "Flammable", "FireVisuals", "Reactive",
        "SolutionContainerManager", "Hunger", "Thirst", "Satiation", "SlowOnDamage", "GhostOnMove",
        "Speech", "Emoting", "Vocal", "BodyEmotes", "LanguageSpeaker", "Polymorphable", "IdExaminable",
        "HumanoidProfile", "Dna",
    };

    private void OnDisguise(Entity<ADTDevilStatusComponent> ent, ref ADTDevilDisguiseActionEvent args)
    {
        if (!TryComp<ActorComponent>(ent, out var actor) || GetEconomy(ent) is not { } economy ||
            economy.DisguiseReadyAt > _timing.CurTime || HasComp<ADTDevilPhaseComponent>(ent))
            return;

        var ui = new ADTDevilDisguiseEui(this, ent);
        _euis.OpenEui(ui, actor.PlayerSession);
        ui.StateDirty();
        args.Handled = true;
    }

    public DevilContractTarget[] GetDisguiseTargets(EntityUid author)
    {
        var candidates = new List<DevilContractTarget>();
        var query = EntityQueryEnumerator<MobStateComponent>();
        while (query.MoveNext(out var candidate, out _))
        {
            if (TryGetDisguiseForm(author, candidate, out _, out _))
                candidates.Add(new DevilContractTarget(GetNetEntity(candidate), Name(candidate), PreviewPrototype: MetaData(candidate).EntityPrototype?.ID));
        }

        return candidates.OrderBy(candidate => candidate.Name).ToArray();
    }

    private bool TryGetDisguiseForm(EntityUid devil, EntityUid target, out EntProtoId prototype,
        out HumanoidProfileComponent? appearance)
    {
        prototype = default;
        appearance = null;
        if (target == devil || TerminatingOrDeleted(target) || !OnSameGrid(devil, target) ||
            !HasComp<MobStateComponent>(target) || HasComp<GhostComponent>(target) ||
            HasComp<ADTDevilPhaseComponent>(target))
            return false;

        var hasMind = _minds.TryGetMind(target, out var targetMind, out var targetData);
        if (TryComp<HumanoidProfileComponent>(target, out var humanoid) &&
            _devilPrototypes.TryIndex(humanoid.Species, out var species))
        {
            if (hasMind && (targetData!.OwnedEntity != target || !_devilJobs.MindTryGetJob(targetMind, out _)))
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

    public bool TryDisguise(EntityUid ent, NetEntity networkTarget)
    {
        if (!TryGetEntity(networkTarget, out var target) ||
            !TryGetDisguiseForm(ent, target.Value, out var prototype, out var appearance) ||
            !_mobState.IsAlive(ent) || HasComp<ADTDevilPhaseComponent>(ent) ||
            !_minds.TryGetMind(ent, out var mind, out var mindData) ||
            GetEconomy(ent) is not { } economy || economy.DisguiseReadyAt > _timing.CurTime)
            return false;

        var coordinates = _transform.GetMoverCoordinates(ent);
        var disguise = SpawnDisguise(target.Value, prototype, appearance, coordinates);
        DropDevilEquipment(ent, coordinates);
        ClearDisguiseCopies(economy);
        CopyDisguiseClothing(target.Value, disguise, economy);
        if (TryComp<DamageableComponent>(ent, out var oldDamage))
        {
            var health = EnsureComp<DamageableComponent>(disguise);
            if (!HasComp<InjurableComponent>(disguise) && TryComp<InjurableComponent>(ent, out var oldInjurable))
                EntityManager.CopyComponent(ent, disguise, oldInjurable);
            _disguiseHealth.CopyHealthThresholds(ent, disguise);
            _damage.SetDamage((disguise, health), new DamageSpecifier(oldDamage.Damage));
        }

        economy.DisguiseStartedAt = _timing.CurTime;
        economy.DisguiseReadyAt = economy.DisguiseStartedAt + TimeSpan.FromMinutes(2);
        if (TryComp<ADTDevilSoulSoldComponent>(ent, out var sold))
        {
            MarkSoulSold(disguise, sold.Contract);
            if (TryComp<ADTDevilSoulComponent>(sold.Contract, out var sale))
            {
                if (sale.Body == ent)
                    sale.Body = disguise;
                if (sale.SellerEntity == ent)
                    sale.SellerEntity = disguise;
            }
        }

        _minds.TransferTo(mind, disguise, ghostCheckOverride: true, mind: mindData);
        PlayDevilCue(coordinates);
        QueueDel(ent);
        return true;
    }

    private EntityUid SpawnDisguise(EntityUid target, EntProtoId prototype, HumanoidProfileComponent? appearance,
        EntityCoordinates coordinates)
    {
        EntityUid disguise;
        var bodyPrototype = _devilPrototypes.Index(prototype);
        var roleBody = bodyPrototype.Components.ContainsKey("ADTShadowling") ||
            bodyPrototype.Components.ContainsKey("ADTAscendantShadowling") ||
            bodyPrototype.Components.ContainsKey("ADTLesserShadowling");
        if (appearance != null && !roleBody)
        {
            disguise = SpawnAtPosition(prototype, coordinates);
        }
        else
        {
            disguise = EntityManager.CreateEntityUninitialized(prototype, coordinates);
            foreach (var component in EntityManager.GetComponents(disguise).ToArray())
            {
                if (!NpcDisguiseComponents.Contains(_disguiseComponents.GetComponentName(component.GetType())))
                    EntityManager.RemoveComponent(disguise, component);
            }

            EntityManager.InitializeAndStartEntity(disguise);
            _minds.MakeSentient(disguise);
            EnsureComp<StatusIconComponent>(disguise);
        }

        if (appearance != null)
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(appearance.Species, appearance.Sex)
                .WithAge(appearance.Age).WithGender(appearance.Gender).WithVoice(appearance.Voice);
            _profile.ApplyProfileTo(disguise, profile);
        }

        if (HasComp<BodyComponent>(target) && HasComp<BodyComponent>(disguise))
            _visualBody.CopyAppearanceFrom(target, disguise);
        _meta.SetEntityName(disguise, Name(target));

        return disguise;
    }

    private void CopyDisguiseClothing(EntityUid source, EntityUid disguise, ADTDevilEconomyComponent economy)
    {
        if (!_inventory.TryGetSlots(source, out var slots))
            return;

        foreach (var slot in slots)
        {
            if (!_inventory.TryGetSlotEntity(source, slot.Name, out var original))
                continue;

            if ((slot.SlotFlags & SlotFlags.POCKET) != 0)
                continue;

            if (TryComp<PdaComponent>(original, out var pda))
            {
                CopyDisguisePda(original.Value, pda, disguise, slot.Name, economy);
                continue;
            }

            if (slot.Name == "id")
            {
                if (_cards.TryGetIdCard(original.Value, out var card))
                {
                    var copyId = CreateDisguiseId(card, disguise);
                    if (_inventory.TryEquip(disguise, copyId, "id", silent: true, force: true))
                        economy.DisguiseCopies.Add(copyId);
                    else
                        QueueDel(copyId);
                }
                continue;
            }

            if (!HasComp<ClothingComponent>(original) ||
                MetaData(original.Value).EntityPrototype is not { } prototype)
                continue;

            var copy = Spawn(prototype.ID, _transform.GetMoverCoordinates(disguise));
            if (TryComp<StorageComponent>(copy, out var storage))
            {
                foreach (var item in storage.Container.ContainedEntities.ToArray())
                    Del(item);
            }

            if (_inventory.TryEquip(disguise, copy, slot.Name, silent: true, force: true))
                economy.DisguiseCopies.Add(copy);
            else
                QueueDel(copy);
        }
    }

    private void CopyDisguisePda(EntityUid original, PdaComponent source, EntityUid disguise, string slot,
        ADTDevilEconomyComponent economy)
    {
        var copy = SpawnAtPosition(DevilPda, _transform.GetMoverCoordinates(disguise));
        if (!_inventory.TryEquip(disguise, copy, slot, silent: true, force: true))
        {
            QueueDel(copy);
            return;
        }

        EnsureComp<UnremoveableComponent>(copy);
        economy.DisguiseCopies.Add(copy);
        _meta.SetEntityName(copy, Name(original));
        _disguisePdas.SetOwner(copy, Comp<PdaComponent>(copy), disguise, source.OwnerName ?? Name(disguise));
        if (_disguiseAppearance.TryGetData<string>(original, PdaVisuals.PdaType, out var appearance))
            _disguiseAppearance.SetData(copy, PdaVisuals.PdaType, appearance);

        if (source.ContainedId is { } originalId && _cards.TryGetIdCard(originalId, out var id))
        {
            var copyId = CreateDisguiseId(id, disguise);
            if (_disguiseSlots.TryInsert(copy, PdaComponent.PdaIdSlotId, copyId, null))
                economy.DisguiseCopies.Add(copyId);
            else
                QueueDel(copyId);
        }

        _disguiseSlots.SetLock(copy, PdaComponent.PdaIdSlotId, true);
    }

    private EntityUid CreateDisguiseId(Entity<IdCardComponent> original, EntityUid disguise)
    {
        var copy = Spawn(DevilIdCard, _transform.GetMoverCoordinates(disguise));
        if (TryComp<IdCardComponent>(copy, out var id))
        {
            _cards.TryChangeFullName(copy, original.Comp.FullName, id);
            _cards.TryChangeJobTitle(copy, original.Comp.LocalizedJobTitle, id);
            id.JobIcon = original.Comp.JobIcon;
            Dirty(copy, id);
        }

        if (TryComp<AccessComponent>(original, out var access) && access.Enabled &&
            _access.TryGetTags(original, access) is { } tags)
            _access.TrySetTags(copy, tags);

        EnsureComp<UnremoveableComponent>(copy);
        return copy;
    }

    private void DropDevilEquipment(EntityUid body, EntityCoordinates coordinates)
    {
        foreach (var held in _hands.EnumerateHeld(body).ToArray())
        {
            if (HasComp<VirtualItemComponent>(held))
                continue;

            DropStoredItems(held, coordinates);
            if (!_hands.TryDrop(body, held, coordinates, checkActionBlocker: false, doDropInteraction: false) &&
                _devilContainers.TryGetContainingContainer(held, out var hand) && hand.Owner == body)
                _devilContainers.Remove(held, hand, force: true, destination: coordinates);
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
            else if (_devilContainers.TryGetContainingContainer(item.Value, out var container) && container.Owner == body)
                _devilContainers.Remove(item.Value, container, force: true, destination: coordinates);
        }
    }

    private void DropStoredItems(EntityUid item, EntityCoordinates coordinates, bool includeItemSlots = false,
        HashSet<EntityUid>? copies = null)
    {
        if (TryComp<StorageComponent>(item, out var storage))
            DropContents(storage.Container);

        if ((includeItemSlots || HasComp<ClothingComponent>(item)) && TryComp<ItemSlotsComponent>(item, out var slots))
        {
            foreach (var slot in slots.Slots.Values)
            {
                if (slot.ContainerSlot is { } container)
                    DropContents(container);
            }
        }

        void DropContents(BaseContainer container)
        {
            foreach (var content in container.ContainedEntities.ToArray())
            {
                if (TerminatingOrDeleted(content) || copies?.Contains(content) == true)
                    continue;

                DropStoredItems(content, coordinates, copies: copies);
                _devilContainers.Remove(content, container, force: true, destination: coordinates);
            }
        }
    }

    private void ClearDisguiseCopies(ADTDevilEconomyComponent economy)
    {
        var copies = economy.DisguiseCopies.ToHashSet();
        foreach (var copy in copies)
        {
            if (!TerminatingOrDeleted(copy))
                DropStoredItems(copy, _transform.GetMoverCoordinates(copy), includeItemSlots: true, copies: copies);
        }

        foreach (var copy in copies)
            QueueDel(copy);

        economy.DisguiseCopies.Clear();
    }
}
