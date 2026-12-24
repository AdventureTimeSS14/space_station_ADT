using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Popups;
using Content.Shared.Roles.Components;
using Content.Shared.Zombies;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Zombies;

public sealed partial class ZombieSystem
{
    public bool TryCureZombie(Entity<ZombieComponent> ent)
    {
        if (HasComp<IncurableZombieComponent>(ent) || !HasComp<HumanoidProfileComponent>(ent) || _mobState.IsDead(ent))
            return false;

        if (Prototype(ent) is not { } prototype)
            return false;

        var zombie = ent.Comp;

        ClearClassActions(zombie);

        UnZombify(ent, ent, zombie);
        _disease.ReplaceAll(ent, null);

        if (TryComp<HandsComponent>(ent, out var hands))
            SetHandWhitelist((ent, hands), null);

        _npc.SleepNPC(ent);
        RemComp<ZombieComponent>(ent);
        _nightVision.DisableDevices(ent);
        ResetComponents(ent, prototype, zombie.CureResetComponents);

        if (prototype.TryComp<DamageableComponent>(out var damageable, Factory))
            _damageable.SetDamageModifierSetId(ent.Owner, damageable.DamageModifierSetId);

        if (prototype.TryComp<BloodstreamComponent>(out var bloodstream, Factory))
            _bloodstream.SetBloodLossThreshold(ent.Owner, bloodstream.BloodlossThreshold);

        _combat.SetCanDisarm(ent, true);
        _tag.RemoveTag(ent.Owner, InvalidForGlobalSpawnSpellTag);
        _tag.RemoveTag(ent.Owner, CannotSuicideTag);
        _nameMod.RefreshNameModifiers(ent.Owner);
        _identity.QueueIdentityUpdate(ent);
        _movementSpeedModifier.RefreshMovementSpeedModifiers(ent.Owner);

        _popup.PopupEntity(Loc.GetString("adt-zombie-cured"), ent, PopupType.Large);
        ClearZombieRole(ent);
        return true;
    }

    private void ResetComponents(EntityUid uid, EntityPrototype prototype, IEnumerable<string> names)
    {
        var restored = new ComponentRegistry();
        foreach (var name in names)
        {
            if (prototype.Components.TryGetValue(name, out var entry))
                restored[name] = entry;
            else
                RemComp(uid, Factory.GetRegistration(name).Type);
        }

        EntityManager.AddComponents(uid, restored);
    }

    private void ClearZombieRole(EntityUid uid)
    {
        if (!_mind.TryGetMind(uid, out var mindId, out var mind))
            return;

        _role.MindRemoveRole<ZombieRoleComponent>((mindId, mind));

        if (TryComp<ActorComponent>(uid, out var actor))
            _chatMan.DispatchServerMessage(actor.PlayerSession, Loc.GetString("adt-zombie-cured-greeting"));
    }
}
