using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.ADT.Chat.UI;

[CommonSheetlet]
public sealed class RunechatSheetlet : Sheetlet<NanotrasenStylesheet>
{
    private const string FontPath = "/Fonts/ADT/Runepix/Runepix.ttf";

    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var font = ResCache.GetResource<FontResource>(FontPath);

        return
        [
            E<RichTextLabel>()
                .Class(RunechatSpeechBubble.StyleClassNormal)
                .Prop(Label.StylePropertyFont, GetFont(sheet, font, RunechatSpeechBubble.NormalSize)),
            E<RichTextLabel>()
                .Class(RunechatSpeechBubble.StyleClassLoud)
                .Prop(Label.StylePropertyFont, GetFont(sheet, font, RunechatSpeechBubble.LoudSize)),
        ];
    }

    private static Font GetFont(NanotrasenStylesheet sheet, FontResource font, int size)
    {
        return new StackedFont(new Font[] { new VectorFont(font, size), sheet.BaseFont.GetFont(size) });
    }
}
