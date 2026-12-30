using Content.Shared.ADT.Autopsy;
using Robust.Client.UserInterface;

namespace Content.Client.ADT.Autopsy;

public sealed class ADTAutopsyScannerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ADTAutopsyScannerWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ADTAutopsyScannerWindow>();
        _window.ClearButton.OnPressed += _ => SendMessage(new ADTAutopsyClearMessage());
        _window.PrintReportButton.OnPressed += _ => SendMessage(new ADTAutopsyPrintReportMessage());
        _window.PrintFormButton.OnPressed += _ => SendMessage(new ADTAutopsyPrintFormMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ADTAutopsyScannerBuiState scannerState)
            _window?.SetReport(scannerState.Report);
    }
}
