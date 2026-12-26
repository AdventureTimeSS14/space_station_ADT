using Robust.Shared.Player;

namespace Content.Shared.ADT.Drawing;

public interface IPaintingWhitelistManager
{
    bool IsAllowed(ICommonSession session);
}
