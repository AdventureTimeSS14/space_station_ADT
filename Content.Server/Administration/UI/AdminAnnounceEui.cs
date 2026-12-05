using Content.Server.Administration.Managers;
using Content.Server.Chat;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.Eui;

namespace Content.Server.Administration.UI
{
    public sealed partial class AdminAnnounceEui : BaseEui
    {
        [Dependency] private IAdminManager _adminManager = default!;
        [Dependency] private IChatManager _chatManager = default!;
        private readonly ChatSystem _chatSystem;

        public AdminAnnounceEui()
        {
            IoCManager.InjectDependencies(this);
            _chatSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<ChatSystem>();
        }

        public override void Opened()
        {
            StateDirty();
        }

        public override EuiStateBase GetNewState()
        {
            return new AdminAnnounceEuiState();
        }

        public override void HandleMessage(EuiMessageBase msg)
        {
            base.HandleMessage(msg);

            switch (msg)
            {
                case AdminAnnounceEuiMsg.DoAnnounce doAnnounce:
                    if (!_adminManager.HasAdminFlag(Player, AdminFlags.Admin))
                    {
                        Close();
                        break;
                    }

                    // ADT-Tweak start: Announcement appearance
                    if (string.IsNullOrWhiteSpace(doAnnounce.Announcement))
                        break;
                    // ADT-Tweak end

                    switch (doAnnounce.AnnounceType)
                    {
                        case AdminAnnounceType.Server:
                            _chatManager.DispatchServerAnnouncement(doAnnounce.Announcement);
                            break;
                        // TODO: Per-station announcement support
                        case AdminAnnounceType.Station:
                            // ADT-Tweak start: Announcement appearance
                            if (!Enum.IsDefined(doAnnounce.AnnouncementStyle)
                                || doAnnounce.AnnouncementColor is { A: not 1f })
                                break;

                            _chatSystem.DispatchGlobalAnnouncement(
                                doAnnounce.Announcement,
                                doAnnounce.Announcer,
                                colorOverride: doAnnounce.AnnouncementColor,
                                announcementStyle: doAnnounce.AnnouncementStyle,
                                announcementTitle: doAnnounce.AnnouncementTitle);
                            // ADT-Tweak end
                            break;
                    }

                    StateDirty();

                    if (doAnnounce.CloseAfter)
                        Close();

                    break;
            }
        }
    }
}
