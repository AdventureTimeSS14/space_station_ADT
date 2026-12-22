using Content.Server.Antag;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Mind;
using Content.Server.Store.Systems;
using Content.Server.Station.Components;
using Content.Server.Objectives;
using Content.Server.Objectives.Components;
using Content.Server.Roles;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.Heretic;
using Content.Shared.Mind;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Roles;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.GameObjects;
using System.Text;

namespace Content.Server.GameTicking.Rules;

public sealed partial class HereticRuleSystem : GameRuleSystem<HereticRuleComponent>
{
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private ObjectivesSystem _objective = default!;
    [Dependency] private SharedUserInterfaceSystem _userInterfaceSystem = default!;
    [Dependency] private StoreSystem _store = default!;


    public readonly SoundSpecifier BriefingSound = new SoundPathSpecifier("/Audio/ADT/Heretic/Ambience/Antag/Heretic/heretic_gain.ogg");

    public static readonly SoundSpecifier BriefingSoundIntense =
        new SoundPathSpecifier("/Audio/ADT/Heretic/Ambience/Antag/Heretic/heretic_gain_intense.ogg");

    public readonly ProtoId<NpcFactionPrototype> HereticFactionId = "Heretic";

    public readonly ProtoId<NpcFactionPrototype> NanotrasenFactionId = "NanoTrasen";

    public readonly ProtoId<CurrencyPrototype> Currency = "KnowledgePoint";

    static EntProtoId _mindRole = "MindRoleHeretic";

    public const int InfluencesPerHeretic = 3;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagSelect);
        SubscribeLocalEvent<HereticRuleComponent, ObjectivesTextPrependEvent>(OnTextPrepend);
    }

    private void OnAntagSelect(Entity<HereticRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        TryMakeHeretic(args.EntityUid, ent.Comp);

        if (!TryGetRandomStation(out var station))
            return;

        var grid = GetStationMainGrid(Comp<StationDataComponent>(station.Value));

        if (grid == null)
            return;

        for (int i = 0; i < InfluencesPerHeretic; i++)
            if (TryFindRandomTile(out var _, out var _, out var _, out var coords))
                Spawn("EldritchInfluence", coords);
    }

    public bool TryMakeHeretic(EntityUid target, HereticRuleComponent rule)
    {
        if (!_mind.TryGetMind(target, out var mindId, out var mind))
            return false;

        if (!_role.MindHasRole<HereticRoleComponent>(mindId))
            _role.MindAddRole(mindId, _mindRole.Id, mind, true);

        // briefing
        if (HasComp<MetaDataComponent>(target))
        {
            _antag.SendBriefing(target, Loc.GetString("heretic-role-greeting-fluff"), Color.MediumPurple, null);
            _antag.SendBriefing(target, Loc.GetString("heretic-role-greeting"), Color.Red, BriefingSound);

        }
        _npcFaction.RemoveFaction(target, NanotrasenFactionId, false);
        _npcFaction.AddFaction(target, HereticFactionId);

        EnsureComp<HereticComponent>(mindId);
        RemComp<ADTCursedComponent>(target);
        EnsureComp<HolyAffectedComponent>(target);
        // add store
        var store = EnsureComp<StoreComponent>(mindId);
        foreach (var category in rule.StoreCategories)
            store.Categories.Add(category);
        store.CurrencyWhitelist.Add(Currency);
        store.Balance.Add(Currency, 2);
        _store.RefreshAllListings(store);

        _userInterfaceSystem.SetUi(mindId, StoreUiKey.Key, new InterfaceData("StoreBoundUserInterface", -1));
        _userInterfaceSystem.SetUi(mindId, HereticLivingHeartKey.Key, new InterfaceData("LivingHeartMenuBoundUserInterface", -1));

        _store.UpdateUserInterface(target, mindId, store);

        rule.Minds.Add(mindId);

        return true;
    }

    public void OnTextPrepend(Entity<HereticRuleComponent> ent, ref ObjectivesTextPrependEvent args)
    {
        var sb = new StringBuilder();

        var mostKnowledge = 0;
        var mostKnowledgeName = string.Empty;

        var query = EntityQueryEnumerator<HereticComponent, MindComponent>();
        while (query.MoveNext(out var mindId, out var heretic, out var mind))
        {
            var baseName = mind.CharacterName
                ?? (mind.OwnedEntity is { } owned && Exists(owned) ? Name(owned) : Loc.GetString("heretic-roundend-name"));
            var name = _objective.GetTitle((mindId, mind), baseName);

            var researched = heretic.LearnedKnowledge.Count;
            if (_mind.TryGetObjectiveComp<HereticKnowledgeConditionComponent>(mindId, out var objective, mind))
                researched = Math.Max(researched, (int) objective.Researched);

            if (researched > mostKnowledge || string.IsNullOrEmpty(mostKnowledgeName))
            {
                mostKnowledge = researched;
                mostKnowledgeName = name;
            }

            var pathName = !string.IsNullOrEmpty(heretic.CurrentPath)
                && Loc.TryGetString($"store-heretic-path-{heretic.CurrentPath.ToLowerInvariant()}", out var locPath)
                    ? locPath
                    : Loc.GetString("roundend-heretic-no-path");

            var stage = Math.Min(heretic.PathStage, 9);
            var key = heretic.Ascended
                ? "roundend-prepend-heretic-ascension-success"
                : "roundend-prepend-heretic-ascension-fail";

            sb.AppendLine(Loc.GetString(key,
                ("name", name),
                ("path", pathName),
                ("stage", stage)));
        }

        if (!string.IsNullOrEmpty(mostKnowledgeName))
        {
            sb.AppendLine();
            sb.AppendLine(Loc.GetString("roundend-prepend-heretic-knowledge-named",
                ("name", mostKnowledgeName),
                ("number", mostKnowledge)));
        }

        args.Text = sb.ToString();
    }
}
