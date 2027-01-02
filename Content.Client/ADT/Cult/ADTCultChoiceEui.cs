using System.Numerics;
using Content.Client.Eui;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Cult;
using Content.Shared.Eui;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Cult;

[UsedImplicitly]
public sealed class ADTCultChoiceEui : BaseEui
{
    private readonly FancyWindow _window;
    private readonly RichTextLabel _text;
    private bool _answered;

    public ADTCultChoiceEui()
    {
        _text = new RichTextLabel
        {
            Margin = new Thickness(10),
            MaxWidth = 420,
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        var accept = new Button
        {
            Text = Loc.GetString("adt-cult-choice-accept"),
            HorizontalExpand = true,
        };
        var deny = new Button
        {
            Text = Loc.GetString("adt-cult-choice-deny"),
            HorizontalExpand = true,
        };

        accept.OnPressed += _ => Answer(true);
        deny.OnPressed += _ => Answer(false);

        _window = new FancyWindow
        {
            MinSize = new Vector2(380, 170),
        };

        _window.ContentsContainer.AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                _text,
                new BoxContainer
                {
                    Margin = new Thickness(8),
                    SeparationOverride = 8,
                    Children =
                    {
                        accept,
                        deny,
                    },
                },
            },
        });

        _window.OnClose += () => Answer(false);
    }

    private void Answer(bool accepted)
    {
        if (_answered)
            return;

        _answered = true;
        SendMessage(new ADTCultChoiceEuiMessage(accepted));
        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        base.HandleState(state);

        if (state is not ADTCultChoiceEuiState choice)
            return;

        _window.Title = choice.Title;
        _text.SetMessage(choice.Text);
    }

    public override void Opened()
    {
        base.Opened();
        IoCManager.Resolve<IClyde>().RequestWindowAttention();
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _answered = true;
        _window.Close();
    }
}
