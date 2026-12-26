using Content.Shared.Administration;
using Content.Shared.Administration.Managers;
using Content.Shared.Cloning;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Verbs;

namespace Content.Shared.ADT.Administration;

public sealed class ADTAdminCopyHeldItemSystem : EntitySystem
{
    [Dependency] private ISharedAdminManager _admin = default!;
    [Dependency] private SharedCloningSystem _cloning = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetVerbsEvent<Verb>>(OnGetVerbs);
    }

    private void OnGetVerbs(GetVerbsEvent<Verb> args)
    {
        if (!CanCopy(args.User) || !_hands.TryGetActiveItem(args.Target, out _))
            return;

        var user = args.User;
        var target = args.Target;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("admin-player-actions-copy-held-item"),
            Category = VerbCategory.Admin,
            Impact = LogImpact.Medium,
            Act = () => CopyHeldItem(user, target),
        });
    }

    private bool CanCopy(EntityUid user)
    {
        return _admin.HasAdminFlag(user, AdminFlags.Spawn);
    }

    private void CopyHeldItem(EntityUid user, EntityUid target)
    {
        if (!CanCopy(user) || !_hands.TryGetActiveItem(target, out var item))
            return;

        if (_cloning.CopyItem(item.Value, Transform(user).Coordinates) is not { } copy)
            return;

        _hands.TryPickupAnyHand(user, copy, checkActionBlocker: false, animate: false);
    }
}
