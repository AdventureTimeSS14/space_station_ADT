using System.Linq;
using Content.Server.ADT.Virology;
using Content.Shared.ADT.BloodTypes;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Cloning.Events;
using Content.Shared.FixedPoint;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.BloodTypes;

public sealed class ADTBloodTypeSystem : SharedADTBloodTypeSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private readonly HashSet<string> _synthetic = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBloodTypeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTBloodTypeComponent, CloningEvent>(OnCloning);
        SubscribeLocalEvent<ADTBloodTypeComponent, SolutionChangedEvent>(OnSolutionChanged,
            after: new[] { typeof(ADTDiseaseSystem) });
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        CacheSynthetic();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<ADTBloodSpeciesPrototype>())
            CacheSynthetic();
    }

    private void CacheSynthetic()
    {
        _synthetic.Clear();
        foreach (var species in _proto.EnumeratePrototypes<ADTBloodSpeciesPrototype>())
        {
            _synthetic.Add(species.Synthetic);
        }
    }

    private void OnMapInit(Entity<ADTBloodTypeComponent> ent, ref MapInitEvent args)
    {
        SetBloodType(ent, ent.Comp.BloodType ?? ADTBloodTypePicker.Pick(_proto, _random.NextFloat()));
    }

    private void OnCloning(Entity<ADTBloodTypeComponent> ent, ref CloningEvent args)
    {
        var clone = EnsureComp<ADTBloodTypeComponent>(args.CloneUid);
        clone.Species = ent.Comp.Species;
        SetBloodType((args.CloneUid, clone), ent.Comp.BloodType);
    }

    public override void ApplyProfile(EntityUid uid, HumanoidCharacterProfile profile)
    {
        if (TryComp<ADTBloodTypeComponent>(uid, out var comp))
            SetBloodType((uid, comp), profile.GetBloodType(_proto));
    }

    public void SetBloodType(Entity<ADTBloodTypeComponent> ent, ProtoId<ADTBloodTypePrototype>? bloodType)
    {
        ent.Comp.BloodType = bloodType;
        Dirty(ent);
        _bloodstream.RefreshBloodData(ent.Owner);
    }

    private void OnSolutionChanged(Entity<ADTBloodTypeComponent> ent, ref SolutionChangedEvent args)
    {
        if (!TryComp<BloodstreamComponent>(ent, out var blood) || args.Solution.Comp.Id != blood.BloodSolutionName)
            return;

        if (!_proto.TryIndex(ent.Comp.Species, out var species))
            return;

        var reference = blood.BloodReferenceSolution;
        if (GetReference(reference, species.Reagent) is not { } own)
            return;

        var solution = args.Solution.Comp.Solution;
        var accepted = FixedPoint2.Zero;
        var rejected = FixedPoint2.Zero;

        foreach (var entry in solution.Contents.ToArray())
        {
            if (IsAccepted(ent.Comp, species, own.Reagent, entry.Reagent) is not { } compatible)
                continue;

            var removed = solution.RemoveReagent(entry.Reagent, entry.Quantity);
            if (compatible)
                accepted += removed;
            else
                rejected += removed;
        }

        if (accepted <= FixedPoint2.Zero && rejected <= FixedPoint2.Zero)
            return;

        var missing = own.Quantity - solution.GetTotalPrototypeQuantity(species.Reagent);
        var restored = FixedPoint2.Min(accepted, missing);
        if (restored > FixedPoint2.Zero)
            solution.AddReagent(own.Reagent, restored);

        if (rejected > FixedPoint2.Zero)
            solution.AddReagent(ent.Comp.RejectedReagent, rejected);

        _solution.UpdateChemicals(args.Solution, needsReactionsProcessing: false);
    }

    private bool? IsAccepted(
        ADTBloodTypeComponent recipient,
        ADTBloodSpeciesPrototype species,
        ReagentId own,
        ReagentId reagent)
    {
        if (reagent == own)
            return null;

        if (_synthetic.Contains(reagent.Prototype))
            return reagent.Prototype == species.Synthetic;

        if (GetData(reagent) is not { } data)
            return null;

        return reagent.Prototype == species.Reagent && IsCompatible(recipient, data);
    }

    private static ReagentQuantity? GetReference(Solution reference, ProtoId<ReagentPrototype> reagent)
    {
        foreach (var entry in reference.Contents)
        {
            if (entry.Reagent.Prototype == reagent)
                return entry;
        }

        return null;
    }
}
