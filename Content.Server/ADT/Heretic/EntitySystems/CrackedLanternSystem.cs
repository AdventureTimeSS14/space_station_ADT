using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos.Components;
using Content.Shared.Examine;
using Content.Shared.Flash;
using Content.Shared.Heretic.Components;
using Content.Shared.Interaction.Events;

namespace Content.Server.Heretic.EntitySystems;

public sealed class CrackedLanternSystem : EntitySystem
{
    [Dependency] private readonly SharedFlashSystem _flash = default!;
    [Dependency] private readonly FlammableSystem _flammable = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly ExamineSystemShared _examine = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrackedLanternComponent, UseInHandEvent>(OnUse);
    }

    private void OnUse(Entity<CrackedLanternComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var mapPosition = _transform.GetMapCoordinates(ent);
        var duration = TimeSpan.FromSeconds(ent.Comp.Duration);

        foreach (var uid in _lookup.GetEntitiesInRange(ent, ent.Comp.Range))
        {
            if (uid == args.User)
                continue;

            if (_examine.InRangeUnOccluded(uid, mapPosition, ent.Comp.Range))
                _flash.Flash(uid, args.User, ent, duration, 0.8f, true);

            if (!TryComp(uid, out FlammableComponent? flammable))
                continue;

            _flammable.AdjustFireStacks(uid, ent.Comp.FireStacks, flammable, ignite: true);
        }
    }
}
