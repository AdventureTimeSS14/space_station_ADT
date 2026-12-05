using System;
using System.Numerics;
using Content.Shared.ADT.Chat;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.ADT.UI.Chat.Controls;

public sealed class AnnouncementChatOutput : Control
{
    private readonly BoxContainer _messages;
    private readonly FollowingScrollContainer _scroll;
    private readonly Button _scrollDownButton;
    private const int MessagesPerBlock = 32;
    private FormattedMessage _blockMessage = new();
    private RichTextLabel? _blockLabel;
    private Type[]? _blockTags;
    private int _blockCount;
    private bool _showScrollDownButton;

    public bool ShowScrollDownButton
    {
        get => _showScrollDownButton;
        set
        {
            _showScrollDownButton = value;
            UpdateScrollButton();
        }
    }

    public AnnouncementChatOutput()
    {
        MouseFilter = MouseFilterMode.Pass;
        _messages = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 0,
            HorizontalExpand = true,
        };
        _scroll = new FollowingScrollContainer(_messages);
        _scroll.OnScrolled += UpdateScrollButton;
        AddChild(_scroll);
        _scrollDownButton = new Button
        {
            StyleClasses = { OutputPanel.StyleClassOutputPanelScrollDownButton },
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Bottom,
            MaxWidth = 300,
            Visible = false,
            Text = $"⬇    {Loc.GetString("output-panel-scroll-down-button-text")}    ⬇",
        };
        _scrollDownButton.OnPressed += _ => ScrollToBottom();
        AddChild(_scrollDownButton);
    }

    public void Clear()
    {
        _messages.RemoveAllChildren();
        _blockLabel = null;
        _blockCount = 0;
        ScrollToBottom();
    }

    public void AddMessage(FormattedMessage message, Type[]? tagsAllowed = null)
    {
        if (_blockLabel == null || _blockCount >= MessagesPerBlock || !ReferenceEquals(_blockTags, tagsAllowed))
        {
            _blockMessage = new FormattedMessage();
            _blockCount = 0;
            _blockTags = tagsAllowed;
            _blockLabel = new RichTextLabel
            {
                HorizontalExpand = true,
                VerticalAlignment = VAlignment.Top,
            };
            _messages.AddChild(_blockLabel);
        }

        if (_blockCount > 0)
            _blockMessage.PushNewline();
        _blockMessage.AddMessage(message);
        _blockCount++;
        _blockLabel.SetMessage(_blockMessage, tagsAllowed);
    }

    public void AddAnnouncement(AnnouncementData announcement, string message)
    {
        AddAnnouncement(announcement, FormattedMessage.FromUnformatted(message));
    }

    public void AddAnnouncement(AnnouncementData announcement, FormattedMessage message)
    {
        _blockLabel = null;
        _blockCount = 0;
        _messages.AddChild(new AnnouncementCard(announcement, message));
    }

    public void ScrollToBottom()
    {
        _scroll.FollowToBottom();
        _scroll.InvalidateArrange();
        UpdateScrollButton();
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        UpdateScrollButton();
        return size;
    }

    private void UpdateScrollButton()
    {
        if (_scrollDownButton != null)
            _scrollDownButton.Visible = _showScrollDownButton && !_scroll.Following;
    }

    private sealed class FollowingScrollContainer : ScrollContainer
    {
        private const float ScrollTolerance = 1f;
        private readonly Control _content;
        private bool _following = true;
        private bool _forceFollow;
        private float _previousMaxScroll;
        private bool _hasPreviousLayout;

        public bool Following
        {
            get => _following;
            private set => _following = value;
        }

        public FollowingScrollContainer(Control content)
        {
            _content = content;
            HScrollEnabled = false;
            ReserveScrollbarSpace = true;
            AddChild(content);
            OnScrolled += () => Following = VScrollTarget >= Math.Max(0, _content.Height - Height) - ScrollTolerance;
        }

        public void FollowToBottom()
        {
            Following = true;
            _forceFollow = true;
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            if (Following && !_forceFollow && _hasPreviousLayout &&
                VScrollTarget < _previousMaxScroll - ScrollTolerance)
            {
                Following = false;
            }

            _forceFollow = false;
            var size = base.ArrangeOverride(finalSize);
            if (Following)
            {
                var previousScroll = VScroll;
                VScroll = Math.Max(0, _content.DesiredSize.Y - finalSize.Y);
                if (VScroll != previousScroll)
                    size = base.ArrangeOverride(finalSize);
            }

            _previousMaxScroll = Math.Max(0, _content.Height - finalSize.Y);
            _hasPreviousLayout = true;
            return size;
        }
    }
}
