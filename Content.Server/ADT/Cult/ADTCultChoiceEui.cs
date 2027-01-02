using Content.Server.EUI;
using Content.Shared.ADT.Cult;
using Content.Shared.Eui;

namespace Content.Server.ADT.Cult;

public sealed class ADTCultChoiceEui : BaseEui
{
    private readonly string _title;
    private readonly string _text;
    private Action<bool>? _callback;

    public ADTCultChoiceEui(string title, string text, Action<bool> callback)
    {
        _title = title;
        _text = text;
        _callback = callback;
    }

    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        return new ADTCultChoiceEuiState(_title, _text);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not ADTCultChoiceEuiMessage choice)
            return;

        Resolve(choice.Accepted);
        Close();
    }

    public override void Closed()
    {
        base.Closed();
        Resolve(false);
    }

    private void Resolve(bool accepted)
    {
        var callback = _callback;
        _callback = null;
        callback?.Invoke(accepted);
    }
}
