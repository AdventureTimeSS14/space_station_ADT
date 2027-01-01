using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.ADT.Surgery.Events;
using Content.Shared.ADT.Surgery.Prototypes;
using Content.Shared.ADT.Surgery.Prototypes.Effects;
using Content.Shared.DoAfter;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgerySystem
{
    private static readonly ProtoId<SurgeryToolQualityPrototype> CauteryQuality = "Cautery";
    private static readonly TimeSpan CancelDelay = TimeSpan.FromSeconds(3);

    private void InitializeCancel()
    {
        SubscribeLocalEvent<OperatedComponent, SurgeryCancelDoAfterEvent>(OnCancelDoAfter);
    }

    private bool TryStartCancel(EntityUid user, EntityUid patient, EntityUid drapes)
    {
        if (!TryComp<OperatedComponent>(patient, out var comp) || !TryGetGraph(comp, out var graph))
            return false;

        if (IsBusy(comp))
        {
            _popup.PopupEntity(Loc.GetString("surgery-cancel-busy"), patient, user);
            return true;
        }

        if (comp.CurrentNode == graph.StartNode)
        {
            ResetOperation(patient, comp);
            _popup.PopupEntity(Loc.GetString("surgery-cancel-done"), patient, user);
            return true;
        }

        if (IsSelfSurgery(user, patient))
            return true;

        EntityUid? cautery = null;
        if (graph.PatientKind != OrganKind.Robotic)
        {
            cautery = FindCautery(user, drapes);
            if (cautery == null)
            {
                _popup.PopupEntity(Loc.GetString("surgery-cancel-need-cautery"), patient, user, PopupType.MediumCaution);
                return true;
            }
        }

        var doAfter = new DoAfterArgs(EntityManager, user, CancelDelay, new SurgeryCancelDoAfterEvent(), patient, patient, cautery ?? drapes)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter, out var id))
            return true;

        comp.IsOperating = true;
        comp.DoAfter = id;
        _popup.PopupEntity(Loc.GetString("surgery-cancel-start"), patient, user);
        return true;
    }

    private EntityUid? FindCautery(EntityUid user, EntityUid drapes)
    {
        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (held == drapes)
                continue;

            if (TryMatchQuality(CauteryQuality, held, out _))
                return held;
        }

        return null;
    }

    private void OnCancelDoAfter(Entity<OperatedComponent> ent, ref SurgeryCancelDoAfterEvent args)
    {
        ent.Comp.IsOperating = false;
        ent.Comp.DoAfter = null;

        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (TryGetGraph(ent.Comp, out var graph) && graph.PatientKind != OrganKind.Robotic)
            new StopBleedingEffect().Apply(ent, args.User, args.Used, EntityManager);

        ResetOperation(ent, ent.Comp);
        _popup.PopupEntity(Loc.GetString("surgery-cancel-done"), ent, args.User);
    }

    private void ResetOperation(EntityUid patient, OperatedComponent comp)
    {
        comp.GraphId = null;
        comp.CurrentNode = string.Empty;
        comp.ActiveEdgeId = null;
        comp.CompletedSteps = 0;
        Dirty(patient, comp);

        var closed = new SurgeryClosedEvent();
        RaiseLocalEvent(patient, ref closed);
    }
}
