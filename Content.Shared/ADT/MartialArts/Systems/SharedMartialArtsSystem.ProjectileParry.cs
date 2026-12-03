using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.ADT.Throwing;
using Content.Shared.Hands.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Random.Helpers;
using Robust.Shared.Audio;
using Robust.Shared.Physics.Components;

namespace Content.Shared.ADT.MartialArts;

public abstract partial class SharedMartialArtsSystem
{
    private const string ParryGlovesSlot = "gloves";

    private void InitializeProjectileParry()
    {
        SubscribeLocalEvent<HandsComponent, ADTThrowHitAttemptEvent>(OnParryThrowHitAttempt);
        SubscribeAllEvent<ADTProjectileParryStanceEvent>(OnParryStanceRequest);
    }

    public bool HasActiveParry(EntityUid uid)
    {
        if (_inventory.TryGetSlotEntity(uid, ParryGlovesSlot, out var gloves)
            && TryComp<ADTProjectileParryComponent>(gloves, out var glovesParry)
            && glovesParry.Parry.CatchChance > 0f)
            return true;

        return TryGetMartialArtParry(uid, out var artParry) && artParry.CatchChance > 0f;
    }

    private bool TryGetMartialArtParry(EntityUid uid, [NotNullWhen(true)] out ADTProjectileParryData? parry)
    {
        parry = null;
        if (!TryComp<MartialArtsKnowledgeComponent>(uid, out var knowledge)
            || knowledge.Blocked
            || !CanUseMartialArtInArea((uid, knowledge))
            || !_proto.TryIndex<MartialArtPrototype>(knowledge.MartialArtsForm.ToString(), out var art))
            return false;

        parry = art.ProjectileParry;
        return parry != null;
    }

    private void OnParryStanceRequest(ADTProjectileParryStanceEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        if (!msg.Active)
        {
            RemComp<ADTProjectileParryStanceComponent>(user);
            return;
        }

        if (!HasActiveParry(user))
            return;

        EnsureComp<ADTProjectileParryStanceComponent>(user);
    }

    private void OnParryThrowHitAttempt(Entity<HandsComponent> ent, ref ADTThrowHitAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        var catchChance = 0f;
        var deflectChance = 0f;
        var deflectSpeed = 0f;
        SoundSpecifier? catchSound = null;
        SoundSpecifier? deflectSound = null;

        if (_inventory.TryGetSlotEntity(ent, ParryGlovesSlot, out var gloves)
            && TryComp<ADTProjectileParryComponent>(gloves, out var glovesParry))
        {
            ApplyParryData(glovesParry.Parry, args.Thrown, ref catchChance, ref deflectChance, ref deflectSpeed, ref catchSound, ref deflectSound);
        }

        if (TryGetMartialArtParry(ent, out var artParry))
        {
            ApplyParryData(artParry, args.Thrown, ref catchChance, ref deflectChance, ref deflectSpeed, ref catchSound, ref deflectSound);
        }

        if (catchChance <= 0f && deflectChance <= 0f)
            return;

        if (_mobState.IsIncapacitated(ent)
            || _standingState.IsDown(ent.Owner)
            || !_blocker.CanInteract(ent, null))
            return;

        var netUser = GetNetEntity(ent);
        var netThrown = GetNetEntity(args.Thrown);

        if (catchChance > 0f
            && HasComp<ADTProjectileParryStanceComponent>(ent)
            && _hands.TryGetEmptyHand((ent, ent.Comp), out _)
            && SharedRandomExtensions.PredictedProb(_timing, catchChance, netThrown, netUser)
            && _hands.TryPickupAnyHand(ent, args.Thrown, handsComp: ent.Comp, animate: false))
        {
            _thrownItem.StopThrow(args.Thrown, args.Component);
            args.Cancelled = true;
            ParryFeedback(ent, args.Thrown, "adt-projectile-parry-catch", catchSound);
            return;
        }

        if (deflectChance <= 0f
            || !SharedRandomExtensions.PredictedProb(_timing, deflectChance, netUser, netThrown))
            return;

        var direction = Vector2.Zero;
        if (TryComp<PhysicsComponent>(args.Thrown, out var physics))
            direction = physics.LinearVelocity;

        _thrownItem.StopThrow(args.Thrown, args.Component);
        args.Cancelled = true;

        if (physics != null)
        {
            if (direction.LengthSquared() > 0f)
                direction = Vector2.Normalize(direction);

            var side = new Vector2(-direction.Y, direction.X);
            if (SharedRandomExtensions.PredictedProb(_timing, 0.5f, netThrown))
                side = -side;

            var velocity = (side - direction * 0.3f) * deflectSpeed;
            _physics.SetLinearVelocity(args.Thrown, velocity, body: physics);
        }

        ParryFeedback(ent, args.Thrown, "adt-projectile-parry-deflect", deflectSound);
    }

    private void ApplyParryData(ADTProjectileParryData data,
        EntityUid thrown,
        ref float catchChance,
        ref float deflectChance,
        ref float deflectSpeed,
        ref SoundSpecifier? catchSound,
        ref SoundSpecifier? deflectSound)
    {
        if (!_whitelist.IsValid(data.Whitelist, thrown))
            return;

        if (data.CatchChance > catchChance)
        {
            catchChance = data.CatchChance;
            catchSound = data.CatchSound;
        }

        if (data.DeflectChance > deflectChance)
        {
            deflectChance = data.DeflectChance;
            deflectSpeed = data.DeflectSpeed;
            deflectSound = data.DeflectSound;
        }
    }

    private void ParryFeedback(EntityUid user, EntityUid thrown, string locPrefix, SoundSpecifier? sound)
    {
        if (_netManager.IsClient)
            return;

        var selfMessage = Loc.GetString($"{locPrefix}-self", ("item", thrown));
        var othersMessage = Loc.GetString($"{locPrefix}-others", ("item", thrown), ("user", Identity.Entity(user, EntityManager)));
        _popupSystem.PopupEntity(selfMessage, othersMessage, user, user);
        _audio.PlayPvs(sound, user);
    }
}
