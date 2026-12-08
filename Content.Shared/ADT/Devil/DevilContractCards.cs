using System.Linq;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Devil;

public sealed record DevilContractCard(DevilContractEffect Effect, decimal Cost, decimal? Duration,
    SpriteSpecifier? Icon = null, EntProtoId? Visual = null, SoundPathSpecifier? Sound = null);

public static class DevilContractCards
{
    private static readonly SpriteSpecifier Lightning = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/smite.svg.192dpi.png"));
    private static readonly SpriteSpecifier Knockdown = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Actions/disarm.png"));

    private static SpriteSpecifier Texture(string path) => new SpriteSpecifier.Texture(new ResPath(path));
    private static SpriteSpecifier Rsi(string path, string state) => new SpriteSpecifier.Rsi(new ResPath(path), state);

    public static readonly IReadOnlyDictionary<DevilContractEffect, DevilContractCard> Entries =
        new DevilContractCard[]
        {
            new(DevilContractEffect.Sparks, 0.1m, 0.5m, Visual: "EffectSparks"),
            new(DevilContractEffect.Exclamation, 0.1m, 1m, Visual: "Exclamation"),
            new(DevilContractEffect.Hearts, 0.1m, 0.85m, Visual: "EffectHearts"),
            new(DevilContractEffect.GravityPulse, 0.2m, 0.32m, Visual: "EffectGravityPulse"),
            new(DevilContractEffect.EmpVisual, 0.2m, 0.8m, Visual: "EffectEmpPulse"),
            new(DevilContractEffect.VoidBlink, 0.3m, 1m, Visual: "EffectVoidBlink"),
            new(DevilContractEffect.TeslaSparks, 0.3m, 0.5m, Visual: "EffectTeslaSparks"),
            new(DevilContractEffect.Flash, 0.5m, 1m, Lightning, "EffectFlashBluespace"),
            new(DevilContractEffect.Bell, 0.2m, null, Sound: new SoundPathSpecifier("/Audio/Effects/church_bell1.ogg")),
            new(DevilContractEffect.EtherealSound, 0.3m, null, Sound: new SoundPathSpecifier("/Audio/Magic/ethereal_enter.ogg")),
            new(DevilContractEffect.WhiteFlash, 0.8m, 2m, Lightning),
            new(DevilContractEffect.SmokeCloud, 0.9m, 6m, Visual: "ADTDevilContractSmoke"),
            new(DevilContractEffect.MouseForm, 1.5m, 8m, Rsi("/Textures/Mobs/Animals/mouse.rsi", "icon-0")),
            new(DevilContractEffect.LizardForm, 1.3m, 8m, Rsi("/Textures/Objects/Fun/Plushies/lizard.rsi", "icon")),
            new(DevilContractEffect.Silence, 0.8m, 8m, Rsi("/Textures/Clothing/Mask/gas.rsi", "icon")),
            new(DevilContractEffect.BloodHaste, 1.1m, 8m, Texture("/Textures/ADT/Vampire/Interface/Actions/rush.png")),
            new(DevilContractEffect.ChronoSlow, 0.9m, 5m, Visual: "EffectDesynchronizer"),
            new(DevilContractEffect.ChronoEcho, 0.2m, 0.8m, Visual: "EffectDesynchronizer"),
            new(DevilContractEffect.Sparkle, 0.2m, 1m, Visual: "PuddleSparkle"),
            new(DevilContractEffect.MagicRumble, 0.2m, null, Sound: new SoundPathSpecifier("/Audio/Magic/rumble.ogg")),
            new(DevilContractEffect.CreamPie, 0.3m, 8m,
                new SpriteSpecifier.Rsi(new ResPath("/Textures/Objects/Consumable/Food/Baked/pie.rsi"), "plain-slice")),
            new(DevilContractEffect.BackwardsSpeech, 0.4m, 10m,
                new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/AdminActions/help-backwards.png"))),
            new(DevilContractEffect.Knockdown, 0.5m, 3m, Knockdown),
            new(DevilContractEffect.SuperSlip, 0.8m, 5m,
                new SpriteSpecifier.Rsi(new ResPath("/Textures/Objects/Specific/Janitorial/soap.rsi"), "omega-4")),
            new(DevilContractEffect.Stun, 1m, 4m, Lightning),
            new(DevilContractEffect.Burn, 1m, null,
                new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/Alerts/Fire/fire.png"))),
            new(DevilContractEffect.Electrocute, 2.5m, 3m,
                new SpriteSpecifier.Rsi(new ResPath("/Textures/Clothing/Hands/Gloves/Color/yellow.rsi"), "icon")),
        }.ToDictionary(card => card.Effect);
}
