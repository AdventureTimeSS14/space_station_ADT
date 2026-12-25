using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Pinpointer;
using Content.Shared.ADT.Virology;
using Content.Shared.ADT.Virology.Pandemic;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Virology;

public sealed partial class ADTPandemicSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SmokeSystem _smoke = default!;

    private readonly Dictionary<string, List<ProtoId<ReagentPrototype>>> _compositions = new();
    private readonly Dictionary<string, HashSet<string>> _donors = new();
    private readonly Dictionary<string, int> _samples = new();

    private void InitializeSerum()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<ADTPandemicComponent, ADTPandemicScanSerumMessage>(OnScanSerum);
        SubscribeLocalEvent<ADTPandemicComponent, ADTPandemicSynthesizeSerumMessage>(OnSynthesizeSerum);
        SubscribeLocalEvent<ADTPandemicComponent, ADTPandemicDisperseSerumMessage>(OnDisperseSerum);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _compositions.Clear();
        _donors.Clear();
        _samples.Clear();
    }

    public void AddSamples(ProtoId<ADTDiseasePrototype> disease, int amount)
    {
        _samples[disease.Id] = _samples.GetValueOrDefault(disease.Id) + amount;

        var query = EntityQueryEnumerator<ADTPandemicComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateUi((uid, comp));
        }
    }

    private int GetSamples(ADTDiseasePrototype proto)
    {
        return Math.Min(_samples.GetValueOrDefault(proto.ID), GetSampleLimit(proto));
    }

    private static int GetSampleLimit(ADTDiseasePrototype proto)
    {
        return proto.Serums.Count == 0 ? 0 : proto.Serums.Max(s => s.Components);
    }

    private void OnScanSerum(Entity<ADTPandemicComponent> ent, ref ADTPandemicScanSerumMessage args)
    {
        if (IsBusy(ent) || !_power.IsPowered(ent.Owner))
            return;

        if (GetDiseaseByIndex(ent, args.Index) is not { } disease || IsHidden(disease))
            return;

        if (!_proto.TryIndex(disease.Prototype, out var proto) || GetSamples(proto) >= GetSampleLimit(proto))
            return;

        if (!TryGetSolution(ent, out var soln, out var solution))
            return;

        if (!TryGetFreshBlood(ent, proto, solution, out var reagent, out var dna))
        {
            _popup.PopupEntity(Loc.GetString("adt-pandemic-scan-no-blood", ("amount", ent.Comp.ScanAmount)), ent.Owner, args.Actor);
            return;
        }

        solution.RemoveReagent(reagent, ent.Comp.ScanAmount);
        _solution.UpdateChemicals(soln.Value);

        ent.Comp.PendingScan = proto.ID;
        ent.Comp.PendingScanDna = dna;
        StartCooldown(ent, ent.Comp.ScanCooldown);
    }

    private bool TryGetFreshBlood(
        Entity<ADTPandemicComponent> ent,
        ADTDiseasePrototype proto,
        Solution solution,
        out ReagentId reagent,
        [NotNullWhen(true)] out string? dna)
    {
        reagent = default;
        dna = null;

        foreach (var infected in GetInfectedBlood(proto, solution))
        {
            if (infected.Quantity < ent.Comp.ScanAmount || GetDna(infected) is not { } donor || IsStudied(proto, donor))
                continue;

            reagent = infected.Reagent;
            dna = donor;
            return true;
        }

        return false;
    }

    private static string? GetDna(ReagentQuantity reagent)
    {
        return reagent.Reagent.Data?.OfType<DnaData>().FirstOrDefault()?.DNA;
    }

    private bool IsStudied(ADTDiseasePrototype proto, string dna)
    {
        return _donors.TryGetValue(proto.ID, out var donors) && donors.Contains(dna);
    }

    private void FinishScan(Entity<ADTPandemicComponent> ent, string disease, string dna)
    {
        if (!_proto.TryIndex<ADTDiseasePrototype>(disease, out var proto) || GetSamples(proto) >= GetSampleLimit(proto))
            return;

        if (!_donors.GetOrNew(disease).Add(dna))
            return;

        AddSamples(disease, 1);

        var component = _proto.Index(GetComposition(proto)[GetSamples(proto) - 1]);
        _popup.PopupEntity(Loc.GetString("adt-pandemic-scan-found", ("name", component.LocalizedName)), ent.Owner);
    }

    private List<ProtoId<ReagentPrototype>> GetComposition(ADTDiseasePrototype proto)
    {
        if (_compositions.TryGetValue(proto.ID, out var composition))
            return composition;

        var pool = proto.SerumPool.ToList();
        _random.Shuffle(pool);

        composition = pool.Take(proto.Serums.Max(s => s.Components)).ToList();
        _compositions[proto.ID] = composition;
        return composition;
    }

    private void FillSerums(Entity<ADTPandemicComponent> ent, ADTPandemicBoundUserInterfaceState state, ADTVirusData data, Solution solution)
    {
        FillDispersal(state, solution);

        foreach (var info in state.Diseases)
        {
            if (!_proto.TryIndex(data.Diseases[info.Index].Prototype, out var proto) || proto.Serums.Count == 0)
                continue;

            info.ScanLimit = GetSampleLimit(proto);
            info.Components = GetComposition(proto)
                .Take(GetSamples(proto))
                .Select(c => _proto.Index(c).LocalizedName)
                .ToList();
            info.CanScan = info.Components.Count < info.ScanLimit
                && TryGetFreshBlood(ent, proto, solution, out _, out _);

            for (var i = 0; i < proto.Serums.Count; i++)
            {
                var serum = proto.Serums[i];
                info.Serums.Add(new ADTPandemicSerumInfo
                {
                    Index = i,
                    Name = _proto.Index(serum.Reagent).LocalizedName,
                    Components = serum.Components,
                    ComponentAmount = serum.ComponentAmount.Float(),
                    BloodAmount = serum.BloodAmount.Float(),
                    CanSynthesize = CanSynthesize(proto, serum, solution),
                });
            }
        }
    }

    private bool CanSynthesize(ADTDiseasePrototype proto, ADTDiseaseSerum serum, Solution solution)
    {
        if (GetSamples(proto) < serum.Components)
            return false;

        if (GetInfectedBlood(proto, solution).Aggregate(FixedPoint2.Zero, (sum, r) => sum + r.Quantity) < serum.BloodAmount)
            return false;

        return GetComposition(proto)
            .Take(serum.Components)
            .All(c => solution.GetTotalPrototypeQuantity(c) >= serum.ComponentAmount);
    }

    private void FillDispersal(ADTPandemicBoundUserInterfaceState state, Solution solution)
    {
        foreach (var serum in _proto.EnumeratePrototypes<ADTDiseasePrototype>().SelectMany(p => p.Serums))
        {
            var amount = solution.GetTotalPrototypeQuantity(serum.Reagent);
            if (serum.DispersalAmount <= FixedPoint2.Zero || amount <= FixedPoint2.Zero)
                continue;

            state.DispersalAmount = amount.Float();
            state.DispersalRequired = serum.DispersalAmount.Float();
            return;
        }
    }

    private bool TryGetDispersal(Solution solution, [NotNullWhen(true)] out ADTDiseaseSerum? serum)
    {
        serum = _proto.EnumeratePrototypes<ADTDiseasePrototype>()
            .SelectMany(p => p.Serums)
            .FirstOrDefault(s => CanDisperse(s, solution));

        return serum != null;
    }

    private static bool CanDisperse(ADTDiseaseSerum serum, Solution solution)
    {
        return serum.DispersalAmount > FixedPoint2.Zero
            && solution.GetTotalPrototypeQuantity(serum.Reagent) >= serum.DispersalAmount;
    }

    private static bool IsHidden(ADTDisease disease)
    {
        return (disease.Visibility & ADTDiseaseVisibility.HiddenPandemic) != 0;
    }

    private static List<ReagentQuantity> GetInfectedBlood(ADTDiseasePrototype proto, Solution solution)
    {
        return solution.Contents
            .Where(r => ADTDiseaseSystem.GetVirusData(r)?.Diseases.Any(d => d.Prototype == proto.ID && !IsHidden(d)) == true)
            .ToList();
    }

    private void OnSynthesizeSerum(Entity<ADTPandemicComponent> ent, ref ADTPandemicSynthesizeSerumMessage args)
    {
        if (IsBusy(ent) || GetDiseaseByIndex(ent, args.Disease) is not { } disease)
            return;

        if (!_proto.TryIndex(disease.Prototype, out var proto) || args.Serum < 0 || args.Serum >= proto.Serums.Count)
            return;

        var serum = proto.Serums[args.Serum];
        if (!TryGetSolution(ent, out var soln, out var solution) || !CanSynthesize(proto, serum, solution))
            return;

        foreach (var component in GetComposition(proto).Take(serum.Components))
        {
            solution.RemoveReagent(component, serum.ComponentAmount, ignoreReagentData: true);
        }

        var blood = serum.BloodAmount;
        foreach (var reagent in GetInfectedBlood(proto, solution))
        {
            blood -= solution.RemoveReagent(reagent.Reagent, FixedPoint2.Min(blood, reagent.Quantity));
            if (blood <= FixedPoint2.Zero)
                break;
        }

        _solution.UpdateChemicals(soln.Value);

        ent.Comp.PendingSerum = serum;
        StartCooldown(ent, ent.Comp.SerumCooldown);
    }

    private void OnDisperseSerum(Entity<ADTPandemicComponent> ent, ref ADTPandemicDisperseSerumMessage args)
    {
        if (IsBusy(ent) || !_power.IsPowered(ent.Owner))
            return;

        if (!TryGetSolution(ent, out var soln, out var solution) || !TryGetDispersal(solution, out var serum))
            return;

        solution.RemoveReagent(serum.Reagent, serum.DispersalAmount, ignoreReagentData: true);
        _solution.UpdateChemicals(soln.Value);

        ent.Comp.PendingDispersal = serum;
        StartCooldown(ent, ent.Comp.DispersalDelay);
        _popup.PopupEntity(Loc.GetString("adt-pandemic-dispersal-started"), ent.Owner, PopupType.Medium);

        var location = FormattedMessage.RemoveMarkupPermissive(_navMap.GetNearestBeaconString(ent.Owner, onlyName: true));
        _chat.DispatchStationAnnouncement(
            ent.Owner,
            Loc.GetString(ent.Comp.DispersalAnnouncement, ("location", location), ("seconds", (int) ent.Comp.DispersalDelay.TotalSeconds)),
            Loc.GetString(ent.Comp.DispersalSender),
            colorOverride: Color.LimeGreen);
    }

    private void FinishSerum(Entity<ADTPandemicComponent> ent)
    {
        if (ent.Comp.PendingScan is { } scan && ent.Comp.PendingScanDna is { } dna)
        {
            ent.Comp.PendingScan = null;
            ent.Comp.PendingScanDna = null;
            FinishScan(ent, scan, dna);
        }

        if (ent.Comp.PendingSerum is { } serum)
        {
            ent.Comp.PendingSerum = null;
            SpawnDoses(ent, serum);
        }

        if (ent.Comp.PendingDispersal is { } dispersal)
        {
            ent.Comp.PendingDispersal = null;
            Disperse(ent, dispersal);
        }
    }

    private void SpawnDoses(Entity<ADTPandemicComponent> ent, ADTDiseaseSerum serum)
    {
        for (var left = serum.Amount; left > FixedPoint2.Zero; left -= serum.Dose)
        {
            var bottle = Spawn(ent.Comp.VaccineBottle, _transform.GetMapCoordinates(ent.Owner));
            if (_solution.TryGetDrainableSolution(bottle, out var soln, out _))
                _solution.TryAddReagent(soln.Value, serum.Reagent.Id, FixedPoint2.Min(left, serum.Dose), out _);

            _label.Label(bottle, _proto.Index(serum.Reagent).LocalizedName);
        }
    }

    private void Disperse(Entity<ADTPandemicComponent> ent, ADTDiseaseSerum serum)
    {
        var smoke = Spawn(ent.Comp.DispersalSmoke, Transform(ent).Coordinates.SnapToGrid(EntityManager));
        _smoke.StartSmoke(smoke, new Solution(serum.Reagent, ent.Comp.DispersalDose), ent.Comp.DispersalDuration, ent.Comp.DispersalSpread);
        _audio.PlayPvs(ent.Comp.DispersalSound, ent.Owner);
        if (!StartRelease(ent, smoke, serum))
            return;

        var ev = new ADTSerumDispersedEvent(serum);
        RaiseLocalEvent(ref ev);
    }

    private bool TryGetSolution(
        Entity<ADTPandemicComponent> ent,
        [NotNullWhen(true)] out Entity<SolutionComponent>? soln,
        [NotNullWhen(true)] out Solution? solution)
    {
        soln = null;
        solution = null;
        return TryGetBeaker(ent, out var beaker) && _solution.TryGetDrainableSolution(beaker, out soln, out solution);
    }
}
