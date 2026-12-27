using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Drawing;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Preferences.Loadouts.Effects;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Preferences.Loadouts;

public sealed partial class PaintingWhitelistLoadoutEffect : LoadoutEffect
{
    public override bool Validate(
        HumanoidCharacterProfile profile,
        RoleLoadout loadout,
        ICommonSession? session,
        IDependencyCollection collection,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        if (session == null || collection.Resolve<IPaintingWhitelistManager>().IsAllowed(session))
        {
            reason = null;
            return true;
        }

        reason = FormattedMessage.FromUnformatted(Loc.GetString("adt-loadout-painting-whitelist-restriction"));
        return false;
    }
}
