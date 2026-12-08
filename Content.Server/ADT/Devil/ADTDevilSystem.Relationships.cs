using Content.Server.Chat.Systems;
using Content.Shared.ADT.Devil;
using System.Numerics;
using Content.Shared.Camera;
using Content.Shared.Chat;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private SharedCameraRecoilSystem _withdrawalRecoil = default!;
    [Dependency] private SharedMeleeWeaponSystem _contractMelee = default!;
    [Dependency] private ChatSystem _relationshipChat = default!;

    private static readonly ProtoId<DamageTypePrototype> WithdrawalDamage = "Blunt";
    private TimeSpan _nextRelationshipCheck;

    private bool TryResolveRelationshipTarget(DevilContractChoice choice, out EntityUid partner)
    {
        if (choice.RelationshipTarget is { } net && TryGetEntity(net, out var entity) && !TerminatingOrDeleted(entity))
        {
            partner = entity.Value;
            return true;
        }

        partner = default;
        return false;
    }

    private bool CanResolveRelationship(DevilContractChoice choice, EntityUid target) =>
        !DevilContractRules.IsRelationship(choice.Effect) ||
        (TryResolveRelationshipTarget(choice, out var partner) && partner != target &&
         _mobState.IsAlive(partner) && OnSameGrid(target, partner));

    private bool ApplyRelationship(DevilContractChoice choice, EntityUid target)
    {
        if (!TryResolveRelationshipTarget(choice, out var partner) || !_mobState.IsAlive(partner))
            return false;

        var relationship = EnsureComp<ADTDevilRelationshipComponent>(target);
        ReleaseRelationshipPacifism(target, relationship);
        relationship.Partner = partner;
        relationship.Effect = choice.Effect;
        relationship.Safe = null;
        relationship.WithdrawalTicks = 0;
        relationship.GraceUntil = _timing.CurTime + TimeSpan.FromSeconds(30);
        relationship.NextReaction = _timing.CurTime;
        return true;
    }

    private void ReleaseRelationshipPacifism(EntityUid subject, ADTDevilRelationshipComponent relationship)
    {
        if (relationship.Pacification is { } pacified &&
            TryComp<PacifiedComponent>(subject, out var current) && current == pacified)
            RemComp<PacifiedComponent>(subject);
        relationship.Pacification = null;
    }

    private void UpdateRelationships(TimeSpan now)
    {
        if (now < _nextRelationshipCheck)
            return;

        _nextRelationshipCheck = now + TimeSpan.FromSeconds(0.5);
        var query = EntityQueryEnumerator<ADTDevilRelationshipComponent>();
        while (query.MoveNext(out var subject, out var relation))
        {
            if (TerminatingOrDeleted(relation.Partner))
            {
                ReleaseRelationshipPacifism(subject, relation);
                RemCompDeferred<ADTDevilRelationshipComponent>(subject);
                continue;
            }

            if (!_mobState.IsAlive(subject))
            {
                ReleaseRelationshipPacifism(subject, relation);
                continue;
            }

            var partner = relation.Partner;
            var distance = Transform(subject).Coordinates.TryDistance(EntityManager, Transform(partner).Coordinates, out var measured)
                ? measured : float.PositiveInfinity;
            var name = Name(partner);
            if (relation.Effect == DevilContractEffect.Hatred)
            {
                if (now < relation.NextReaction)
                    continue;

                relation.NextReaction = now + TimeSpan.FromSeconds(8);
                RelationshipMessage(subject, name, "hatred");
                ShakeWithdrawal(subject, 0.18f);
                if (_mobState.IsAlive(partner) && _contractMelee.TryGetWeapon(subject, out var weapon, out var melee) &&
                    _contractInteraction.InRangeUnobstructed(subject, partner, range: melee.Range))
                {
                    _contractMelee.AttemptLightAttack(subject, weapon, melee, partner);
                    _relationshipChat.TrySendInGameICMessage(subject,
                        Loc.GetString($"adt-devil-rp-hatred-shout-{_rebirthRandom.Next(1, 4)}"), InGameICChatType.Speak, hideChat: false);
                }
                continue;
            }

            var love = relation.Effect == DevilContractEffect.Love;
            var safe = love ? distance <= 2f : distance > 10f;
            if (love && safe && !HasComp<PacifiedComponent>(subject))
                relation.Pacification = EnsureComp<PacifiedComponent>(subject);
            else if (!safe)
                ReleaseRelationshipPacifism(subject, relation);

            if (relation.Safe != safe)
            {
                if (!safe)
                {
                    relation.GraceUntil = now + TimeSpan.FromSeconds(love ? 30 : 0);
                    RelationshipMessage(subject, name, love ? "love" : "separation");
                }
                if (safe)
                    relation.WithdrawalTicks = 0;
                relation.Safe = safe;
                relation.NextReaction = safe ? now + TimeSpan.FromSeconds(8) : relation.GraceUntil;
            }

            if (now < relation.NextReaction)
                continue;

            relation.NextReaction = now + TimeSpan.FromSeconds(8);
            if (safe || now < relation.GraceUntil)
                continue;

            RelationshipMessage(subject, name, love ? "love" : "separation");
            relation.WithdrawalTicks = Math.Min(8, relation.WithdrawalTicks + 1);
            ShakeWithdrawal(subject, 0.18f + relation.WithdrawalTicks * 0.035f);
            var damage = new DamageSpecifier(_devilPrototypes.Index(WithdrawalDamage), relation.WithdrawalTicks);
            _damage.TryChangeDamage(subject, damage);
        }
    }

    private void ShakeWithdrawal(EntityUid subject, float intensity)
    {
        var angle = _rebirthRandom.NextFloat(0f, MathF.Tau);
        _withdrawalRecoil.KickCamera(subject, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * intensity);
    }

    private void RelationshipMessage(EntityUid subject, string name, string kind)
    {
        var text = Loc.GetString($"adt-devil-rp-{kind}-{_rebirthRandom.Next(1, 4)}", ("target", name));
        _popup.PopupEntity(text, subject, subject, PopupType.LargeCaution);
    }
}

[RegisterComponent]
public sealed partial class ADTDevilRelationshipComponent : Component
{
    public EntityUid Partner;
    public DevilContractEffect Effect;
    public bool? Safe;
    public TimeSpan GraceUntil;
    public TimeSpan NextReaction;
    public int WithdrawalTicks;
    public PacifiedComponent? Pacification;
}
