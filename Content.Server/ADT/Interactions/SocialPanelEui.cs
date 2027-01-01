using Content.Server.EUI;
using Content.Shared.ADT.Interactions;
using Content.Shared.Eui;

namespace Content.Server.ADT.Interactions;

public sealed class SocialPanelEui(SocialInteractionSystem system, EntityUid user, EntityUid target) : BaseEui
{
    public readonly EntityUid User = user;
    public readonly EntityUid Target = target;
    public EntityUid EmoteSource = user;
    public TimeSpan NextRefresh;
    public TimeSpan? ScheduledAt;
    public bool RefreshRequested;
    private SocialPanelState _state = new();
    private SocialPanelState _next = new();

    public override void Closed() => system.PanelClosed(this);

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);
        if (msg is SocialPanelCommand command && Player.AttachedEntity == User)
            system.HandleCommand(this, command);
    }

    public override EuiStateBase GetNewState() => _state;

    public SocialPanelState BeginRefresh()
    {
        _next.Available.Clear();
        _next.Emotes.Clear();
        _next.OwnActions.Clear();
        _next.PartnerActions.Clear();
        _next.Gestures = default;
        return _next;
    }

    public void EndRefresh()
    {
        if (_state.Blacklisted == _next.Blacklisted && _state.ReactionParts == _next.ReactionParts &&
            _state.Gestures == _next.Gestures && _state.HasSameRows(_next))
            return;

        (_state, _next) = (_next, _state);
        StateDirty();
    }
}
