using System.Linq;
using Content.Server.Shuttles.Systems;
using Content.Shared.ADT.Areas;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Station.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private EmergencyShuttleSystem _emergency = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedJobSystem _job = default!;

    private void InitializeObjectives()
    {
        SubscribeLocalEvent<ADTCultObjectiveComponent, ObjectiveAfterAssignEvent>(OnObjectiveAssigned);
        SubscribeLocalEvent<ADTCultObjectiveComponent, ObjectiveGetProgressEvent>(OnObjectiveProgress);
    }

    private void EnsureObjectives(Entity<ADTCultRuleComponent> cult)
    {
        if (cult.Comp.ObjectivesPicked)
            return;

        cult.Comp.ObjectivesPicked = true;

        var options = cult.Comp.PossibleObjectives.ToList();
        var weight = 0f;

        while (weight < cult.Comp.ObjectiveWeight && options.Count > 0)
        {
            var proto = _random.PickAndTake(options);
            if (!ProtoMan.Index(proto).TryGetComponent<ADTCultObjectiveComponent>(out var objective, _factory))
                continue;

            if (!TrySetupObjective(cult, objective))
                continue;

            cult.Comp.Objectives.Add(proto);
            weight += objective.Weight;
        }
    }

    public void ForceNarsieObjective(Entity<ADTCultRuleComponent> cult)
    {
        if (HasObjective(cult, ADTCultObjectiveKind.Narsie))
            return;

        cult.Comp.Targets[ADTCultObjectiveKind.Narsie] = 1;
        cult.Comp.Objectives.Add(cult.Comp.NarsieObjective);

        foreach (var mindId in cult.Comp.Minds)
        {
            if (TryComp<MindComponent>(mindId, out var mind))
                _mind.TryAddObjective(mindId, mind, cult.Comp.NarsieObjective);
        }
    }

    private bool TrySetupObjective(Entity<ADTCultRuleComponent> cult, ADTCultObjectiveComponent objective)
    {
        var target = Math.Max(objective.Min, (int) MathF.Floor(_player.PlayerCount * objective.PlayerRatio) + objective.Extra);

        switch (objective.Kind)
        {
            case ADTCultObjectiveKind.Capture:
                if (CountCapturableAreas(cult.Comp.MinAreaTiles) < target)
                    return false;

                break;
            case ADTCultObjectiveKind.Job:
                var jobs = new Dictionary<ProtoId<JobPrototype>, int>();
                foreach (var mind in GetCrewMinds())
                {
                    if (!_job.MindTryGetJob(mind, out var job) || !job.SetPreference)
                        continue;

                    if (_job.TryGetPrimaryDepartment(job.ID, out var department) && department.ID is "Command" or "Silicon")
                        continue;

                    jobs[job.ID] = jobs.GetValueOrDefault(job.ID) + 1;
                }

                var valid = jobs.Where(pair => pair.Value >= 2).ToList();
                if (valid.Count == 0)
                    return false;

                var picked = _random.Pick(valid);
                cult.Comp.TargetJob = picked.Key;
                target = _random.Next(1, (picked.Value + 1) / 2 + 1);
                break;
            case ADTCultObjectiveKind.Sacrifice:
                var victims = GetCrewMinds()
                    .Where(mind => mind.Comp.OwnedEntity is { } owned && !IsCultist(owned) && !CanConvert(owned, out _))
                    .ToList();

                if (victims.Count == 0)
                    return false;

                cult.Comp.SacrificeTarget = _random.Pick(victims);
                break;
        }

        cult.Comp.Targets[objective.Kind] = target;
        return true;
    }

    private List<Entity<MindComponent>> GetCrewMinds()
    {
        var minds = new List<Entity<MindComponent>>();
        var query = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            if (!_mobState.IsDead(uid) && _mind.TryGetMind(uid, out var mindId, out var mind) && mind.UserId != null)
                minds.Add((mindId, mind));
        }

        return minds;
    }

    private int CountCapturableAreas(int minTiles)
    {
        var count = 0;
        var query = EntityQueryEnumerator<AreaGridComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var areas, out _))
        {
            if (!HasComp<StationMemberComponent>(uid))
                continue;

            count += areas.Areas.Values.GroupBy(area => area.Id).Count(group => group.Count() >= minTiles);
        }

        return count;
    }

    private void OnObjectiveAssigned(Entity<ADTCultObjectiveComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (!TryGetCult(out var cult))
            return;

        var count = cult.Comp.Targets.GetValueOrDefault(ent.Comp.Kind);
        var target = string.Empty;

        if (ent.Comp.Kind == ADTCultObjectiveKind.Sacrifice && TryComp<MindComponent>(cult.Comp.SacrificeTarget, out var victim))
            target = Loc.GetString("adt-cult-objective-sacrifice-target",
                ("name", victim.CharacterName ?? string.Empty),
                ("job", _job.MindTryGetJobName(cult.Comp.SacrificeTarget.Value)));

        if (ent.Comp.Kind == ADTCultObjectiveKind.Job && cult.Comp.TargetJob is { } job)
            target = ProtoMan.Index(job).LocalizedName;

        _meta.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("count", count), ("target", target)), args.Meta);

        if (ent.Comp.Description is { } description)
            _meta.SetEntityDescription(ent, Loc.GetString(description, ("count", count), ("target", target)), args.Meta);
    }

    private void OnObjectiveProgress(Entity<ADTCultObjectiveComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (!TryGetCult(out var cult))
            return;

        var target = Math.Max(1, cult.Comp.Targets.GetValueOrDefault(ent.Comp.Kind));

        switch (ent.Comp.Kind)
        {
            case ADTCultObjectiveKind.Escape:
                args.Progress = GetRatio(CountEscaped(), target);
                break;
            case ADTCultObjectiveKind.Convert:
                args.Progress = GetRatio(cult.Comp.Minds.Count, target);
                break;
            case ADTCultObjectiveKind.Survive:
                args.Progress = GetRatio(cult.Comp.Minds.Count(mind => TryComp<MindComponent>(mind, out var comp) && !_mind.IsCharacterDeadIc(comp)), target);
                break;
            case ADTCultObjectiveKind.Narsie:
                args.Progress = cult.Comp.NarsieRisen ? 1f : 0f;
                break;
            case ADTCultObjectiveKind.Capture:
                args.Progress = GetRatio(cult.Comp.Territory.Count, target);
                break;
            case ADTCultObjectiveKind.Job:
                args.Progress = GetRatio(cult.Comp.Minds.Count(mind => _job.MindTryGetJobId(mind, out var id) && id == cult.Comp.TargetJob), target);
                break;
            case ADTCultObjectiveKind.Sacrifice:
                args.Progress = IsSacrificeDone(cult) ? 1f : 0f;
                break;
        }
    }

    public int CountEscaped()
    {
        return GetMembers().Count(member => HasComp<MobStateComponent>(member) && !_mobState.IsDead(member) && _emergency.IsTargetEscaping(member));
    }

    private static float GetRatio(int current, int target)
    {
        return Math.Min(1f, current / (float) target);
    }

    public bool IsSacrificeDone(Entity<ADTCultRuleComponent> cult)
    {
        return cult.Comp.SacrificeTarget is not { } target || cult.Comp.SacrificedMinds.Contains(target) || !Exists(target);
    }

    public bool HasObjective(Entity<ADTCultRuleComponent> cult, ADTCultObjectiveKind kind)
    {
        return cult.Comp.Targets.ContainsKey(kind);
    }
}
