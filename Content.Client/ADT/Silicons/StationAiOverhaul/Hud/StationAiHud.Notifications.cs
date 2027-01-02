using Content.Client.ADT.Silicons.StationAiOverhaul.UI;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed partial class StationAiHud
{
    private const int VisibleNoticeLimit = 3;
    private const int QueuedNoticeLimit = 32;
    private const float NoticeLifetime = 4.8f;
    private const float NoticeEnterTime = .18f;
    private const float NoticeLeaveTime = .45f;
    private readonly List<(PanelContainer Panel, string Text, float Age, float Height)> _notifications = [];
    private readonly Queue<(string Text, bool Warning)> _queuedNotifications = new();

    public void ClearNotifications()
    {
        foreach (var notice in _notifications)
            notice.Panel.Dispose();
        _notifications.Clear();
        _queuedNotifications.Clear();
    }

    public void Notify(string text, bool warning = false)
    {
        if (_notifications.Exists(n => n.Text == text) || _queuedNotifications.Contains((text, warning)))
            return;
        if (_notifications.Count >= VisibleNoticeLimit)
        {
            while (_queuedNotifications.Count >= QueuedNoticeLimit)
                _queuedNotifications.Dequeue();
            _queuedNotifications.Enqueue((text, warning));
            return;
        }
        AddNotice(text, warning);
    }

    private void AddNotice(string text, bool warning)
    {
        var panel = new PanelContainer
        {
            MouseFilter = MouseFilterMode.Ignore,
            RectClipContent = true,
            Modulate = Color.White.WithAlpha(0),
            Margin = new Thickness(14, 0, 0, 0),
            PanelOverride = new StyleBoxFlat(AiProjectsStyle.Surface)
            {
                BorderColor = warning ? AiProjectsStyle.Warning : AiProjectsStyle.Border,
                BorderThickness = new Thickness(1),
            },
        };
        var label = new RichTextLabel { Margin = new Thickness(10, 8), MouseFilter = MouseFilterMode.Ignore };
        label.SetMessage(text, warning ? AiProjectsStyle.Warning : AiProjectsStyle.Text);
        panel.AddChild(label);
        AiProjectsStyle.Apply(panel);
        Notifications.AddChild(panel);
        _notifications.Add((panel, text, 0, 0));
    }

    public void AdvanceNotifications(float frameTime)
    {
        for (var i = _notifications.Count - 1; i >= 0; i--)
        {
            var (panel, text, previousAge, height) = _notifications[i];
            var age = previousAge + frameTime;
            if (age >= NoticeLifetime)
            {
                panel.Dispose();
                _notifications.RemoveAt(i);
                continue;
            }
            if (previousAge < NoticeLifetime - NoticeLeaveTime && panel.Height > 0)
                height = panel.Height;
            var enter = Math.Clamp(age / NoticeEnterTime, 0, 1);
            var leave = Math.Clamp((NoticeLifetime - age) / NoticeLeaveTime, 0, 1);
            panel.Modulate = Color.White.WithAlpha(enter * leave);
            panel.Margin = new Thickness((1 - enter) * 14, 0, 0, 0);
            if (height > 0 && leave < 1)
                panel.MaxHeight = height * leave;
            _notifications[i] = (panel, text, age, height);
        }
        while (_notifications.Count < VisibleNoticeLimit && _queuedNotifications.TryDequeue(out var notice))
            AddNotice(notice.Text, notice.Warning);
    }
}
