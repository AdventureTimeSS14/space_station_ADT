using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Arena.UI;

[UsedImplicitly]
public sealed class ADTArenaTvBoundUserInterface : BoundUserInterface
{
    private ADTArenaTvWindow? _window;

    public ADTArenaTvBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ADTArenaTvWindow>();
        _window.SetTv(Owner);
    }
}
