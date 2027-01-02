using Content.Shared.Silicons.StationAi;

namespace Content.Client.Silicons.StationAi;

public sealed partial class StationAiFixerConsoleWindow
{
    private void InitializeLawReset()
    {
        ResetLawsButton.OnButtonDown += _ => OnSendStationAiFixerConsoleMessage(StationAiFixerConsoleAction.ResetLaws);
        ResetLawsButton.Label.HorizontalAlignment = HAlignment.Left;
        ResetLawsButton.Label.Margin = new Thickness(40, 0, 0, 0);
    }

    private void UpdateLawReset(Entity<StationAiFixerConsoleComponent> ent, ref Color statusColor)
    {
        var brain = _stationAiFixerConsole.GetInsertedBorgBrain(ent);
        ResetLawsButton.Disabled = ent.Comp.ActionTarget == null && brain == null;
        StationAiPortraitTexture.Visible = brain == null;
        BrainView.Visible = brain != null;
        BrainView.SetEntity(brain);

        if (brain == null)
            return;

        StationAiNameLabel.Text = GetStationAiName(brain);
        StationAiStatusLabel.Text = Loc.GetString("station-ai-fixer-console-window-brain-connected");
        statusColor = _statusColors[StationAiState.Occupied];
    }
}
