using System.Diagnostics.CodeAnalysis;
using Content.Shared.Actions;
using Content.Shared.ADT.Body.Regrowth;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Body.Regrowth;

public sealed class ADTLimbRegrowthSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganRelationSystem _organRelation = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTLimbRegrowthComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTLimbRegrowthComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTLimbRegrowthComponent, ADTRegrowLimbActionEvent>(OnAction);
        SubscribeLocalEvent<ADTLimbRegrowthComponent, ADTRegrowLimbDoAfterEvent>(OnDoAfter);
    }

    private void OnMapInit(Entity<ADTLimbRegrowthComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnShutdown(Entity<ADTLimbRegrowthComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
    }

    private void OnAction(Entity<ADTLimbRegrowthComponent> ent, ref ADTRegrowLimbActionEvent args)
    {
        if (args.Handled || !IsFed(ent))
            return;

        if (!TryFindMissingPart(ent, null, out var part, out _))
        {
            _popup.PopupEntity(Loc.GetString("adt-limb-regrowth-nothing"), ent, ent);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.Delay, new ADTRegrowLimbDoAfterEvent(part.Value), ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("adt-limb-regrowth-start", ("target", ent.Owner)), ent);
    }

    private void OnDoAfter(Entity<ADTLimbRegrowthComponent> ent, ref ADTRegrowLimbDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !IsFed(ent))
            return;

        args.Handled = true;

        if (!TryFindMissingPart(ent, args.Part, out var part, out var parent))
            return;

        if (!TryGrow(ent, part.Value, parent.Value))
            return;

        if (TryComp<SatiationComponent>(ent, out var satiation))
            _satiation.ModifyValue((ent.Owner, satiation), ent.Comp.Satiation, -ent.Comp.SatiationCost);

        _audio.PlayPvs(ent.Comp.Sound, ent);
        _popup.PopupEntity(Loc.GetString("adt-limb-regrowth-finish", ("target", ent.Owner)), ent);
    }

    private bool IsFed(Entity<ADTLimbRegrowthComponent> ent)
    {
        if (!TryComp<SatiationComponent>(ent, out var satiation)
            || _satiation.GetValueOrNull((ent.Owner, satiation), ent.Comp.Satiation) is not { } value
            || value >= ent.Comp.MinSatiation)
            return true;

        _popup.PopupEntity(Loc.GetString("adt-limb-regrowth-hungry"), ent, ent);
        return false;
    }

    private bool TryFindMissingPart(
        EntityUid body,
        ProtoId<OrganCategoryPrototype>? wanted,
        [NotNullWhen(true)] out ProtoId<OrganCategoryPrototype>? part,
        [NotNullWhen(true)] out EntityUid? parent)
    {
        part = null;
        parent = null;

        if (!TryComp<InitialBodyComponent>(body, out var initialBody))
            return false;

        var relationships = initialBody.Relationships;
        var organs = initialBody.Organs;
        if (relationships == null)
            return false;

        foreach (var (parentCategory, children) in relationships)
        {
            if (!TryGetOrgan(body, parentCategory, out var parentOrgan))
                continue;

            foreach (var child in children)
            {
                if (wanted != null && child != wanted)
                    continue;

                if (!organs.TryGetValue(child, out var proto)
                    || !ProtoMan.Index<EntityPrototype>(proto.Id).HasComp<DetachableOrganComponent>(Factory)
                    || TryGetOrgan(body, child, out _))
                    continue;

                part = child;
                parent = parentOrgan;
                return true;
            }
        }

        return false;
    }

    private bool TryGrow(Entity<ADTLimbRegrowthComponent> ent, ProtoId<OrganCategoryPrototype> part, EntityUid parent)
    {
        var initialBody = Comp<InitialBodyComponent>(ent);
        var organs = initialBody.Organs;
        var relationships = initialBody.Relationships;

        var limb = Spawn(organs[part], Transform(ent).Coordinates);
        if (!_body.TryInsertOrgan(ent.Owner, limb, parent))
        {
            Del(limb);
            return false;
        }

        var grown = new List<ProtoId<OrganCategoryPrototype>> { part };

        if (relationships != null && relationships.TryGetValue(part, out var children))
        {
            foreach (var child in children)
            {
                if (!organs.TryGetValue(child, out var proto) || TryGetOrgan(ent, child, out _))
                    continue;

                var organ = Spawn(proto, Transform(ent).Coordinates);
                if (!HasComp<InternalChildOrganComponent>(organ) || !_body.TryInsertOrgan(ent.Owner, organ))
                {
                    Del(organ);
                    continue;
                }

                _organRelation.Relate(limb, organ);
                grown.Add(child);
            }
        }

        ApplyAppearance(ent, grown);
        return true;
    }

    private void ApplyAppearance(Entity<ADTLimbRegrowthComponent> ent, List<ProtoId<OrganCategoryPrototype>> grown)
    {
        if (!_visualBody.TryGatherMarkingsData(ent.Owner, null, out var profiles, out _, out _)
            || !profiles.TryGetValue(ent.Comp.AppearanceSource, out var source))
            return;

        var applied = new Dictionary<ProtoId<OrganCategoryPrototype>, OrganProfileData>();
        foreach (var category in grown)
        {
            applied[category] = source;
        }

        _visualBody.ApplyProfiles(ent, applied);
    }

    private bool TryGetOrgan(EntityUid body, ProtoId<OrganCategoryPrototype> category, out EntityUid organ)
    {
        foreach (var candidate in _body.EnumerateOrgans<OrganComponent>(body))
        {
            if (candidate.Comp1.Category != category)
                continue;

            organ = candidate.Owner;
            return true;
        }

        organ = default;
        return false;
    }
}
