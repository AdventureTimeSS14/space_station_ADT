using System.Text;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Server.Objectives;
using Content.Shared.ADT.Cult;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;

namespace Content.Server.ADT.Cult;

public sealed class ADTCultRuleSystem : GameRuleSystem<ADTCultRuleComponent>
{
    [Dependency] private ADTCultSystem _cult = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTCultRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
        SubscribeLocalEvent<ADTCultRuleComponent, ObjectivesTextPrependEvent>(OnTextPrepend);
    }

    protected override void Started(EntityUid uid, ADTCultRuleComponent comp, GameRuleComponent rule, GameRuleStartedEvent args)
    {
        base.Started(uid, comp, rule, args);

        comp.NextTick = Timing.CurTime + comp.TickInterval;
        comp.NextAnomalies = Timing.CurTime + comp.AnomalyDelay;
        comp.NextSpook = Timing.CurTime + comp.SpookDelay;
        _cult.EnsureHeaven((uid, comp));
    }

    protected override void ActiveTick(EntityUid uid, ADTCultRuleComponent comp, GameRuleComponent rule, float frameTime)
    {
        base.ActiveTick(uid, comp, rule, frameTime);

        if (Timing.CurTime < comp.NextTick)
            return;

        comp.NextTick = Timing.CurTime + comp.TickInterval;
        _cult.UpdateLeader((uid, comp));
        _cult.UpdatePassiveFavor((uid, comp));
        _cult.UpdateHeaven((uid, comp));
    }

    private void OnAntagSelected(Entity<ADTCultRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        var hasLeader = false;
        var query = EntityQueryEnumerator<ADTCultistComponent>();
        while (query.MoveNext(out _, out var cultist))
        {
            hasLeader |= cultist.Leader;
        }

        _cult.MakeCultist(args.EntityUid, !hasLeader, true);
    }

    protected override void AppendRoundEndText(EntityUid uid, ADTCultRuleComponent comp, GameRuleComponent rule, ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(uid, comp, rule, ref args);

        if (HasComp<AntagSelectionComponent>(uid) || comp.Minds.Count == 0)
            return;

        args.AddLine(Loc.GetString("adt-cult-roundend-title"));
        args.AddLine(GetSummary(comp));
    }

    private void OnTextPrepend(Entity<ADTCultRuleComponent> ent, ref ObjectivesTextPrependEvent args)
    {
        args.Text = GetSummary(ent.Comp);
    }

    private string GetSummary(ADTCultRuleComponent comp)
    {
        var sb = new StringBuilder();

        sb.AppendLine(Loc.GetString(comp.NarsieRisen ? "adt-cult-roundend-narsie" : "adt-cult-roundend-no-narsie"));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-members", ("count", comp.Minds.Count)));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-escaped", ("count", _cult.CountEscaped())));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-areas", ("count", comp.Territory.Count)));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-runes", ("count", comp.Runes.Count)));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-anomalies", ("count", comp.AnomaliesDestroyed)));
        sb.AppendLine(Loc.GetString("adt-cult-roundend-favor", ("favor", (int) comp.Favor), ("piety", (int) comp.Piety)));

        if (comp.Aspects.Count == 0)
        {
            sb.AppendLine(Loc.GetString("adt-cult-roundend-no-aspects"));
        }
        else
        {
            sb.AppendLine(Loc.GetString("adt-cult-roundend-aspects"));
            foreach (var (id, power) in comp.Aspects)
            {
                var aspect = ProtoMan.Index(id);
                sb.AppendLine(Loc.GetString("adt-cult-roundend-aspect",
                    ("aspect", Loc.GetString(aspect.Name)),
                    ("color", aspect.Color.ToHex()),
                    ("power", power)));
            }
        }

        if (comp.RiteCounts.Count > 0)
        {
            sb.AppendLine(Loc.GetString("adt-cult-roundend-rites"));
            foreach (var (id, count) in comp.RiteCounts)
            {
                sb.AppendLine(Loc.GetString("adt-cult-roundend-rite", ("rite", Loc.GetString(ProtoMan.Index(id).Name)), ("count", count)));
            }
        }

        foreach (var mindId in comp.Minds)
        {
            if (TryComp<MindComponent>(mindId, out var mind) && mind.CharacterName != null)
                sb.AppendLine(Loc.GetString("adt-cult-roundend-member", ("name", mind.CharacterName)));
        }

        return sb.ToString();
    }
}
