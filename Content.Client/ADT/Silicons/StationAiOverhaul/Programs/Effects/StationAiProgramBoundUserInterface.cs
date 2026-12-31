using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Silicons.StationAiOverhaul;

public sealed class StationAiProgramBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    protected override void Open()
    {
        base.Open();
        var window = this.CreateWindow<FancyWindow>();
        window.Title = Loc.GetString("ent-ADTActionAiBroadcast");
        var input = new LineEdit
        {
            MinWidth = 380,
            PlaceHolder = Loc.GetString("adt-ai-broadcast-hint"),
            IsValid = StationAiProgramInputMessage.IsValidInput,
        };
        var submit = new Button { Text = Loc.GetString("adt-ai-broadcast-send"), Disabled = true };
        var row = new BoxContainer { Margin = new Thickness(8), Children = { input, submit } };
        window.ContentsContainer.AddChild(row);
        input.OnTextChanged += args => submit.Disabled = string.IsNullOrWhiteSpace(args.Text);
        input.OnTextEntered += _ => Send();
        submit.OnPressed += _ => Send();
        input.GrabKeyboardFocus();

        void Send()
        {
            if (submit.Disabled)
                return;

            submit.Disabled = true;
            SendMessage(new StationAiProgramInputMessage(input.Text.Trim()));
        }
    }
}
