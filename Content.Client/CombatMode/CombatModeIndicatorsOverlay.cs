using System.Numerics;
using Content.Client.Hands.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Content.Shared.ADT.CombatMode;
using Robust.Shared.Utility;
using Robust.Shared.Prototypes;
using SixLabors.ImageSharp.PixelFormats;
using Robust.Shared.Graphics.RSI;
using Content.Client.Weapons.Ranged.Systems;

namespace Content.Client.CombatMode;

/// <summary>
///   This shows something like crosshairs for the combat mode next to the mouse cursor.
///   For weapons with the gun class, a crosshair of one type is displayed,
///   while for all other types of weapons and items in hand, as well as for an empty hand,
///   a crosshair of a different type is displayed. These crosshairs simply show the state of combat mode (on|off).
/// </summary>
public sealed class CombatModeIndicatorsOverlay : Overlay
{
    private readonly IInputManager _inputManager;
    private readonly IEntityManager _entMan;
    private readonly IEyeManager _eye;
    private readonly CombatModeSystem _combat;
    private readonly HandsSystem _hands = default!;

// ADT-Tweak Start
//     private readonly Texture _gunSight;
//     private readonly Texture _gunBoltSight;
//     private readonly Texture _meleeSight;
// ADT-Tweak End
    #region Starlight
    private readonly IClyde _clyde = default!;
    private readonly SightPrototype? _gunSight;
    private readonly SightPrototype? _gunBoltSight;
    private readonly SightPrototype? _meleeSight;
    private readonly float? _scale;
    private readonly float? _offset;
    private readonly Color? _main;
    private readonly Color? _second;
    private readonly bool _rangedRotation = true;
    private readonly bool _meleeRotation = true;
    private readonly bool _showBoltIndicator = true;
    private Texture? _boltIndicator;
    private static readonly ResPath IndicatorRsi = new("/Textures/ADT/Interface/Misc/sight_indicators.rsi");
    private static readonly Color BoltIndicatorColor = Color.FromHex("#ffd34d").WithAlpha(0.9f);
    private ICursor? _blankCursor;
    private Control? _hiddenCursorViewport;
    #endregion

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

// ADT-Tweak Start
//     public Color MainColor = Color.White.WithAlpha(0.3f);
//     public Color StrokeColor = Color.Black.WithAlpha(0.5f);
//     public float Scale = 0.6f;  // 1 is a little big
//
//     public CombatModeIndicatorsOverlay(IInputManager input, IEntityManager entMan,
//             IEyeManager eye, CombatModeSystem combatSys, HandsSystem hands)
// ADT-Tweak End
    public CombatModeIndicatorsOverlay(IInputManager input, IEntityManager entMan, IPrototypeManager prototypes,
            IEyeManager eye, CombatModeSystem combatSys, HandsSystem hands, IClyde clyde, SightPrototype gunSight, SightPrototype meleeSight, float scale, float offset, Color main, Color second, bool rangedRotation = true, bool meleeRotation = true, bool showBoltIndicator = true) // Starlight-edit
    {
        _inputManager = input;
        _entMan = entMan;
        _eye = eye;
        _combat = combatSys;
        _hands = hands;
        // Starlight-start: replace Texture to Proto
        _gunSight = gunSight;
        _meleeSight = meleeSight;
        _clyde = clyde;
        _scale = scale;
        _offset = offset;
        _main = main;
        _second = second;
        _rangedRotation = rangedRotation;
        _meleeRotation = meleeRotation;
        _showBoltIndicator = showBoltIndicator;

// ADT-Tweak Start
//         var spriteSys = _entMan.EntitySysManager.GetEntitySystem<SpriteSystem>();
//         _gunSight = spriteSys.Frame0(new SpriteSpecifier.Rsi(new ResPath("/Textures/Interface/Misc/crosshair_pointers.rsi"),
//             "gun_sight"));
//         _gunBoltSight = spriteSys.Frame0(new SpriteSpecifier.Rsi(new ResPath("/Textures/Interface/Misc/crosshair_pointers.rsi"),
//             "gun_bolt_sight"));
//         _meleeSight = spriteSys.Frame0(new SpriteSpecifier.Rsi(new ResPath("/Textures/Interface/Misc/crosshair_pointers.rsi"),
//              "melee_sight"));
//     }
//
//     protected override bool BeforeDraw(in OverlayDrawArgs args)
//     {
//         if (!_combat.IsInCombatMode())
//             return false;
//
//         return base.BeforeDraw(in args);
// ADT-Tweak End
        if (_gunSight.BoltVariant != null)
            prototypes.TryIndex(_gunSight.BoltVariant, out _gunBoltSight);
        // Starlight-end
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var mouseScreenPosition = _inputManager.MouseScreenPosition;
        var mousePosMap = _eye.PixelToMap(mouseScreenPosition);
        if (mousePosMap.MapId != args.MapId)
            return;

        var handEntity = _hands.GetActiveHandEntity();
// ADT-Tweak Start
//         var isHandGunItem = _entMan.HasComponent<GunComponent>(handEntity);
// ADT-Tweak End
        var isHandGunItem = _entMan.TryGetComponent<GunComponent>(handEntity, out var gun); // Starlight-edit
        var isGunBolted = true;
        if (_entMan.TryGetComponent(handEntity, out ChamberMagazineAmmoProviderComponent? chamber))
            isGunBolted = chamber.BoltClosed ?? true;

        var mousePos = mouseScreenPosition.Position;
        var uiScale = (args.ViewportControl as Control)?.UIScale ?? 1f;
        var limitedScale = uiScale > 1.25f ? 1.25f : uiScale;

// ADT-Tweak Start
//         var sight = isHandGunItem ? (isGunBolted ? _gunSight : _gunBoltSight) : _meleeSight;
//         DrawSight(sight, args.ScreenHandle, mousePos, limitedScale * Scale);
// ADT-Tweak End
        // Starlight-start

        var spriteSys = _entMan.EntitySysManager.GetEntitySystem<SpriteSystem>();

        var showOpenBolt = isHandGunItem && !isGunBolted && _showBoltIndicator;
        var sight = isHandGunItem ? (!showOpenBolt || _gunBoltSight == null ? _gunSight : _gunBoltSight) : _meleeSight;
        if (sight == null)
            return;

        UpdateCursor(args.ViewportControl as Control, !sight.ShowCursor);

        var scale = limitedScale * Math.Clamp(_scale ?? 0.6f, 0f, 1f);

        // Spread originates from the shooter, not from the (possibly offset) eye.
        var originMap = handEntity != null
            ? _entMan.System<SharedTransformSystem>().GetMapCoordinates(handEntity.Value)
            : _eye.CurrentEye.Position;
        var originScreen = _eye.MapToScreen(originMap).Position;
        var rot = MathF.Atan2(originScreen.Y - mousePos.Y, originScreen.X - mousePos.X);
        rot -= MathF.PI / 2f;
        var currentAngle = 0f;
        if (isHandGunItem && handEntity != null)
            currentAngle = (float)_entMan.System<GunSystem>().PeekSpread(handEntity.Value).Degrees;

        var spreadOffset = CalculateOffset(currentAngle, (originScreen - mousePos).Length());
        var sightColor = _main ?? sight.MainColor;

        var rsiState = spriteSys.RsiStateLike(sight.Sprite);
        if (rsiState.IsAnimated && rsiState.AnimationFrameCount >= 3)
        {
            var bracket1 = rsiState.GetFrame(RsiDirection.South, 0); // Left
            var sightTexture = rsiState.GetFrame(RsiDirection.South, 1); // Center
            var bracket2 = rsiState.GetFrame(RsiDirection.South, 2); // Right

            Texture? bracket3 = null; // Down
            Texture? bracket4 = null; // Up

            if (rsiState.AnimationFrameCount >= 4)
                bracket3 = rsiState.GetFrame(RsiDirection.South, 3);

            if (rsiState.AnimationFrameCount >= 5)
                bracket4 = rsiState.GetFrame(RsiDirection.South, 4);

            DrawSightPartial(sightTexture, bracket1, bracket2, args.ScreenHandle, rot, mousePos, scale, sightColor, _second ?? sight.StrokeColor, spreadOffset, isHandGunItem ? _rangedRotation : _meleeRotation, bracket3, bracket4);
        }
        else
        {
            var sightTexture = spriteSys.Frame0(sight.Sprite);
            DrawOverlayPart(sightTexture, args.ScreenHandle, mousePos, scale, sightColor, _second ?? sight.StrokeColor);
            // This sight has no bracket frames, so the cone has to be drawn on top of the circle.
            DrawSpreadMarks(args.ScreenHandle, mousePos, rot, spreadOffset, sightColor);
        }

        if (isHandGunItem && handEntity != null)
        {
            var indicatorsPos = mousePos + (new Vector2(14f, 12f) * limitedScale);
            DrawStatusIndicators(args.ScreenHandle, spriteSys, indicatorsPos, limitedScale, showOpenBolt);
        }

        // Starlight-end
    }

// ADT-Tweak Start
//     private void DrawSight(Texture sight, DrawingHandleScreen screen, Vector2 centerPos, float scale)
// ADT-Tweak End
    #region Starlight
    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
// ADT-Tweak Start
//         var sightSize = sight.Size * scale;
//         var expandedSize = sightSize + new Vector2(7f, 7f);
// ADT-Tweak End
        if (!_combat.IsInCombatMode())
        {
            UpdateCursor(null, false);
            return false;
        }

// ADT-Tweak Start
//         screen.DrawTextureRect(sight,
//             UIBox2.FromDimensions(centerPos - sightSize * 0.5f, sightSize), StrokeColor);
//         screen.DrawTextureRect(sight,
//             UIBox2.FromDimensions(centerPos - expandedSize * 0.5f, expandedSize), MainColor);
// ADT-Tweak End
        return base.BeforeDraw(in args);
    }

    private void DrawStatusIndicators(DrawingHandleScreen screen, SpriteSystem sprites, Vector2 position, float uiScale, bool boltOpen)
    {
        if (!boltOpen)
            return;

        _boltIndicator ??= sprites.Frame0(new SpriteSpecifier.Rsi(IndicatorRsi, "bolt_open"));

        screen.SetTransform(Matrix3x2.Identity);

        var size = _boltIndicator.Size * 1.5f * uiScale;
        screen.DrawTextureRect(_boltIndicator, UIBox2.FromDimensions(position, size), BoltIndicatorColor);
    }

    private void UpdateCursor(Control? viewport, bool hidden)
    {
        var target = hidden ? viewport : null;
        if (_hiddenCursorViewport == target)
            return;

        _hiddenCursorViewport?.CustomCursorShape = null;

        _hiddenCursorViewport = target;
        if (target == null)
            return;

        _blankCursor ??= _clyde.CreateCursor(new SixLabors.ImageSharp.Image<Rgba32>(32, 32), Vector2i.Zero);
        target.CustomCursorShape = _blankCursor;
    }

    protected override void DisposeBehavior()
    {
        UpdateCursor(null, false);
        _blankCursor?.Dispose();
        base.DisposeBehavior();
    }

    private static void DrawSpreadMarks(DrawingHandleScreen screen, Vector2 center, float rotation, float offset, Color color)
    {
        if (offset < 1f)
            return;

        screen.SetTransform(Matrix3x2.CreateRotation(rotation, center));
        const float mark = 8f;
        screen.DrawLine(center + new Vector2(-offset, -mark), center + new Vector2(-offset, mark), color);
        screen.DrawLine(center + new Vector2(offset, -mark), center + new Vector2(offset, mark), color);
        screen.SetTransform(Matrix3x2.Identity);
    }

    private float CalculateOffset(float spreadDegrees, float distance)
    {
        // Shots deviate up to half of the spread cone to either side.
        var halfAngleRad = spreadDegrees * 0.5f * MathF.PI / 180f;
        return MathF.Tan(halfAngleRad) * distance;
    }

    private void DrawSightPartial(Texture sight, Texture bracket1, Texture bracket2, DrawingHandleScreen screen, float rotation, Vector2 centerPos, float scale, Color mainColor, Color strokeColor, float offset, bool rotate, Texture? bracket3 = null, Texture? bracket4 = null)
    {
        DrawOverlayPart(sight, screen, centerPos, scale, mainColor, strokeColor);

        var bracketSize1 = bracket1.Size * scale;
        var bracketSize2 = bracket2.Size * scale;

        if (rotate)
            screen.SetTransform(Matrix3x2.CreateRotation(rotation, centerPos));

        var bracket1Pos = centerPos + new Vector2(-offset - (bracketSize1.X * 0.5f), 0f);
        var bracket2Pos = centerPos + new Vector2(offset + (bracketSize2.X * 0.5f), 0f);
        DrawOverlayPart(bracket1, screen, bracket1Pos, scale, mainColor, strokeColor);
        DrawOverlayPart(bracket2, screen, bracket2Pos, scale, mainColor, strokeColor);

        if (bracket3 != null)
        {
            var bracket3Pos = centerPos + new Vector2(0f, offset + (bracketSize1.Y * 0.5f));
            DrawOverlayPart(bracket3, screen, bracket3Pos, scale, mainColor, strokeColor);
        }

        if (bracket4 != null)
        {
            var bracket4Pos = centerPos + new Vector2(0f, -offset - (bracketSize2.Y * 0.5f));
            DrawOverlayPart(bracket4, screen, bracket4Pos, scale, mainColor, strokeColor);
        }
    }

    private static void DrawOverlayPart(Texture texture, DrawingHandleScreen screen, Vector2 position, float scale, Color mainColor, Color strokeColor)
    {
        var size = texture.Size * scale;
        screen.DrawTextureRect(texture,
            UIBox2.FromDimensions(position - (size * 0.5f), size), strokeColor);
        screen.DrawTextureRect(texture,
            UIBox2.FromDimensions(position - (size * 0.5f) - new Vector2(3f, 3f), size + new Vector2(7f, 7f)), mainColor);
    }

    #endregion
}
