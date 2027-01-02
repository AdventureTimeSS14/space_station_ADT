using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;

namespace Content.Client.ADT.Medical.CrewMonitoring;

public sealed partial class ADTCrewMonitoringWindow
{
    public Action<NetEntity>? OnAiWatch;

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
        private Button? _health;

        public void Update(ADTCrewMonitoringWindow window, StationAiSensorDisplayComponent? display)
        {
            if (display is not { CanWatchHealth: true })
            {
                if (_health != null)
                    _health.Visible = false;
                return;
            }

            _health ??= CreateButton(window);
            _health.Visible = true;
            _health.Pressed = display.Patients.Contains(target);
        }

        private Button CreateButton(ADTCrewMonitoringWindow window)
        {
            var button = new Button
            {
                Text = Loc.GetString("adt-ai-watch-health"),
                ToolTip = Loc.GetString("adt-ai-watch-health-hint"),
                Margin = new Thickness(4, 0, 0, 0),
            };
            button.OnPressed += _ => window.OnAiWatch?.Invoke(target);
            row.AddChild(button);
            return button;
        }
    }
}
