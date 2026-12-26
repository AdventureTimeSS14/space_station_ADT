using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Body.Components;
using Content.Shared.Movement.Components;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgerySystem
{
    private static readonly TimeSpan OpenWoundBleedInterval = TimeSpan.FromSeconds(1);
    private const float OpenWoundMoveBleed = 1f;

    private void InitializeOpenWound()
    {
        SubscribeLocalEvent<OperatedComponent, MoveEvent>(OnOperatedMove);
    }

    private void OnOperatedMove(Entity<OperatedComponent> ent, ref MoveEvent args)
    {
        if (ent.Comp.GraphId == null || args.ParentChanged || args.OnlyRotation)
            return;

        var now = _gameTiming.CurTime;
        if (now < ent.Comp.NextMoveBleed)
            return;

        if (!TryComp<InputMoverComponent>(ent, out var mover)
            || !mover.HasDirectionalMovement
            || !IsWoundOpen(ent.Comp)
            || !TryComp<BloodstreamComponent>(ent, out var bloodstream))
            return;

        ent.Comp.NextMoveBleed = now + OpenWoundBleedInterval;
        _bloodstream.TryModifyBleedAmount((ent, bloodstream), OpenWoundMoveBleed);
    }

    private bool IsWoundOpen(OperatedComponent comp)
    {
        return TryGetGraph(comp, out var graph)
            && comp.CurrentNode != graph.StartNode
            && graph.PatientKind != OrganKind.Robotic;
    }
}
