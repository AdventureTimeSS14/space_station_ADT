using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.ADT.Cult;
using Content.Shared.Database;
using Content.Shared.Mind.Components;
using Content.Shared.Verbs;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

public sealed class ADTCultAdminSystem : EntitySystem
{
    [Dependency] private ADTCultSystem _cult = default!;
    [Dependency] private IAdminManager _admin = default!;

    private const int ResourceStep = 1000;

    private static readonly SpriteSpecifier CultistIcon = new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/tome.rsi"), "icon");
    private static readonly SpriteSpecifier LeaderIcon = new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/strange_tome.rsi"), "icon");
    private static readonly SpriteSpecifier ResourceIcon = new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Cult/structures.rsi"), "altar_blood");

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetVerbsEvent<Verb>>(OnGetVerbs);
    }

    private void OnGetVerbs(GetVerbsEvent<Verb> args)
    {
        if (!TryComp<ActorComponent>(args.User, out var actor) || !_admin.HasAdminFlag(actor.PlayerSession, AdminFlags.Fun))
            return;

        var target = args.Target;

        if (TryComp<ADTCultTechTableComponent>(target, out var table) && table.Current != null)
            args.Verbs.Add(CreateVerb("adt-cult-admin-research", VerbCategory.Tricks, ResourceIcon, () => table.EndTime = TimeSpan.Zero));

        if (!HasComp<MindContainerComponent>(target))
            return;

        if (!_cult.IsCultist(target))
        {
            args.Verbs.Add(CreateVerb("adt-cult-admin-cultist", VerbCategory.Antag, CultistIcon, () => _cult.MakeCultist(target, false, true)));
            args.Verbs.Add(CreateVerb("adt-cult-admin-leader", VerbCategory.Antag, LeaderIcon, () => _cult.MakeCultist(target, true, true)));
            return;
        }

        args.Verbs.Add(CreateVerb("adt-cult-admin-remove", VerbCategory.Antag, CultistIcon, () => _cult.Deconvert(target)));
        args.Verbs.Add(CreateVerb("adt-cult-admin-narsie", VerbCategory.Tricks, LeaderIcon, () => _cult.ForceNarsieObjective(_cult.EnsureCult())));
        args.Verbs.Add(CreateVerb("adt-cult-admin-resources", VerbCategory.Tricks, ResourceIcon, () =>
        {
            var cult = _cult.EnsureCult();
            _cult.AdjustFavor(cult, ResourceStep);
            _cult.AdjustPiety(cult, ResourceStep);
        }));
    }

    private Verb CreateVerb(string text, VerbCategory category, SpriteSpecifier icon, Action action)
    {
        return new Verb
        {
            Text = Loc.GetString(text),
            Category = category,
            Icon = icon,
            Act = action,
            Impact = LogImpact.High,
        };
    }
}
