using Content.Shared.ADT.Body.Legs;
using Content.Shared.ADT.Body.Limbs;
using Content.Shared.ADT.Body.Prosthesis;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Storage.Components;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Body.Necrosis;

public sealed class ADTLimbNecrosisSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private LimbLossSystem _limbLoss = default!;
    [Dependency] private LegMobilitySystem _legMobility = default!;
    [Dependency] private RoboticPartSystem _roboticPart = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private const float FreezerRange = 0.5f;

    private readonly HashSet<Entity<AntiRottingContainerComponent>> _freezers = new();

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        var after = new[] { typeof(HandOrganSystem), typeof(LegMobilitySystem), typeof(LimbLossSystem) };
        SubscribeLocalEvent<ADTLimbNecrosisComponent, OrganGotInsertedEvent>(OnInserted, after: after);
        SubscribeLocalEvent<ADTLimbNecrosisComponent, OrganGotRemovedEvent>(OnRemoved, after: after);
        SubscribeLocalEvent<ADTLimbNecrosisComponent, RejuvenateEvent>(OnLimbRejuvenate);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient || _timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var query = EntityQueryEnumerator<ADTLimbNecrosisComponent, OrganComponent>();
        while (query.MoveNext(out var uid, out var necrosis, out var organ))
        {
            if (necrosis.Dead || !CanRot(uid, organ))
                continue;

            necrosis.Germs += 1f;

            if (necrosis.Germs >= necrosis.LevelOne)
                necrosis.Germs += _random.Next(necrosis.ExtraGrowthMin, necrosis.ExtraGrowthMax + 1);

            if (necrosis.Germs >= necrosis.LevelTwo)
                necrosis.Germs += _random.Next(necrosis.ExtraGrowthMin, necrosis.ExtraGrowthMax + 1);

            if (necrosis.Germs >= necrosis.LevelThree)
                Necrotize((uid, necrosis));
        }
    }

    private bool CanRot(EntityUid uid, OrganComponent organ)
    {
        if (organ.Body is { } body && !HasComp<ADTDetachedLimbComponent>(body))
            return false;

        return !_roboticPart.IsRobotic(uid) && !IsPreserved(uid);
    }

    private bool IsPreserved(EntityUid uid)
    {
        var current = uid;
        while (_container.TryGetContainingContainer(current, out var container))
        {
            if (HasComp<AntiRottingContainerComponent>(container.Owner))
                return true;

            current = container.Owner;
        }

        _freezers.Clear();
        _lookup.GetEntitiesInRange(Transform(current).Coordinates, FreezerRange, _freezers);
        foreach (var freezer in _freezers)
        {
            if (TryComp<EntityStorageComponent>(freezer, out var storage) && storage.Open)
                return true;
        }

        return false;
    }

    public bool IsDead(EntityUid organ)
    {
        return TryComp<ADTLimbNecrosisComponent>(organ, out var necrosis) && necrosis.Dead;
    }

    public bool IsDead(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        foreach (var organ in _body.EnumerateOrgans<ADTLimbNecrosisComponent>(body))
        {
            if (organ.Comp1.Category == category && organ.Comp2.Dead)
                return true;
        }

        return false;
    }

    public void Necrotize(Entity<ADTLimbNecrosisComponent> ent)
    {
        if (ent.Comp.Dead)
            return;

        ent.Comp.Dead = true;
        ent.Comp.Germs = ent.Comp.LevelThree;
        Dirty(ent);

        if (TryComp<VisualOrganComponent>(ent, out var visual))
        {
            var skin = visual.Profile.SkinColor;
            ent.Comp.OriginalSkin = skin;
            SetSkin(ent, Tint(skin, ent.Comp.DeadTint));
        }

        if (CompOrNull<OrganComponent>(ent)?.Body is { } body)
            RefreshDisabled(body);
    }

    public bool Revive(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        foreach (var organ in _body.EnumerateOrgans<ADTLimbNecrosisComponent>(body))
        {
            if (organ.Comp1.Category != category || !organ.Comp2.Dead)
                continue;

            Revive((organ.Owner, organ.Comp2));
            return true;
        }

        return false;
    }

    public void Revive(Entity<ADTLimbNecrosisComponent> ent)
    {
        if (!ent.Comp.Dead)
            return;

        ent.Comp.Dead = false;
        ent.Comp.Germs = 0f;
        Dirty(ent);

        if (ent.Comp.OriginalSkin is { } skin)
            SetSkin(ent, skin);

        ent.Comp.OriginalSkin = null;

        if (CompOrNull<OrganComponent>(ent)?.Body is { } body)
            RefreshDisabled(body);
    }

    private void SetSkin(EntityUid organ, Color skin)
    {
        if (!TryComp<VisualOrganComponent>(organ, out var visual)
            || !TryComp<OrganComponent>(organ, out var organComp)
            || organComp.Body is not { } body
            || organComp.Category is not { } category)
            return;

        var profile = visual.Profile with { SkinColor = skin };
        _visualBody.ApplyProfiles(body, new Dictionary<ProtoId<OrganCategoryPrototype>, OrganProfileData> { [category] = profile });
    }

    private void OnLimbRejuvenate(Entity<ADTLimbNecrosisComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.Germs = 0f;
        Revive(ent);
    }

    public void ReviveAll(EntityUid body)
    {
        foreach (var organ in _body.EnumerateOrgans<ADTLimbNecrosisComponent>(body))
        {
            organ.Comp2.Germs = 0f;
            Revive((organ.Owner, organ.Comp2));
        }

        RefreshDisabled(body);
    }

    private void OnInserted(Entity<ADTLimbNecrosisComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (_net.IsClient || _timing.ApplyingState || HasComp<ADTDetachedLimbComponent>(args.Target))
            return;

        if (MetaData(args.Target).EntityLifeStage < EntityLifeStage.MapInitialized)
            return;

        RefreshDisabled(args.Target);

        if (ent.Comp.Dead)
            _popup.PopupEntity(Loc.GetString("adt-limb-necrosis-attached", ("limb", ent.Owner)), args.Target, args.Target, PopupType.MediumCaution);
    }

    private void OnRemoved(Entity<ADTLimbNecrosisComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (_net.IsClient || _timing.ApplyingState || LifeStage(args.Target) >= EntityLifeStage.Terminating)
            return;

        if (HasComp<ADTDetachedLimbComponent>(args.Target))
            return;

        RefreshDisabled(args.Target);
    }

    public void RefreshDisabled(EntityUid body)
    {
        if (!HasComp<HumanoidProfileComponent>(body))
            return;

        var dead = LimbParts.None;
        var present = LimbParts.None;
        foreach (var organ in _body.EnumerateOrgans<LimbOrganComponent>(body))
        {
            var part = organ.Comp2.Part;
            present |= part;

            if (IsDead(organ.Owner))
                dead |= part;
        }

        if ((dead & LimbParts.ArmLeft) != 0)
            dead |= LimbParts.HandLeft;

        if ((dead & LimbParts.ArmRight) != 0)
            dead |= LimbParts.HandRight;

        if ((dead & LimbParts.LegLeft) != 0)
            dead |= LimbParts.FootLeft;

        if ((dead & LimbParts.LegRight) != 0)
            dead |= LimbParts.FootRight;

        dead &= present;

        var previous = CompOrNull<LimbLossComponent>(body)?.Disabled ?? LimbParts.None;
        if (previous == dead)
            return;

        _limbLoss.SetDisabled(body, dead);
        _legMobility.SetDisabled(body, ToLegParts(dead));
        RefreshHands(body, dead);
    }

    private void RefreshHands(EntityUid body, LimbParts disabled)
    {
        foreach (var organ in _body.EnumerateOrgans<HandOrganComponent>(body))
        {
            if (!TryComp<LimbOrganComponent>(organ, out var limb))
                continue;

            var handId = organ.Comp2.HandID;
            if ((disabled & limb.Part) != 0)
            {
                _hands.RemoveHand(body, handId);
                continue;
            }

            var data = organ.Comp2.Data;
            _hands.AddHand(body, handId, data);
        }
    }

    private static Color Tint(Color skin, Color tint)
    {
        return new Color(skin.R * tint.R, skin.G * tint.G, skin.B * tint.B, skin.A);
    }

    private static LegParts ToLegParts(LimbParts parts)
    {
        var legs = LegParts.None;

        if ((parts & LimbParts.LegLeft) != 0)
            legs |= LegParts.LegLeft;

        if ((parts & LimbParts.LegRight) != 0)
            legs |= LegParts.LegRight;

        if ((parts & LimbParts.FootLeft) != 0)
            legs |= LegParts.FootLeft;

        if ((parts & LimbParts.FootRight) != 0)
            legs |= LegParts.FootRight;

        return legs;
    }
}
