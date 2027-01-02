using System.Globalization;
using System.Numerics;
using Content.Client.Administration.Managers;
using Content.Client.Alerts;
using Content.Shared.ADT.Devil;
using Content.Shared.Ghost.Components;
using Content.Shared.StatusIcon.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Devil;

public sealed partial class ADTDevilSystem : EntitySystem
{
    [Dependency] private IClientAdminManager _admins = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SpriteSystem _sprites = default!;

    private static readonly ResPath Digits = new("/Textures/ADT/Interface/Devil/digits.rsi");

    private EntityUid _counterView;
    private int _counterValue;
    private int _counterLayers;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDevilStatusComponent, GetStatusIconsEvent>(OnDevilIcons);
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, GetStatusIconsEvent>(OnSoldSoulIcons);
        SubscribeLocalEvent<ADTDevilResourcesComponent, UpdateAlertSpriteEvent>(OnUpdateAlert);
    }

    private void OnDevilIcons(Entity<ADTDevilStatusComponent> ent, ref GetStatusIconsEvent args)
    {
        args.StatusIcons.Add(_prototypes.Index(ent.Comp.StatusIcon));
    }

    private void OnSoldSoulIcons(Entity<ADTDevilSoulSoldComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_players.LocalEntity is not { } viewer)
            return;

        if (_admins.IsAdmin()
            || HasComp<ADTDevilStatusComponent>(viewer)
            || HasComp<ADTDevilResourcesComponent>(viewer)
            || HasComp<GhostComponent>(viewer))
        {
            args.StatusIcons.Add(_prototypes.Index(ent.Comp.StatusIcon));
        }
    }

    private void OnUpdateAlert(Entity<ADTDevilResourcesComponent> ent, ref UpdateAlertSpriteEvent args)
    {
        if (args.Alert.ID != ent.Comp.SoulsAlert.Id)
            return;

        var view = args.SpriteViewEnt;
        var layers = _counterView == view.Owner ? _counterLayers : 0;
        if (layers != 0 && ent.Comp.Souls == _counterValue)
            return;

        var text = ent.Comp.Souls.ToString(CultureInfo.InvariantCulture);
        var stride = MathF.Min(4, 25f / text.Length);
        var scale = new Vector2(stride / 4f, 1);

        for (var i = 0; i < text.Length; i++)
        {
            var layer = i + 1;
            var state = text.Substring(i, 1);

            if (i < layers)
                _sprites.LayerSetRsiState((view.Owner, view.Comp), layer, state);
            else
                _sprites.AddRsiLayer((view.Owner, view.Comp), state, Digits);

            var x = (i - (text.Length - 1) / 2f) * stride;
            _sprites.LayerSetOffset((view.Owner, view.Comp), layer, new Vector2(x, -8.5f) / EyeManager.PixelsPerMeter);
            _sprites.LayerSetScale((view.Owner, view.Comp), layer, scale);
            _sprites.LayerSetVisible((view.Owner, view.Comp), layer, true);
        }

        for (var i = text.Length; i < layers; i++)
        {
            _sprites.LayerSetVisible((view.Owner, view.Comp), i + 1, false);
        }

        _counterView = view.Owner;
        _counterValue = ent.Comp.Souls;
        _counterLayers = Math.Max(layers, text.Length);
    }
}
