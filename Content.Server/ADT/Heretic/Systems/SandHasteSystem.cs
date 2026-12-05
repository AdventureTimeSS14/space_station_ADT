using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class SandHasteSystem : EntitySystem
{
    [Dependency] private readonly SandSystem _sand = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandHasteComponent, GetDoAfterDelayMultiplierEvent>(OnGetDoAfterSpeed);
    }

    private void OnGetDoAfterSpeed(Entity<SandHasteComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        if (_sand.NearestAnchor(ent.Owner, ent.Comp.Range) != null)
            args.Multiplier *= ent.Comp.Multiplier;
    }
}