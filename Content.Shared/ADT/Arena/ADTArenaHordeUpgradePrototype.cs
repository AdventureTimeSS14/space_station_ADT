using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Arena;

[Prototype("arenaHordeUpgrade")]
public sealed partial class ADTArenaHordeUpgradePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public SpriteSpecifier Icon = SpriteSpecifier.Invalid;

    [DataField]
    public int MaxLevel = 5;

    [DataField]
    public ADTArenaHordeWeapon? Weapon;

    [DataField]
    public ADTArenaHordePassive? Passive;

    [DataField]
    public ProtoId<ADTArenaHordeUpgradePrototype>? EvolvesFrom;

    [DataField]
    public ProtoId<ADTArenaHordeUpgradePrototype>? Requires;

    [DataField]
    public float Damage;

    [DataField]
    public float DamagePerLevel;

    [DataField]
    public float Cooldown = 1f;

    [DataField]
    public float CooldownPerLevel;

    [DataField]
    public int Amount = 1;

    [DataField]
    public List<int> AmountLevels = new();

    [DataField]
    public float Area = 1f;

    [DataField]
    public float AreaPerLevel;

    [DataField]
    public float Speed = 8f;

    [DataField]
    public float Range = 7f;

    [DataField]
    public int Pierce = 1;

    [DataField]
    public List<int> PierceLevels = new();

    [DataField]
    public float Duration = 1.5f;

    [DataField]
    public float Knockback = 0.5f;

    [DataField]
    public float Value;

    [DataField]
    public EntProtoId? Projectile;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? Turret;

    [DataField]
    public float Interval = 0.6f;

    [DataField]
    public SoundSpecifier? Sound;

    public float GetDamage(int level)
    {
        return Damage * (1f + DamagePerLevel * (level - 1));
    }

    public float GetCooldown(int level)
    {
        return Cooldown * Math.Max(0.25f, 1f - CooldownPerLevel * (level - 1));
    }

    public int GetAmount(int level)
    {
        var amount = Amount;

        foreach (var threshold in AmountLevels)
        {
            if (level >= threshold)
                amount++;
        }

        return amount;
    }

    public float GetArea(int level)
    {
        return Area * (1f + AreaPerLevel * (level - 1));
    }

    public int GetPierce(int level)
    {
        var pierce = Pierce;

        foreach (var threshold in PierceLevels)
        {
            if (level >= threshold)
                pierce++;
        }

        return pierce;
    }
}
