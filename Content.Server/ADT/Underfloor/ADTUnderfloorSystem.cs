using Content.Server.ADT.Segmented;
using Content.Shared.ADT.Underfloor;
using Content.Shared.Damage.Systems;
using Robust.Shared.Physics.Systems;

namespace Content.Server.ADT.Underfloor;

public sealed class ADTUnderfloorSystem : EntitySystem
{
    [Dependency] private ADTSegmentedSystem _segmented = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTUnderfloorComponent, BeforeDamageChangedEvent>(OnBeforeDamage, before: [typeof(ADTSegmentedSystem)]);
    }

    private void OnBeforeDamage(Entity<ADTUnderfloorComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || !ent.Comp.Submerged || !args.Damage.AnyPositive())
            return;

        if (_segmented.ForwardingSegment != null)
            return;

        args.Cancelled = true;
    }

    public bool IsSubmerged(EntityUid uid)
    {
        return TryComp<ADTUnderfloorComponent>(uid, out var underfloor) && underfloor.Submerged;
    }

    public void CopyLayer(EntityUid source, EntityUid target)
    {
        if (TryComp<ADTUnderfloorComponent>(source, out var underfloor))
            SetLayer(target, underfloor.Below, underfloor.Submerged);
    }

    public void SetLayer(Entity<ADTUnderfloorComponent?> ent, bool below, bool submerged)
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Below == below && ent.Comp.Submerged == submerged)
            return;

        if (ent.Comp.Submerged != submerged)
            _physics.SetCanCollide(ent, !submerged);

        ent.Comp.Below = below;
        ent.Comp.Submerged = submerged;
        Dirty(ent);

        var children = Transform(ent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            SetLayer(child, below, submerged);
        }
    }
}
