using Content.Client.ADT.Chat;
using Content.Shared.Chat;
using NUnit.Framework;

namespace Content.Tests.Client.ADT;

[TestFixture]
[TestOf(typeof(CustomEmoteParser))]
public sealed class CustomEmoteReplacementTest
{
    private static string Apply(string entries, string text, ChatSelectChannel channel = ChatSelectChannel.Local)
    {
        var parsed = CustomEmoteParser.ParseReplacements(entries);
        CustomEmoteParser.TryApplyReplacements(
            parsed,
            text,
            CustomEmoteParser.BodyStart(channel, text),
            int.MaxValue,
            out var result);

        return result;
    }

    [Test]
    public void ReplacesWholeWordsOnly()
    {
        Assert.That(Apply("гп=Head of Personnel", "где гп?"), Is.EqualTo("где Head of Personnel?"));
        Assert.That(Apply("гп=Head of Personnel", "гп, привет"), Is.EqualTo("Head of Personnel, привет"));
        Assert.That(Apply("гп=Head of Personnel", "гпшник тут"), Is.EqualTo("гпшник тут"));
        Assert.That(Apply("гп=Head of Personnel", "эгп"), Is.EqualTo("эгп"));
    }

    [Test]
    public void KeepsSurroundingCharacters()
    {
        Assert.That(Apply("да=aye", "да, да. да!"), Is.EqualTo("aye, aye. aye!"));
    }

    [Test]
    public void IsCaseInsensitive()
    {
        Assert.That(Apply("гп=Head of Personnel", "ГП тут"), Is.EqualTo("Head of Personnel тут"));
    }

    [Test]
    public void ReplacesEveryOccurrenceOfEveryTrigger()
    {
        Assert.That(Apply("да=aye", "да да да, да"), Is.EqualTo("aye aye aye, aye"));
        Assert.That(Apply("гп=HoP\nкэп=Cap\nда=aye", "да, гп и кэп"), Is.EqualTo("aye, HoP и Cap"));
    }

    [Test]
    public void LongestTriggerWins()
    {
        Assert.That(Apply("гп=HoP\nглавный гп=Captain", "главный гп"), Is.EqualTo("Captain"));
    }

    [Test]
    public void DollarInReplacementIsLiteral()
    {
        Assert.That(Apply("бакс=$1", "один бакс"), Is.EqualTo("один $1"));
    }

    [Test]
    public void SkipsRadioAndLocalPrefix()
    {
        Assert.That(
            CustomEmoteParser.BodyStart(ChatSelectChannel.Radio, ";привет"),
            Is.EqualTo(1));
        Assert.That(
            CustomEmoteParser.BodyStart(ChatSelectChannel.Radio, $"{SharedChatSystem.RadioChannelPrefix}х привет"),
            Is.EqualTo(2));
        Assert.That(
            CustomEmoteParser.BodyStart(ChatSelectChannel.Local, $"{SharedChatSystem.LocalPrefix}привет"),
            Is.EqualTo(1));
        Assert.That(CustomEmoteParser.BodyStart(ChatSelectChannel.Local, "привет"), Is.EqualTo(0));
        Assert.That(CustomEmoteParser.BodyStart(ChatSelectChannel.Whisper, "х привет"), Is.EqualTo(0));
    }

    [Test]
    public void DoesNotEatRadioChannelKey()
    {
        Assert.That(
            Apply("х=хирург", ":х где гп", ChatSelectChannel.Radio),
            Is.EqualTo(":х где гп"));

        Assert.That(
            Apply("гп=Head of Personnel", ":х где гп", ChatSelectChannel.Radio),
            Is.EqualTo(":х где Head of Personnel"));
    }

    [Test]
    public void EmptyEntriesLeaveTextAlone()
    {
        Assert.That(Apply(string.Empty, "где гп?"), Is.EqualTo("где гп?"));
        Assert.That(Apply("мусор без разделителя", "где гп?"), Is.EqualTo("где гп?"));
    }
}
