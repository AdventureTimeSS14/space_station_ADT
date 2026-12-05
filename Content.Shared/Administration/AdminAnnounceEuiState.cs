using Content.Shared.Eui;
using Content.Shared.ADT.Chat; // ADT-Tweak
using Robust.Shared.Serialization;

namespace Content.Shared.Administration
{
    public enum AdminAnnounceType
    {
        Station,
        Server,
    }

    [Serializable, NetSerializable]
    public sealed class AdminAnnounceEuiState : EuiStateBase
    {
    }

    public static class AdminAnnounceEuiMsg
    {
        [Serializable, NetSerializable]
        public sealed class DoAnnounce : EuiMessageBase
        {
            public bool CloseAfter;
            public string Announcer = default!;
            public string Announcement = default!;
            public AdminAnnounceType AnnounceType;
            // ADT-Tweak start: Announcement appearance
            public AnnouncementStyle AnnouncementStyle;
            public string? AnnouncementTitle;
            public Color? AnnouncementColor;

            public DoAnnounce(
                AnnouncementStyle announcementStyle = AnnouncementStyle.CentCom,
                string? announcementTitle = null,
                Color? announcementColor = null)
            {
                AnnouncementStyle = announcementStyle;
                AnnouncementTitle = announcementTitle;
                AnnouncementColor = announcementColor;
            }
            // ADT-Tweak end
        }
    }
}
