using System.Linq;
using System.Numerics;
using System.Reflection;
using Content.Client.Administration.UI;
using Content.Client.ADT.UI.Chat.Controls;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.ADT.Chat;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT.Chat;

[TestFixture]
[TestOf(typeof(AnnouncementCard))]
public sealed class AnnouncementCardTest : GameTest
{
    private const float LayoutTolerance = 0.5f;

    [SidedDependency(Side.Client)] private readonly IConfigurationManager _configManager = null!;
    [SidedDependency(Side.Client)] private readonly IUserInterfaceManager _uiManager = null!;

    [Test]
    public async Task AnnouncementCardsFitAndKeepTheirContentInChatOutput()
    {
        await LongMultilineTextReflowsWhenCardIsResized(false);
        await LongMultilineTextReflowsWhenCardIsResized(true);
        await LongUnbrokenTextFitsNarrowCard(false);
        await LongUnbrokenTextFitsNarrowCard(true);
        await ExplicitAndBlankLinesArePreservedInLayout();
        await MissingTitleIsHiddenWithoutLeavingLayoutSpace(null);
        await MissingTitleIsHiddenWithoutLeavingLayoutSpace("");
        await MissingTitleIsHiddenWithoutLeavingLayoutSpace(" \t ");

        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Station, "#5a8ed4", "adt-announcement-badge-station");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.CentCom, "#61a16d", "adt-announcement-badge-centcom");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Event, "#d6ae50", "adt-announcement-badge-event");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Priority, "#ff845b", "adt-announcement-badge-priority");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Syndicate, "#ff6b87", "adt-announcement-badge-syndicate");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Silicon, "#46c4c2", "adt-announcement-badge-silicon");
        await PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle.Custom, "#bcc7db", "adt-announcement-badge-custom");

        await CustomAccentOverridesEveryPresetWithoutMakingCardTransparent(0f);
        await CustomAccentOverridesEveryPresetWithoutMakingCardTransparent(0.25f);
        await CustomAccentOverridesEveryPresetWithoutMakingCardTransparent(1f);
        await UserSuppliedMarkupIsDisplayedLiterallyInEveryField();
        await AnnouncementButtonTracksSilentTextChanges();
        await AnnouncementBodyKeepsClientHighlightsWithoutAcceptingMarkup();
        await AnnouncementOutputKeepsCardBetweenRegularMessages();
    }

    private async Task LongMultilineTextReflowsWhenCardIsResized(bool russian)
    {
        await Client.WaitAssertion(() =>
        {
            var source = russian
                ? "Центральное командование научно-исследовательской станции"
                : "Central command of the deep space research station";
            var title = russian
                ? "Важная информация для всех членов экипажа станции"
                : "Important information for every member of the station crew";
            var badge = russian ? "ОБЪЯВЛЕНИЕ ДЛЯ ВСЕЙ СТАНЦИИ" : "STATION-WIDE ANNOUNCEMENT";
            var paragraph = russian
                ? "Экипажу необходимо проследовать к ближайшему безопасному отсеку. Дождитесь дальнейших указаний командования."
                : "All crew must proceed to the nearest safe department. Please await further instructions from command.";
            var body = string.Join("\n\n", Enumerable.Repeat(paragraph, 4));
            using var card = new AnnouncementCard(new AnnouncementData(AnnouncementStyle.Station, source, title, badge), body);
            var bodyLabel = card.FindControl<RichTextLabel>("BodyText");

            var wideHeight = ArrangeCard(card, 720);
            var wideBodyHeight = bodyLabel.Height;
            var narrowHeight = ArrangeCard(card, 240);
            Assert.That(narrowHeight, Is.GreaterThan(wideHeight), "A narrow card must grow vertically instead of clipping text.");
            Assert.That(bodyLabel.Height, Is.GreaterThan(wideBodyHeight), "The announcement body must actually wrap.");

            var intermediateHeight = ArrangeCard(card, 400);
            Assert.That(intermediateHeight, Is.InRange(wideHeight, narrowHeight));
            Assert.That(ArrangeCard(card, 720), Is.EqualTo(wideHeight).Within(LayoutTolerance),
                "Widening the same card must recalculate layout instead of retaining stale wrapped dimensions.");
            AssertText(bodyLabel, body);
            AssertText(card.FindControl<RichTextLabel>("TitleText"), title);
            AssertText(card.FindControl<RichTextLabel>("BadgeText"), badge);
            AssertSourceHeader(card, source);
        });
    }

    private async Task LongUnbrokenTextFitsNarrowCard(bool russian)
    {
        await Client.WaitAssertion(() =>
        {
            var text = new string(russian ? 'Ж' : 'W', 180);
            using var card = new AnnouncementCard(
                new AnnouncementData(AnnouncementStyle.Priority, text, text, text), text);

            var wideHeight = ArrangeCard(card, 720);
            var narrowHeight = ArrangeCard(card, 240);
            Assert.That(narrowHeight, Is.GreaterThan(wideHeight), "Even a word without spaces must wrap to fit the card.");
            AssertText(card.FindControl<RichTextLabel>("BodyText"), text);
            AssertText(card.FindControl<RichTextLabel>("TitleText"), text);
            AssertText(card.FindControl<RichTextLabel>("BadgeText"), text);
        });
    }

    private async Task ExplicitAndBlankLinesArePreservedInLayout()
    {
        await Client.WaitAssertion(() =>
        {
            const string multiline = "First line / Первая строка\n\nSecond line / Вторая строка\nLast line / Последняя строка";
            var announcement = new AnnouncementData(AnnouncementStyle.Station, "Command");
            using var singleLine = new AnnouncementCard(announcement, "First line / Первая строка");
            using var multipleLines = new AnnouncementCard(announcement, multiline);
            ArrangeCard(singleLine, 720);
            ArrangeCard(multipleLines, 720);

            var singleBody = singleLine.FindControl<RichTextLabel>("BodyText");
            var multipleBody = multipleLines.FindControl<RichTextLabel>("BodyText");
            Assert.That(multipleBody.Height, Is.GreaterThan(singleBody.Height * 3),
                "An explicit empty line must contribute height along with the three nonempty lines.");
            AssertText(multipleBody, multiline);
        });
    }

    private async Task MissingTitleIsHiddenWithoutLeavingLayoutSpace(string title)
    {
        await Client.WaitAssertion(() =>
        {
            using var withoutTitle = new AnnouncementCard(new AnnouncementData(AnnouncementStyle.Station, "Command"), "Body text");
            using var candidate = new AnnouncementCard(new AnnouncementData(AnnouncementStyle.Station, "Command", title), "Body text");
            using var withTitle = new AnnouncementCard(new AnnouncementData(AnnouncementStyle.Station, "Command", "Visible title"), "Body text");

            var withoutTitleHeight = ArrangeCard(withoutTitle, 240);
            var candidateHeight = ArrangeCard(candidate, 240);
            var withTitleHeight = ArrangeCard(withTitle, 240);
            Assert.That(candidate.FindControl<RichTextLabel>("TitleText").Visible, Is.False);
            Assert.That(candidateHeight, Is.EqualTo(withoutTitleHeight).Within(LayoutTolerance));
            Assert.That(candidate.FindControl<RichTextLabel>("BodyText").GlobalPosition.Y,
                Is.EqualTo(withoutTitle.FindControl<RichTextLabel>("BodyText").GlobalPosition.Y).Within(LayoutTolerance));
            Assert.That(withTitle.FindControl<RichTextLabel>("TitleText").Visible, Is.True);
            Assert.That(withTitleHeight, Is.GreaterThan(withoutTitleHeight));
            AssertText(withTitle.FindControl<RichTextLabel>("TitleText"), "Visible title");
        });
    }

    private async Task PresetHasVisiblePaletteAndLocalizedBadge(AnnouncementStyle style, string accentHex, string badgeKey)
    {
        await Client.WaitAssertion(() =>
        {
            using var card = new AnnouncementCard(new AnnouncementData(style, "Command", "Title"), "Announcement body");
            ArrangeCard(card, 240);

            var accent = Color.FromHex(accentHex);
            Assert.That(Panel(card.FindControl<PanelContainer>("Accent")).BackgroundColor, Is.EqualTo(accent));
            Assert.That(Panel(card.FindControl<PanelContainer>("TopRule")).BackgroundColor, Is.EqualTo(accent.WithAlpha(0.55f)));
            AssertVisiblePalette(card);

            var badge = Loc.GetString(badgeKey);
            Assert.That(badge, Is.Not.EqualTo(badgeKey), "The default badge must resolve to a localized label.");
            AssertText(card.FindControl<RichTextLabel>("BadgeText"), badge);
            AssertSourceHeader(card, "Command");
            AssertText(card.FindControl<RichTextLabel>("TitleText"), "Title");
            AssertText(card.FindControl<RichTextLabel>("BodyText"), "Announcement body");
        });
    }

    private async Task CustomAccentOverridesEveryPresetWithoutMakingCardTransparent(float alpha)
    {
        await Client.WaitAssertion(() =>
        {
            var requested = new Color(0.9f, 0.2f, 0.6f, alpha);
            foreach (var style in Enum.GetValues<AnnouncementStyle>())
            {
                using var preset = new AnnouncementCard(new AnnouncementData(style, "Command"), "Body text");
                using var custom = new AnnouncementCard(
                    new AnnouncementData(style, "Command", accentColor: requested), "Body text");
                ArrangeCard(custom, 240);

                Assert.That(Panel(custom.FindControl<PanelContainer>("Accent")).BackgroundColor,
                    Is.EqualTo(requested.WithAlpha(1f)), $"Custom accent must override {style}, including its alpha.");
                Assert.That(Panel(custom.FindControl<PanelContainer>("TopRule")).BackgroundColor,
                    Is.EqualTo(requested.WithAlpha(0.55f)), $"The top rule must use the custom accent for {style}.");
                Assert.That(Panel(custom).BackgroundColor, Is.Not.EqualTo(Panel(preset).BackgroundColor),
                    $"The background must adapt to the custom accent for {style}.");
                Assert.That(Panel(custom).BorderColor, Is.Not.EqualTo(Panel(preset).BorderColor),
                    $"The border must adapt to the custom accent for {style}.");
                Assert.That(Panel(custom.FindControl<PanelContainer>("BadgePanel")).BackgroundColor,
                    Is.Not.EqualTo(Panel(preset.FindControl<PanelContainer>("BadgePanel")).BackgroundColor),
                    $"The badge background must adapt to the custom accent for {style}.");
                AssertVisiblePalette(custom);
            }
        });
    }

    private async Task UserSuppliedMarkupIsDisplayedLiterallyInEveryField()
    {
        await Client.WaitAssertion(() =>
        {
            const string hostile = "[color=#00000000]hidden[/color][bold]literal[/bold][font size=1000]large[/font]"
                + "[texture path=/Textures/Interface/Nano/button.svg.96dpi.png][not-a-tag]\\[]";
            using var card = new AnnouncementCard(
                new AnnouncementData(AnnouncementStyle.Custom, hostile, hostile, hostile), hostile);
            ArrangeCard(card, 240);

            var badge = card.FindControl<RichTextLabel>("BadgeText");
            var title = card.FindControl<RichTextLabel>("TitleText");
            var body = card.FindControl<RichTextLabel>("BodyText");
            AssertSourceHeader(card, hostile);
            AssertStyledText(badge, hostile, 9, bold: true);
            AssertStyledText(title, hostile, 11);
            AssertStyledText(body, hostile, 12);
        });
    }

    private async Task AnnouncementButtonTracksSilentTextChanges()
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new AdminAnnounceWindow();
            var text = window.FindControl<TextEdit>("Announcement");
            var button = window.FindControl<Button>("AnnounceButton");
            var frameUpdate = typeof(AdminAnnounceWindow).GetMethod("FrameUpdate", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var frameArgs = new object[] { new FrameEventArgs(0) };
            Assert.That(button.Disabled, Is.True);

            text.TextRope = new Rope.Leaf("IME composition");
            frameUpdate.Invoke(window, frameArgs);
            Assert.That(button.Disabled, Is.False);

            text.TextRope = new Rope.Leaf("");
            frameUpdate.Invoke(window, frameArgs);
            Assert.That(button.Disabled, Is.True);

            text.TextRope = new Rope.Leaf(" \t\n");
            frameUpdate.Invoke(window, frameArgs);
            Assert.That(button.Disabled, Is.True);
        });
    }

    private async Task AnnouncementBodyKeepsClientHighlightsWithoutAcceptingMarkup()
    {
        await Client.WaitAssertion(() =>
        {
            var controller = _uiManager.GetUIController<ChatUIController>();
            var previousHighlights = _configManager.GetCVar(CCVars.ChatHighlights);
            var previousColor = _configManager.GetCVar(CCVars.ChatHighlightsColor);
            var previousAutoFill = _configManager.GetCVar(CCVars.ChatAutoFillHighlights);
            try
            {
                _configManager.SetCVar(CCVars.ChatAutoFillHighlights, false);
                _configManager.SetCVar(CCVars.ChatHighlights, "эвакуация\n@реактор");
                _configManager.SetCVar(CCVars.ChatHighlightsColor, "#17FFC1FF");
                controller.ReloadHighlights();

                const string body = "Началась эвакуация. Проверьте реактор. [color=red]literal[/color] [bold]text[/bold] [img=Logo]";
                const string wrapped = "Original chat wrapper";
                var message = new ChatMessage(ChatChannel.Radio, body, wrapped, default, null);
                var announcement = new AnnouncementData(AnnouncementStyle.Station, "Communications Officer");
                var historyCount = controller.History.Count;
                var prepared = controller.BuildAnnouncementBody(message);
                var repeated = controller.BuildAnnouncementBody(message);
                Assert.That(prepared.ToString(), Is.EqualTo(body));
                Assert.That(repeated.ToMarkup(), Is.EqualTo(prepared.ToMarkup()),
                    "Repopulating announcements must not accumulate highlight tags.");
                Assert.That(message.Message, Is.EqualTo(body));
                Assert.That(message.WrappedMessage, Is.EqualTo(wrapped));
                Assert.That(controller.History, Has.Count.EqualTo(historyCount));

                using var output = new AnnouncementChatOutput();
                output.AddAnnouncement(announcement, prepared);
                var content = output.Children.OfType<ScrollContainer>().Single()
                    .Children.OfType<BoxContainer>().Single();
                var card = content.Children.OfType<AnnouncementCard>().Single();
                ArrangeCard(card, 465);
                var label = card.FindControl<RichTextLabel>("BodyText");
                AssertText(label, body);
                var tags = label.Nodes.Where(node => !node.IsPlainText).ToArray();
                Assert.That(tags.Select(node => node.Name), Is.EqualTo(new[] { "font", "color", "color", "color", "color", "font" }));
                Assert.That(tags.Single(node => node.Name == "font" && node.Attributes.ContainsKey("size"))
                    .Attributes["size"].LongValue, Is.EqualTo(12L));
                var colorTag = tags.First(node => node.Name == "color");
                Assert.That(colorTag.Value.TryGetColor(out var color), Is.True);
                Assert.That(color, Is.EqualTo(Color.FromHex("#17FFC1FF")));

                _configManager.SetCVar(CCVars.ChatHighlights, "\"\"");
                controller.ReloadHighlights();
                Assert.That(controller.BuildAnnouncementBody(message).ToString(), Is.EqualTo(body),
                    "Zero-width highlights must preserve literal text and escaped markup.");
            }
            finally
            {
                _configManager.SetCVar(CCVars.ChatHighlights, previousHighlights);
                _configManager.SetCVar(CCVars.ChatHighlightsColor, previousColor);
                _configManager.SetCVar(CCVars.ChatAutoFillHighlights, previousAutoFill);
                controller.ReloadHighlights();
            }
        });
    }

    private async Task AnnouncementOutputKeepsCardBetweenRegularMessages()
    {
        await Client.WaitAssertion(() =>
        {
            using var output = new AnnouncementChatOutput();
            output.ShowScrollDownButton = true;

            var before = new FormattedMessage();
            before.AddText("Before announcement");
            output.AddMessage(before);

            const string source = "Communications Officer";
            const string body = "Proceed to the nearest safe area.";
            output.AddAnnouncement(new AnnouncementData(AnnouncementStyle.Station, source, "Evacuation Notice"), body);

            var after = new FormattedMessage();
            after.AddText("After announcement");
            output.AddMessage(after);

            var messagesContainer = output.Children
                .OfType<ScrollContainer>()
                .Single()
                .Children
                .OfType<BoxContainer>()
                .Single();
            var messages = messagesContainer.Children.ToArray();
            Assert.That(messages, Has.Length.EqualTo(3));
            Assert.That(messages[0], Is.TypeOf<RichTextLabel>());
            Assert.That(messages[1], Is.TypeOf<AnnouncementCard>());
            Assert.That(messages[2], Is.TypeOf<RichTextLabel>());
            AssertText((RichTextLabel) messages[0], "Before announcement");
            AssertText((RichTextLabel) messages[2], "After announcement");

            var card = (AnnouncementCard) messages[1];
            ArrangeCard(card, 465);
            AssertText(card.FindControl<RichTextLabel>("BadgeText"), Loc.GetString("adt-announcement-badge-station"));
            AssertText(card.FindControl<RichTextLabel>("TitleText"), "Evacuation Notice");
            AssertText(card.FindControl<RichTextLabel>("BodyText"), body);
            AssertSourceHeader(card, source);

            for (var i = 0; i < 24; i++)
            {
                var longMessage = new FormattedMessage();
                longMessage.AddText($"History line {i}: {new string('x', 100)}");
                output.AddMessage(longMessage);
            }

            var scroll = output.Children.OfType<ScrollContainer>().Single();
            var outputSize = new Vector2(465, 225);
            scroll.Measure(outputSize);
            scroll.Arrange(UIBox2.FromDimensions(Vector2.Zero, outputSize));
            var content = scroll.Children.OfType<BoxContainer>().Single();
            var bottom = Math.Max(0, content.Height - scroll.Height);
            Assert.That(bottom, Is.GreaterThan(0), "The chat fixture must overflow vertically.");
            Assert.That(scroll.VScrollTarget, Is.EqualTo(bottom).Within(LayoutTolerance));
            Assert.That(content.Position.Y, Is.EqualTo(-bottom).Within(LayoutTolerance));

            var previousBottom = bottom;
            var followed = new FormattedMessage();
            followed.AddText("Appended history while following");
            output.AddMessage(followed);
            content.InvalidateMeasure();
            scroll.InvalidateMeasure();
            scroll.Measure(outputSize);
            scroll.InvalidateArrange();
            scroll.Arrange(UIBox2.FromDimensions(Vector2.Zero, outputSize));
            bottom = Math.Max(0, content.Height - scroll.Height);
            Assert.That(bottom, Is.GreaterThan(previousBottom));
            Assert.That(scroll.VScrollTarget, Is.EqualTo(bottom).Within(LayoutTolerance));
            Assert.That(content.Position.Y, Is.EqualTo(-bottom).Within(LayoutTolerance),
                "Following must move the content, not only the scrollbar target.");

            var manualScroll = bottom / 2;
            scroll.VScroll = manualScroll;
            scroll.Arrange(UIBox2.FromDimensions(Vector2.Zero, outputSize));
            Assert.That(scroll.VScrollTarget, Is.EqualTo(manualScroll).Within(LayoutTolerance),
                "Manual scrolling must not be overwritten by automatic following.");
            Assert.That(content.Position.Y, Is.EqualTo(-manualScroll).Within(LayoutTolerance));
            Assert.That(output.Children.OfType<Button>().Single().Visible, Is.True,
                "The scroll-down button must appear after leaving the bottom.");

            var appended = new FormattedMessage();
            appended.AddText("Appended history after manual scroll");
            output.AddMessage(appended);
            content.InvalidateMeasure();
            scroll.InvalidateMeasure();
            scroll.Measure(outputSize);
            scroll.InvalidateArrange();
            scroll.Arrange(UIBox2.FromDimensions(Vector2.Zero, outputSize));
            Assert.That(scroll.VScrollTarget, Is.EqualTo(manualScroll).Within(LayoutTolerance),
                "New messages must not pull a manually scrolled chat back to the bottom.");
            Assert.That(content.Position.Y, Is.EqualTo(-manualScroll).Within(LayoutTolerance));

            output.ScrollToBottom();
            scroll.Arrange(UIBox2.FromDimensions(Vector2.Zero, outputSize));
            content = scroll.Children.OfType<BoxContainer>().Single();
            bottom = Math.Max(0, content.Height - scroll.Height);
            Assert.That(scroll.VScrollTarget, Is.EqualTo(bottom).Within(LayoutTolerance));
            Assert.That(content.Position.Y, Is.EqualTo(-bottom).Within(LayoutTolerance));
            Assert.That(output.Children.OfType<Button>().Single().Visible, Is.False,
                "Returning to the bottom must hide the scroll-down button.");
        });
    }

    private static float ArrangeCard(AnnouncementCard card, float width)
    {
        card.Measure(new Vector2(width, float.PositiveInfinity));
        Assert.That(card.DesiredSize.Y, Is.GreaterThan(0));
        Assert.That(float.IsFinite(card.DesiredSize.Y), Is.True);
        card.Arrange(UIBox2.FromDimensions(Vector2.Zero, new Vector2(width, card.DesiredSize.Y)));
        Assert.That(card.Width, Is.EqualTo(width - card.Margin.SumHorizontal).Within(LayoutTolerance));
        AssertChildrenFit(card);
        return card.Height;
    }

    private static void AssertChildrenFit(Control parent)
    {
        foreach (var child in parent.Children)
        {
            if (!child.Visible)
                continue;

            var description = $"{child.Name ?? child.GetType().Name} inside {parent.Name ?? parent.GetType().Name}";
            Assert.That(child.Width, Is.GreaterThan(0), description);
            Assert.That(child.Height, Is.GreaterThan(0), description);
            Assert.That(child.Position.X, Is.GreaterThanOrEqualTo(-LayoutTolerance), $"Left edge: {description}");
            Assert.That(child.Position.Y, Is.GreaterThanOrEqualTo(-LayoutTolerance), $"Top edge: {description}");
            Assert.That(child.Position.X + child.Width, Is.LessThanOrEqualTo(parent.Width + LayoutTolerance), $"Right edge: {description}");
            Assert.That(child.Position.Y + child.Height, Is.LessThanOrEqualTo(parent.Height + LayoutTolerance), $"Bottom edge: {description}");

            if (child is RichTextLabel label)
            {
                label.Measure(new Vector2(label.Width + label.Margin.SumHorizontal, float.PositiveInfinity));
                Assert.That(label.DesiredSize.Y - label.Margin.SumVertical,
                    Is.LessThanOrEqualTo(label.Height + LayoutTolerance), $"All text lines must fit: {description}");
            }

            AssertChildrenFit(child);
        }
    }

    private static StyleBoxFlat Panel(PanelContainer panel)
    {
        Assert.That(panel.PanelOverride, Is.TypeOf<StyleBoxFlat>());
        return (StyleBoxFlat) panel.PanelOverride;
    }

    private static void AssertVisiblePalette(AnnouncementCard card)
    {
        var background = Panel(card).BackgroundColor;
        Assert.That(background.A, Is.EqualTo(1f));
        Assert.That(Panel(card).BorderColor.A, Is.EqualTo(1f));
        Assert.That(Panel(card).BorderColor, Is.Not.EqualTo(background));
        Assert.That(Panel(card.FindControl<PanelContainer>("Accent")).BackgroundColor, Is.Not.EqualTo(background));
        Assert.That(Panel(card.FindControl<PanelContainer>("Divider")).BackgroundColor, Is.Not.EqualTo(background));
        Assert.That(Panel(card.FindControl<PanelContainer>("BadgePanel")).BackgroundColor, Is.Not.EqualTo(background));
        Assert.That(Panel(card.FindControl<PanelContainer>("TopRule")).BackgroundColor.A, Is.GreaterThan(0f));
    }

    private static void AssertSourceHeader(AnnouncementCard card, string source)
    {
        var badgePanel = card.FindControl<PanelContainer>("BadgePanel");
        var sourceLabel = card.FindControl<RichTextLabel>("SourceText");
        var titleLabel = card.FindControl<RichTextLabel>("TitleText");
        var bodyLabel = card.FindControl<RichTextLabel>("BodyText");
        AssertStyledText(sourceLabel, source, 13, bold: true);
        Assert.That(sourceLabel.GlobalPosition.Y,
            Is.GreaterThanOrEqualTo(badgePanel.GlobalPosition.Y + badgePanel.Height - LayoutTolerance),
            "The speaker name must appear below the badge.");

        if (titleLabel.Visible)
        {
            Assert.That(sourceLabel.GlobalPosition.Y + sourceLabel.Height,
                Is.LessThanOrEqualTo(titleLabel.GlobalPosition.Y + LayoutTolerance),
                "The title must appear below the speaker name.");
            Assert.That(titleLabel.GlobalPosition.Y + titleLabel.Height,
                Is.LessThanOrEqualTo(bodyLabel.GlobalPosition.Y + LayoutTolerance),
                "The announcement body must appear below the title.");
        }
        else
        {
            Assert.That(sourceLabel.GlobalPosition.Y + sourceLabel.Height,
                Is.LessThanOrEqualTo(bodyLabel.GlobalPosition.Y + LayoutTolerance),
                "The announcement body must appear below the speaker name.");
        }
    }

    private static void AssertStyledText(RichTextLabel label, string expected, int fontSize, bool bold = false)
    {
        AssertText(label, expected);
        var formattingTags = label.Nodes.Where(node => !node.IsPlainText).ToArray();
        var expectedTags = bold ? new[] { "font", "bold", "bold", "font" } : new[] { "font", "font" };
        Assert.That(formattingTags.Select(node => node.Name), Is.EqualTo(expectedTags));
        var fontTag = formattingTags.First(node => node.Name == "font" && node.Attributes.ContainsKey("size"));
        Assert.That(fontTag.Attributes["size"].LongValue, Is.EqualTo((long) fontSize));
    }

    private static void AssertText(RichTextLabel label, string expected)
    {
        Assert.That(label.Visible, Is.True, label.Name);
        var message = label.GetFormattedMessage();
        Assert.That(message, Is.Not.Null, label.Name);
        Assert.That(message.ToString(), Is.EqualTo(expected), $"All literal text must survive: {label.Name}");
        Assert.That(label.Controls, Is.Empty, $"Text must not inject embedded controls: {label.Name}");
    }
}
