using Content.Shared.ADT.Drawing;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Client.ADT.Drawing;

public sealed class PaintingWhitelistManager : IPaintingWhitelistManager
{
    [Dependency] private INetManager _net = default!;

    private bool _allowed;

    public void Initialize()
    {
        _net.RegisterNetMessage<MsgPaintingWhitelist>(OnWhitelist);
    }

    public bool IsAllowed(ICommonSession session)
    {
        return _allowed;
    }

    private void OnWhitelist(MsgPaintingWhitelist message)
    {
        _allowed = message.Allowed;
    }
}
