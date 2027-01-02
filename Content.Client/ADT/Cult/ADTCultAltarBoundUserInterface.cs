using Content.Shared.ADT.Cult;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Cult;

[UsedImplicitly]
public sealed class ADTCultAltarBoundUserInterface : BoundUserInterface
{
    private ADTCultAltarWindow? _window;

    public ADTCultAltarBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ADTCultAltarWindow>();
        _window.OnRite += rite => SendMessage(new ADTCultAltarRiteMessage(rite));
        _window.OnSect += (sect, custom) => SendMessage(new ADTCultAltarSectMessage(sect, custom));

        if (State is ADTCultAltarState state)
            _window.Update(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ADTCultAltarState altar)
            _window?.Update(altar);
    }
}
