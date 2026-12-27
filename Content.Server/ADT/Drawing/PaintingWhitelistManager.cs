using System.Threading;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Drawing;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.ADT.Drawing;

public sealed class PaintingWhitelistManager : IPaintingWhitelistManager, IPostInjectInit
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private UserDbDataManager _userDb = default!;

    private readonly HashSet<NetUserId> _whitelisted = new();
    private readonly HashSet<NetUserId> _loaded = new();

    public void Initialize()
    {
        _net.RegisterNetMessage<MsgPaintingWhitelist>();
        _cfg.OnValueChanged(ADTCCVars.CanvasWhitelist, OnWhitelistToggled);
    }

    public bool IsAllowed(ICommonSession session)
    {
        return !_cfg.GetCVar(ADTCCVars.CanvasWhitelist) || _whitelisted.Contains(session.UserId);
    }

    public void SetWhitelisted(NetUserId user, bool whitelisted)
    {
        if (!_loaded.Contains(user))
            return;

        if (whitelisted)
            _whitelisted.Add(user);
        else
            _whitelisted.Remove(user);

        if (_player.TryGetSessionById(user, out var session))
            SendWhitelist(session);
    }

    private async Task LoadData(ICommonSession session, CancellationToken cancel)
    {
        var whitelisted = await _db.IsPaintingWhitelistedAsync(session.UserId.UserId);
        cancel.ThrowIfCancellationRequested();

        _loaded.Add(session.UserId);
        if (whitelisted)
            _whitelisted.Add(session.UserId);

        SendWhitelist(session);
    }

    private void OnPlayerDisconnected(ICommonSession session)
    {
        _loaded.Remove(session.UserId);
        _whitelisted.Remove(session.UserId);
    }

    private void OnWhitelistToggled(bool enabled)
    {
        foreach (var session in _player.Sessions)
        {
            if (_loaded.Contains(session.UserId))
                SendWhitelist(session);
        }
    }

    private void SendWhitelist(ICommonSession session)
    {
        var message = new MsgPaintingWhitelist
        {
            Allowed = IsAllowed(session),
        };

        _net.ServerSendMessage(message, session.Channel);
    }

    void IPostInjectInit.PostInject()
    {
        _userDb.AddOnLoadPlayer(LoadData);
        _userDb.AddOnPlayerDisconnect(OnPlayerDisconnected);
    }
}
