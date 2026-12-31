using System.Linq;
using Content.Server.ADT.Body;
using Content.Server.ADT.Body.Rejection;
using Content.Server.Medical;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.Body.Limbs;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Body.Prosthesis;
using Content.Shared.ADT.Surgery;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.ADT.Surgery.Events;
using Content.Shared.ADT.Surgery.Prototypes;
using Content.Shared.Body;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.MedicalScanner;
using Content.Shared.Mobs.Systems;
using Content.Shared.Standing;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Surgery;

public sealed partial class SurgeryConsoleSystem : SharedSurgerySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private HealthAnalyzerSystem _healthAnalyzer = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private OrganHealthSystem _organHealth = default!;
    [Dependency] private RoboticPartSystem _roboticPart = default!;
    [Dependency] private HeartPulseSystem _pulse = default!;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private const float TableSearchRange = 1f;
    private const float PatientSearchRange = 0.4f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SurgeryConsoleComponent, BeforeActivatableUIOpenEvent>(OnBeforeOpen);
        SubscribeLocalEvent<SurgeryConsoleComponent, SurgeryConsoleToggleAlertsMessage>(OnToggleAlerts);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<SurgeryConsoleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextCheck)
                continue;

            comp.NextCheck = now + CheckInterval;

            var hasPatient = TryFindPatient(uid, out var hasTable, out var patient);

            if (_ui.IsUiOpen(uid, SurgeryConsoleUiKey.Key))
                RefreshUi((uid, comp), hasTable, hasPatient ? patient : null);

            CheckPatientAlerts(uid, comp, hasPatient ? patient : null, now);
        }
    }

    private void OnBeforeOpen(EntityUid uid, SurgeryConsoleComponent comp, BeforeActivatableUIOpenEvent args)
    {
        RefreshUi((uid, comp));
    }

    private void OnToggleAlerts(EntityUid uid, SurgeryConsoleComponent comp, SurgeryConsoleToggleAlertsMessage args)
    {
        comp.AlertsEnabled = args.Enabled;
        RefreshUi((uid, comp));
    }

    private void CheckPatientAlerts(EntityUid console, SurgeryConsoleComponent comp, EntityUid? patientUid, TimeSpan now)
    {
        if (!comp.AlertsEnabled
            || patientUid is not { } patient
            || !TryComp<OperatedComponent>(patient, out var operated)
            || operated.GraphId == null)
        {
            comp.NextAlert.Clear();
            return;
        }

        var active = new HashSet<SurgeryConsoleAlert>();

        if (_mobState.IsDead(patient))
        {
            active.Add(SurgeryConsoleAlert.Dead);
        }
        else
        {
            if (_mobState.IsCritical(patient))
                active.Add(SurgeryConsoleAlert.Critical);

            var health = _healthAnalyzer.GetHealthAnalyzerUiState(patient);

            if (!float.IsNaN(health.BloodLevel) && health.BloodLevel < comp.LowBloodThreshold)
                active.Add(SurgeryConsoleAlert.LowBlood);

            if (health.Bleeding == true)
                active.Add(SurgeryConsoleAlert.Bleeding);
        }

        foreach (var alert in comp.NextAlert.Keys.ToList())
        {
            if (!active.Contains(alert))
                comp.NextAlert.Remove(alert);
        }

        if (active.Count == 0)
            return;

        var name = Name(patient);

        foreach (var alert in active)
        {
            if (comp.NextAlert.TryGetValue(alert, out var next) && now < next)
                continue;

            comp.NextAlert[alert] = now + comp.AlertCooldown;

            var message = Loc.GetString($"surgery-console-alert-{alert.ToString().ToLowerInvariant()}", ("patient", name));
            _chat.TrySendInGameICMessage(console, message, InGameICChatType.Speak, hideChat: false, checkRadioPrefix: false, ignoreActionBlocker: true);
        }
    }

    private bool TryFindPatient(EntityUid console, out bool hasTable, out EntityUid patient)
    {
        patient = default;
        hasTable = false;

        var consoleCoords = Transform(console).Coordinates;

        EntityUid? nearestTable = null;
        var nearestDistance = float.MaxValue;

        foreach (var table in _lookup.GetEntitiesInRange<OperatingTableComponent>(consoleCoords, TableSearchRange))
        {
            var distance = (Transform(table).Coordinates.Position - consoleCoords.Position).Length();
            if (distance >= nearestDistance)
                continue;

            nearestDistance = distance;
            nearestTable = table;
        }

        if (nearestTable is not { } tableUid)
            return false;

        hasTable = true;

        if (TryComp<StrapComponent>(tableUid, out var strap))
        {
            foreach (var buckled in strap.BuckledEntities)
            {
                if (!HasComp<BodyComponent>(buckled))
                    continue;

                patient = buckled;
                return true;
            }
        }

        foreach (var candidate in _lookup.GetEntitiesInRange<BodyComponent>(Transform(tableUid).Coordinates, PatientSearchRange))
        {
            if (!_standing.IsDown(candidate.Owner))
                continue;

            patient = candidate;
            return true;
        }

        return false;
    }

    private void RefreshUi(Entity<SurgeryConsoleComponent> console)
    {
        var hasPatient = TryFindPatient(console, out var hasTable, out var patient);
        RefreshUi(console, hasTable, hasPatient ? patient : null);
    }

    private void RefreshUi(Entity<SurgeryConsoleComponent> console, bool hasTable, EntityUid? patientUid)
    {
        var alerts = console.Comp.AlertsEnabled;

        if (patientUid is not { } patient)
        {
            _ui.SetUiState(console.Owner, SurgeryConsoleUiKey.Key,
                new SurgeryConsoleState(hasTable, false, alerts, new HealthAnalyzerUiState(), string.Empty, string.Empty, string.Empty, new()));
            return;
        }

        var health = _healthAnalyzer.GetHealthAnalyzerUiState(patient);
        var organs = GetOrgans(patient, out var heartStopped);
        var pulse = _pulse.GetPulse(patient);

        if (!TryComp<OperatedComponent>(patient, out var operated)
            || operated.GraphId is not { } graphId
            || !PrototypeManager.TryIndex<SurgeryGraphPrototype>(graphId, out var graph))
        {
            _ui.SetUiState(console.Owner, SurgeryConsoleUiKey.Key,
                new SurgeryConsoleState(true, true, alerts, health, string.Empty, string.Empty, string.Empty, new(), organs, heartStopped, pulse));
            return;
        }

        var steps = new List<string>();
        var node = GetNode(graph, operated.CurrentNode);

        if (node != null)
        {
            foreach (var edge in GetPatientEdges(patient, node))
            {
                if (edge.Steps.Count == 0 || !EdgeConditionsMet(patient, edge))
                    continue;

                steps.Add(EdgeLabel(edge));
            }
        }

        var graphLabel = LocOrId(graph.Name, graph.ID);
        var location = LocOrId(graph.Location, string.Empty);
        var nodeLabel = node == null ? operated.CurrentNode : LocOrId(node.Label, operated.CurrentNode);
        _ui.SetUiState(console.Owner, SurgeryConsoleUiKey.Key,
            new SurgeryConsoleState(true, true, alerts, health, graphLabel, location, nodeLabel, steps, organs, heartStopped, pulse));
    }

    private static string? GetOrganName(ADTSurgicalAnatomyComponent? anatomy, ProtoId<OrganCategoryPrototype> category)
    {
        if (anatomy != null && anatomy.OrganNames.TryGetValue(category, out var name))
            return name.Id;

        return null;
    }

    private float GetRejection(EntityUid organ)
    {
        return CompOrNull<ADTOrganRejectionComponent>(organ)?.Progress ?? 0f;
    }

    private List<SurgeryConsoleOrgan> GetOrgans(EntityUid patient, out bool heartStopped)
    {
        var result = new List<SurgeryConsoleOrgan>();
        TryComp<OrganFunctionsComponent>(patient, out var functions);
        TryComp<ADTSurgicalAnatomyComponent>(patient, out var anatomy);
        heartStopped = functions?.HeartAttackStart != null;

        foreach (var organ in _body.EnumerateOrgans<OrganHealthComponent>(patient))
        {
            if (organ.Comp1.Category is not { } category)
                continue;

            var health = organ.Comp2;
            result.Add(new SurgeryConsoleOrgan(category.Id, health.Damage / health.MaxDamage, health.Stage, health.Kind == OrganKind.Robotic, false, GetRejection(organ.Owner), GetOrganName(anatomy, category)));
        }

        foreach (var limb in _body.EnumerateOrgans<LimbOrganComponent>(patient))
        {
            if (limb.Comp1.Category is not { } category)
                continue;

            var rejection = GetRejection(limb.Owner);
            var robotic = _roboticPart.IsRobotic(limb.Owner);
            if (robotic || rejection > 0f)
                result.Add(new SurgeryConsoleOrgan(category.Id, 0f, OrganStage.Healthy, robotic, false, rejection));
        }

        if (functions != null)
        {
            foreach (var category in functions.ExpectedCategories)
            {
                var missing = _organHealth.CountMissing(patient, category);
                for (var i = 0; i < missing; i++)
                {
                    result.Add(new SurgeryConsoleOrgan(category.Id, 1f, OrganStage.Failing, false, true, Name: GetOrganName(anatomy, category)));
                }
            }
        }

        return result;
    }
}
