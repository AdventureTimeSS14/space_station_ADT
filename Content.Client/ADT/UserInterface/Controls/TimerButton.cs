using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.ADT.UserInterface.Controls;

public sealed class TimerButton : Button
{
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly string _label;
    private readonly TimeSpan _endTime;
    private readonly bool _timed;

    public TimerButton(string label, TimeSpan time)
    {
        IoCManager.InjectDependencies(this);
        _label = label;
        _timed = time != TimeSpan.Zero;
        _endTime = _timing.RealTime + time;
        Text = label;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!_timed || Disabled)
            return;

        var left = _endTime - _timing.RealTime;
        if (left <= TimeSpan.Zero)
        {
            Disabled = true;
            Text = _label;
            return;
        }

        var display = left.ToString(@"ss\:fff");
        Text = _label != string.Empty ? $"{_label} ({display})" : display;
    }
}
