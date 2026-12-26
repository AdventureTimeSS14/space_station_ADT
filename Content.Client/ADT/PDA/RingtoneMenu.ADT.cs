using System.Linq;
using Robust.Client.UserInterface;

namespace Content.Client.PDA.Ringer;

public sealed partial class RingtoneMenu
{
    private PdaMenu? _pda;
    private Control? _page;

    public void EmbedInPda(EntityUid pda)
    {
        var menu = UserInterfaceManager.WindowRoot.Children
            .OfType<PdaMenu>()
            .FirstOrDefault(m => m.Pda == pda);

        if (menu == null)
            return;

        _pda = menu;
        _page = ContentsContainer.GetChild(0);
        _page.Orphan();
        _page.Margin = new Thickness(8);
        Visible = false;

        menu.ShowPage(_page, Title ?? string.Empty, Close);
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        if (_page != null)
            _pda?.RemovePage(_page);

        _pda = null;
    }
}
