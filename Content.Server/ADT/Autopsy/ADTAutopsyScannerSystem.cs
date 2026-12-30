using System.Linq;
using System.Text;
using Content.Server.GameTicking;
using Content.Shared.ADT.Autopsy;
using Content.Shared.Body.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Autopsy;

public sealed partial class ADTAutopsyScannerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ADTWoundRecordSystem _wounds = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTAutopsyScannerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<ADTAutopsyScannerComponent, ADTAutopsyScanDoAfterEvent>(OnScanDoAfter);
        SubscribeLocalEvent<ADTAutopsyScannerComponent, ADTAutopsyClearMessage>(OnClear);
        SubscribeLocalEvent<ADTAutopsyScannerComponent, ADTAutopsyPrintReportMessage>(OnPrintReport);
        SubscribeLocalEvent<ADTAutopsyScannerComponent, ADTAutopsyPrintFormMessage>(OnPrintForm);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ADTAutopsyPrintingComponent, ADTAutopsyScannerComponent>();
        while (query.MoveNext(out var uid, out var printing, out var scanner))
        {
            if (_timing.CurTime < printing.EndTime)
                continue;

            FinishPrinting((uid, scanner), printing);
            RemCompDeferred(uid, printing);
        }
    }

    private void OnAfterInteract(Entity<ADTAutopsyScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<ADTWoundRecordComponent>(target))
            return;

        args.Handled = true;

        if (!IsOnSurface(ent, target))
        {
            _popup.PopupEntity(Loc.GetString("adt-autopsy-scanner-wrong-surface"), target, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.ScanDelay, new ADTAutopsyScanDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private bool IsOnSurface(Entity<ADTAutopsyScannerComponent> ent, EntityUid target)
    {
        if (TryComp<BuckleComponent>(target, out var buckle)
            && buckle.BuckledTo is { } strapUid
            && TryComp<StrapComponent>(strapUid, out var strap)
            && strap.Position == StrapPosition.Down)
            return true;

        if (!_standing.IsDown(target))
            return false;

        var xform = Transform(target);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        foreach (var anchored in _map.GetAnchoredEntities(gridUid, grid, xform.Coordinates))
        {
            if (_whitelist.IsWhitelistPass(ent.Comp.SurfaceWhitelist, anchored))
                return true;
        }

        return false;
    }

    private void OnScanDoAfter(Entity<ADTAutopsyScannerComponent> ent, ref ADTAutopsyScanDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Args.Target is not { } target)
            return;

        if (!TryComp<ADTWoundRecordComponent>(target, out var record) || !IsOnSurface(ent, target))
            return;

        args.Handled = true;
        ent.Comp.Report = CreateReport(ent, (target, record));
        UpdateUi(ent);
        _ui.OpenUi(ent.Owner, ADTAutopsyScannerUiKey.Key, args.Args.User);
    }

    private ADTAutopsyReport CreateReport(Entity<ADTAutopsyScannerComponent> ent, Entity<ADTWoundRecordComponent> target)
    {
        var report = new ADTAutopsyReport
        {
            TargetName = Identity.Name(target, EntityManager),
            TimeOfDeath = target.Comp.TimeOfDeath is { } death ? GetShiftTime(death) : null,
            TimeOfScan = GetShiftTime(_timing.CurTime),
            Reagents = GetReagents(ent, target),
        };

        foreach (var wound in target.Comp.Wounds.Values.OrderByDescending(x => x.LastHit))
        {
            if (wound.TotalDamage < ent.Comp.MinDamage)
                continue;

            report.Wounds.Add(new ADTAutopsyWound
            {
                Kind = wound.Kind,
                Severity = GetSeverity(ent, wound.TotalDamage),
                Hits = wound.Hits,
                LastHit = GetShiftTime(wound.LastHit),
                DamageTypes = wound.DamageByType.OrderByDescending(x => x.Value).Select(x => x.Key).ToList(),
                Variants = _wounds.GetVariants(wound),
            });
        }

        return report;
    }

    private List<ProtoId<ReagentPrototype>> GetReagents(Entity<ADTAutopsyScannerComponent> ent, Entity<ADTWoundRecordComponent> target)
    {
        var reagents = new HashSet<ProtoId<ReagentPrototype>>();
        var since = (target.Comp.TimeOfDeath ?? _timing.CurTime) - ent.Comp.TraceDuration;

        foreach (var (reagent, time) in target.Comp.ReagentTraces)
        {
            if (time < since || ent.Comp.IgnoredReagents.Contains(reagent))
                continue;

            if (ProtoMan.TryIndex(reagent, out var proto) && proto.Metabolisms?.Metabolisms.ContainsKey(ent.Comp.TraceStage) == true)
                reagents.Add(reagent);
        }

        if (TryComp<BloodstreamComponent>(target, out var bloodstream)
            && _solution.TryGetSolution(target.Owner, bloodstream.BloodSolutionName, out _, out var solution))
        {
            var blood = bloodstream.BloodReferenceSolution;
            foreach (var (reagent, _) in solution.Contents)
            {
                if (!blood.ContainsPrototype(reagent.Prototype) && !ent.Comp.IgnoredReagents.Contains(reagent.Prototype))
                    reagents.Add(reagent.Prototype);
            }
        }

        return reagents.ToList();
    }

    private TimeSpan GetShiftTime(TimeSpan time)
    {
        var shiftTime = time - _ticker.RoundStartTimeSpan;
        return shiftTime < TimeSpan.Zero ? TimeSpan.Zero : shiftTime;
    }

    private static ADTWoundSeverity GetSeverity(Entity<ADTAutopsyScannerComponent> ent, FixedPoint2 damage)
    {
        if (damage >= ent.Comp.CriticalDamage)
            return ADTWoundSeverity.Critical;

        if (damage >= ent.Comp.HeavyDamage)
            return ADTWoundSeverity.Heavy;

        return damage >= ent.Comp.MediumDamage ? ADTWoundSeverity.Medium : ADTWoundSeverity.Light;
    }

    private void UpdateUi(Entity<ADTAutopsyScannerComponent> ent)
    {
        _ui.SetUiState(ent.Owner, ADTAutopsyScannerUiKey.Key, new ADTAutopsyScannerBuiState(ent.Comp.Report));
    }

    private void OnClear(Entity<ADTAutopsyScannerComponent> ent, ref ADTAutopsyClearMessage args)
    {
        ent.Comp.Report = null;
        UpdateUi(ent);
    }

    private void OnPrintReport(Entity<ADTAutopsyScannerComponent> ent, ref ADTAutopsyPrintReportMessage args)
    {
        if (ent.Comp.Report is not { } report)
            return;

        StartPrinting(ent, args.Actor, Loc.GetString("adt-autopsy-report-title", ("name", report.TargetName)), GetReportText(report));
    }

    private void OnPrintForm(Entity<ADTAutopsyScannerComponent> ent, ref ADTAutopsyPrintFormMessage args)
    {
        var report = ent.Comp.Report;
        var content = Loc.GetString("adt-autopsy-form-content",
            ("name", FormattedMessage.EscapeText(report?.TargetName ?? string.Empty)),
            ("time", report?.TimeOfDeath?.ToString(@"hh\:mm\:ss") ?? string.Empty),
            ("reagents", report == null ? string.Empty : GetReagentNames(report)));

        StartPrinting(ent, args.Actor, Loc.GetString("adt-autopsy-form-title"), content);
    }

    private void StartPrinting(Entity<ADTAutopsyScannerComponent> ent, EntityUid user, string title, string content)
    {
        if (HasComp<ADTAutopsyPrintingComponent>(ent))
        {
            _popup.PopupEntity(Loc.GetString("adt-autopsy-scanner-busy"), ent, user);
            return;
        }

        var printing = AddComp<ADTAutopsyPrintingComponent>(ent);
        printing.EndTime = _timing.CurTime + ent.Comp.PrintDelay;
        printing.User = user;
        printing.Title = title;
        printing.Content = content;

        _audio.PlayPvs(ent.Comp.PrintSound, ent);
    }

    private void FinishPrinting(Entity<ADTAutopsyScannerComponent> ent, ADTAutopsyPrintingComponent printing)
    {
        var paper = SpawnNextToOrDrop(ent.Comp.ReportPaper, ent);
        _metaData.SetEntityName(paper, printing.Title);

        if (TryComp<PaperComponent>(paper, out var paperComp))
            _paper.SetContent((paper, paperComp), printing.Content);

        if (Exists(printing.User) && Transform(ent).ParentUid == printing.User)
            _hands.PickupOrDrop(printing.User, paper, checkActionBlocker: false);
    }

    private string GetReportText(ADTAutopsyReport report)
    {
        var text = new StringBuilder();
        text.AppendLine(Loc.GetString("adt-autopsy-report-header", ("name", FormattedMessage.EscapeText(report.TargetName))));
        text.AppendLine(report.TimeOfDeath is { } death
            ? Loc.GetString("adt-autopsy-report-death-time", ("time", death.ToString(@"hh\:mm\:ss")))
            : Loc.GetString("adt-autopsy-report-death-unknown"));
        text.AppendLine(Loc.GetString("adt-autopsy-report-scan-time", ("time", report.TimeOfScan.ToString(@"hh\:mm\:ss"))));

        if (report.Wounds.Count == 0)
        {
            text.AppendLine();
            text.AppendLine(Loc.GetString("adt-autopsy-no-wounds"));
        }

        foreach (var wound in report.Wounds)
        {
            if (!ProtoMan.TryIndex(wound.Kind, out var kind))
                continue;

            text.AppendLine();
            text.AppendLine(Loc.GetString("adt-autopsy-report-wound-header", ("kind", Loc.GetString(kind.Name))));
            AppendField(text, "adt-autopsy-field-severity", Loc.GetString($"adt-autopsy-severity-{wound.Severity.ToString().ToLowerInvariant()}"));

            if (kind.ShowHits)
                AppendField(text, "adt-autopsy-field-hits", wound.Hits.ToString());

            AppendField(text, "adt-autopsy-field-last-hit", wound.LastHit.ToString(@"hh\:mm\:ss"));
            AppendField(text, "adt-autopsy-field-damage", string.Join(", ", wound.DamageTypes.Select(x => ProtoMan.Index(x).LocalizedName)));

            if (wound.Variants.Count > 0)
                AppendField(text, kind.VariantsLabel, FormattedMessage.EscapeText(string.Join(", ", wound.Variants)));
        }

        if (report.Reagents.Count > 0)
        {
            text.AppendLine();
            text.AppendLine(Loc.GetString("adt-autopsy-report-reagents-header"));
            text.AppendLine(GetReagentNames(report));
        }

        return text.ToString();
    }

    private void AppendField(StringBuilder text, string label, string value)
    {
        text.AppendLine(Loc.GetString("adt-autopsy-report-field", ("label", Loc.GetString(label)), ("value", value)));
    }

    private string GetReagentNames(ADTAutopsyReport report)
    {
        return string.Join(", ", report.Reagents.Select(x => ProtoMan.Index(x).LocalizedName));
    }
}
