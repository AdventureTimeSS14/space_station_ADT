using System.Globalization;
using System.Text;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Silicons.StationAiOverhaul;

public sealed class StationAiOverclockBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private readonly Label _status = new();
    private readonly Label _history = new();
    private readonly Label _power = new();
    private readonly BoxContainer _settings = new() { Orientation = BoxContainer.LayoutOrientation.Vertical };
    private readonly FloatSpinBox _speed = new(StationAiOverclock.SpeedStep, StationAiOverclock.Precision)
        { IsValid = StationAiOverclock.IsValidSpeed };
    private readonly FloatSpinBox _multiplier = new(StationAiOverclock.MultiplierStep, StationAiOverclock.Precision)
        { IsValid = StationAiOverclock.IsValidMultiplier };
    private readonly Button _run = new();
    private StationAiOverclockState _state = new();

    protected override void Open()
    {
        base.Open();
        var window = this.CreateWindow<DefaultWindow>();
        window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        var body = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, MinWidth = 340 };
        body.AddChild(_status);
        _settings.AddChild(new Label { Text = Loc.GetString("adt-ai-overclock-frequency",
            ("min", StationAiOverclock.MinSpeed.ToString(CultureInfo.InvariantCulture)),
            ("max", StationAiOverclock.MaxSpeed.ToString(CultureInfo.InvariantCulture))) });
        _settings.AddChild(_speed);
        _settings.AddChild(_power);
        _settings.AddChild(_multiplier);
        body.AddChild(_settings);
        body.AddChild(_run);
        body.AddChild(_history);
        window.Contents.AddChild(body);
        _multiplier.OnValueChanged += _ => UpdatePower();
        _run.OnPressed += _ =>
        {
            if (_state.Cpu is { } cpu)
                SendMessage(new StationAiOverclockMessage(cpu, _speed.Value, _multiplier.Value, _state.Running));
        };
        UpdateState(_state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not StationAiOverclockState hardware)
            return;

        _state = hardware;
        _settings.Visible = hardware.Cpu != null && !hardware.Running;
        _run.Visible = hardware.Cpu != null;
        _history.Visible = hardware.History.Length > 0;
        _status.Visible = !_settings.Visible;
        if (hardware.Cpu == null)
        {
            _status.Text = Loc.GetString("adt-ai-overclock-empty");
            return;
        }

        if (hardware.Running)
            _status.Text = Loc.GetString("adt-ai-overclock-running", ("cpu", hardware.Speed), ("multiplier", hardware.Multiplier));
        _run.Text = hardware.Running ? Loc.GetString("adt-ai-overclock-stop")
            : Loc.GetString("adt-ai-overclock-test", ("seconds", MathF.Round(hardware.TestSeconds, 2)));
        _speed.Value = hardware.Speed;
        _multiplier.Value = hardware.Multiplier;
        UpdatePower();
        var history = new StringBuilder();
        foreach (var attempt in hardware.History)
        {
            var result = attempt.Result switch
            {
                StationAiOverclockResult.Stable => "adt-ai-overclock-stable",
                StationAiOverclockResult.ExcessPower => "adt-ai-overclock-power-failed",
                _ => "adt-ai-overclock-speed-failed",
            };
            if (history.Length > 0)
                history.Append('\n');
            history.Append(Loc.GetString("adt-ai-overclock-history", ("cpu", attempt.Speed),
                ("multiplier", attempt.Multiplier), ("result", Loc.GetString(result))));
        }
        _history.Text = history.ToString();
    }

    private void UpdatePower()
    {
        _power.Text = Loc.GetString("adt-ai-overclock-power",
            ("min", StationAiOverclock.MinMultiplier.ToString(CultureInfo.InvariantCulture)),
            ("max", StationAiOverclock.MaxMultiplier.ToString(CultureInfo.InvariantCulture)),
            ("watts", Math.Round(_state.BasePower * _multiplier.Value, StationAiOverclock.Precision)));
    }
}
