using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Screens;

public abstract partial class InGameScreen
{
    public virtual LayoutContainer ViewportRoot => FindControl<LayoutContainer>("ViewportContainer");
}
