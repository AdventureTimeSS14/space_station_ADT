using Content.Shared.ADT.Body.Shrapnel;
using Content.Shared.Body;
using Content.Shared.Examine;
using Robust.Shared.Containers;

namespace Content.Shared.ADT.Body.Bones;

public sealed class ADTInjuryExamineSystem : EntitySystem
{
    [Dependency] private SharedADTBoneSystem _bones = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTFracturedComponent, ExaminedEvent>(OnFracturedExamined);
        SubscribeLocalEvent<ADTEmbeddedCarrierComponent, ExaminedEvent>(OnCarrierExamined);
    }

    private void OnFracturedExamined(Entity<ADTFracturedComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var splinted = new List<string>();
        var open = new List<string>();
        foreach (var (bone, _) in _bones.EnumerateBones(ent))
        {
            if (bone.Comp.Splinted)
            {
                splinted.Add(Name(bone.Owner));
                continue;
            }

            if (_bones.GetFractureType(bone.Comp) is { Open: true })
                open.Add(Name(bone.Owner));
        }

        using (args.PushGroup(nameof(ADTFracturedComponent)))
        {
            if (splinted.Count > 0)
                args.PushMarkup(Loc.GetString("adt-fracture-examine-splint", ("target", ent.Owner), ("count", splinted.Count), ("limbs", string.Join(", ", splinted))));

            if (open.Count > 0)
                args.PushMarkup(Loc.GetString("adt-fracture-examine-open", ("target", ent.Owner), ("count", open.Count), ("limbs", string.Join(", ", open))));
        }
    }

    private void OnCarrierExamined(Entity<ADTEmbeddedCarrierComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var limbs = new List<string>();
        var total = 0;
        foreach (var organ in _body.EnumerateOrgans<ADTEmbeddedObjectsComponent>(ent.Owner))
        {
            if (!_container.TryGetContainer(organ.Owner, ADTEmbeddedObjectsComponent.ContainerId, out var container)
                || container.ContainedEntities.Count == 0)
                continue;

            var count = container.ContainedEntities.Count;
            total += count;
            limbs.Add(Loc.GetString("adt-shrapnel-examine-limb", ("limb", Name(organ.Owner)), ("count", count)));
        }

        if (limbs.Count == 0)
            return;

        using (args.PushGroup(nameof(ADTEmbeddedCarrierComponent)))
        {
            args.PushMarkup(Loc.GetString("adt-shrapnel-examine", ("target", ent.Owner), ("count", total), ("limbs", string.Join(", ", limbs))));
        }
    }
}
