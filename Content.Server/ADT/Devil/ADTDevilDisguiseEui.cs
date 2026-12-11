using Content.Server.EUI;
using Content.Shared.ADT.Devil;
using Content.Shared.Eui;

namespace Content.Server.ADT.Devil;

public sealed class ADTDevilDisguiseEui(ADTDevilSystem devil, EntityUid author) : BaseEui
{
    public override EuiStateBase GetNewState() => new DevilDisguiseState(devil.GetDisguiseTargets(author));

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);
        if (IsShutDown || Player.AttachedEntity != author || msg is not DevilDisguiseChoose choice)
            return;

        if (devil.TryDisguise(author, choice.Target))
            Close();
        else
            StateDirty();
    }
}
