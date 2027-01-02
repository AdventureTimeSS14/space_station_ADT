using Content.Client.ADT.Popups;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Popups;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed partial class StationAiHudSystem
{
    private const int MaxPendingNotices = 32;
    private readonly Queue<(NetEntity Brain, string Message, bool Warning, TimeSpan Expires)> _pendingNotices = new();

    private void InitializeNotices()
    {
        SubscribeLocalEvent<PopupMessageEvent>(OnPopupNotice);
        SubscribeNetworkEvent<StationAiHudNoticeEvent>(OnHudNotice);
    }

    private void OnPopupNotice(ref PopupMessageEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = TryNotify(args.Message, args.Type is
            PopupType.SmallCaution or PopupType.MediumCaution or PopupType.LargeCaution);
    }

    private void OnHudNotice(StationAiHudNoticeEvent args)
    {
        if (_player.LocalEntity is { } local && GetNetEntity(local) == args.Brain)
            TryNotify(args.Message, args.Warning);
    }

    public bool TryNotify(string message, bool warning = false)
    {
        if (!ShouldUseHud || string.IsNullOrWhiteSpace(message))
            return false;

        if (_hud is { Disposed: false })
        {
            _hud.Notify(message, warning);
            return true;
        }

        while (_pendingNotices.Count >= MaxPendingNotices)
            _pendingNotices.Dequeue();
        _pendingNotices.Enqueue((GetNetEntity(_player.LocalEntity!.Value), message, warning,
            _timing.RealTime + TimeSpan.FromSeconds(5)));
        return true;
    }

    private void FlushNotices()
    {
        if (_hud == null || _player.LocalEntity is not { } local)
            return;

        var brain = GetNetEntity(local);
        while (_pendingNotices.TryDequeue(out var notice))
        {
            if (notice.Brain == brain && notice.Expires > _timing.RealTime)
                _hud.Notify(notice.Message, notice.Warning);
        }
    }

    private void ClearNotices() => _pendingNotices.Clear();
}
