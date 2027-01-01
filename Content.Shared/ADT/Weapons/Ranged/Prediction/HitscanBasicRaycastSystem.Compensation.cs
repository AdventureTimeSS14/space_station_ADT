using System.Linq;
using Content.Shared.ADT.Weapons.Ranged.Prediction;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanBasicRaycastSystem
{
    private List<RayCastResults> CompensateTrace(
        Entity<HitscanBasicRaycastComponent> ent,
        in HitscanTraceEvent args,
        MapCoordinates origin,
        IEnumerable<RayCastResults> results)
    {
        var ev = new ADTHitscanTraceCompensationEvent(
            args.Gun,
            args.Shooter,
            origin,
            args.ShotDirection,
            ent.Comp.MaxDistance,
            (int) ent.Comp.CollisionMask,
            results.ToList());

        RaiseLocalEvent(ent, ref ev);
        return ev.Results;
    }
}
