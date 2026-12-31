using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;

namespace Content.Client.ADT.Medical.CrewMonitoring;

public sealed partial class ADTCrewMonitoringWindow
{
    public Action<NetEntity, bool>? OnAiWatch;

    internal void UpdateAiWatch(StationAiSensorDisplayComponent? display)
    {
        foreach (var child in SensorsTable.Children)
        {
            if (child is ADTCrewMonitoringButton button)
                button.Watch?.Update(this, display);
        }
    }

    internal sealed class WatchRow(BoxContainer row, NetEntity target)
    {
        private Button? _camera;
        private Button? _health;

        public void Update(ADTCrewMonitoringWindow window, StationAiSensorDisplayComponent? display)
        {
            UpdateButton(window, ref _camera, false, display?.CanTrack == true ? display.Tracked : null);
            UpdateButton(window, ref _health, true, display?.CanWatchHealth == true ? display.Patients : null);
        }

        private void UpdateButton(ADTCrewMonitoringWindow window, ref Button? button, bool medical, List<NetEntity>? watched)
        {
            if (watched == null)
            {
                if (button != null)
                    button.Visible = false;
                return;
            }

            button ??= CreateButton(window, medical);
            button.Visible = true;
            button.Pressed = watched.Contains(target);
        }

        private Button CreateButton(ADTCrewMonitoringWindow window, bool medical)
        {
            var button = new Button
            {
                Text = Loc.GetString(medical ? "adt-ai-watch-health" : "adt-ai-watch-camera"),
                ToolTip = Loc.GetString(medical ? "adt-ai-watch-health-hint" : "adt-ai-watch-camera-hint"),
                Margin = new Thickness(4, 0, 0, 0),
            };
            button.OnPressed += _ => window.OnAiWatch?.Invoke(target, medical);
            row.AddChild(button);
            return button;
        }
    }
}
