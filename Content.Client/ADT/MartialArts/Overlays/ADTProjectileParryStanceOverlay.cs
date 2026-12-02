using System.Numerics;
using Content.Client.Hands.Systems;
using Content.Shared.CCVar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Client.ADT.MartialArts.Overlays;

public sealed class ADTProjectileParryStanceOverlay : Overlay
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IEntityManager _entMan = default!;
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IPlayerManager _player = default!;

    private static readonly SpriteSpecifier.Rsi CatchIcon =
        new(new ResPath("/Textures/ADT/Interface/Misc/intents.rsi"), "catch");

    private readonly HandsSystem _hands;
    private readonly Texture _texture;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public ADTProjectileParryStanceOverlay()
    {
        IoCManager.InjectDependencies(this);

        _hands = _entMan.System<HandsSystem>();
        _texture = _entMan.System<SpriteSystem>().Frame0(CatchIcon);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } user)
            return false;

        return _hands.CountFreeHands(user) > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var mousePos = _input.MouseScreenPosition;
        if (mousePos.Window == WindowId.Invalid)
            return;

        var offset = _cfg.GetCVar(CCVars.HudHeldItemOffset);
        var size = _texture.Size;
        var position = mousePos.Position - size / 2 - new Vector2(offset, offset);

        args.ScreenHandle.DrawTextureRect(_texture,
            UIBox2.FromDimensions(position, size),
            Color.White.WithAlpha(0.75f));
    }
}
