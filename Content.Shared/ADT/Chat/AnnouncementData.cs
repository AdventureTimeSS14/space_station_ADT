using Robust.Shared.Maths;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Chat;

[Serializable, NetSerializable]
public enum AnnouncementStyle
{
    Station,
    CentCom,
    Event,
    Priority,
    Syndicate,
    Silicon,
    Custom
}

[Serializable, NetSerializable]
public sealed class AnnouncementData
{
    public AnnouncementStyle Style;
    public string Source;
    public string? Title;
    public string? Badge;
    public Color? AccentColor;

    public AnnouncementData(
        AnnouncementStyle style,
        string source,
        string? title = null,
        string? badge = null,
        Color? accentColor = null)
    {
        Style = style;
        Source = source;
        Title = title;
        Badge = badge;
        AccentColor = accentColor;
    }
}
