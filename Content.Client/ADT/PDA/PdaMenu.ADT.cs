using Robust.Client.UserInterface;

namespace Content.Client.PDA;

public sealed partial class PdaMenu
{
    private Control? _page;
    private Action? _pageClosed;

    public EntityUid Pda { get; private set; }

    public void SetupPda(EntityUid pda)
    {
        Pda = pda;
        ProgramCloseButton.OnPressed += _ => ClosePage();
        ProgramView.OnChildAdded += OnProgramViewChildAdded;

        if (_entMan.TryGetComponent(pda, out PdaBorderColorComponent? border))
            SetAccentOverlays(border.AccentOverlays);
    }

    public void ShowProgram()
    {
        ToProgramView(ProgramTitle.LabelText ?? string.Empty);
    }

    public void ShowPage(Control page, string title, Action closed)
    {
        ClosePage();

        _page = page;
        _pageClosed = closed;
        ProgramView.AddChild(page);
        ToProgramView(title);
    }

    public void RemovePage(Control page)
    {
        if (_page != page)
            return;

        _page = null;
        _pageClosed = null;

        if (page.Parent == ProgramView)
            ProgramView.RemoveChild(page);

        HideProgramHeader();
        ToHomeScreen();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();
        ClosePage();
    }

    private void OnProgramViewChildAdded(Control child)
    {
        if (child != _page)
            ClosePage();
    }

    private void ClosePage()
    {
        if (_page is not { } page || _pageClosed is not { } closed)
            return;

        RemovePage(page);
        closed();
    }
}
