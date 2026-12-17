using Content.Shared.ADT.Addiction;
using Content.Shared.ADT.Training;
using Content.Shared.Weapons.Reflect;

namespace Content.Shared.ADT.MartialArts;

public partial class SharedMartialArtsSystem
{
    [Dependency] private StrengthSystem _strength = default!;

    private void InitializeRestrictions()
    {
        SubscribeLocalEvent<MartialArtsKnowledgeComponent, AddictionStateChangedEvent>(OnAddictionStateChanged);
    }

    private void OnAddictionStateChanged(Entity<MartialArtsKnowledgeComponent> ent, ref AddictionStateChangedEvent args)
    {
        if (!_proto.TryIndex<MartialArtPrototype>(ent.Comp.MartialArtsForm.ToString(), out var proto)
            || !proto.BlockingAddictions.Contains(args.Kind))
            return;

        UpdateAddictionBlock(ent, proto);
    }

    private bool TryPopupAddictionBlock(EntityUid user, MartialArtsForms form)
    {
        if (!_proto.TryIndex<MartialArtPrototype>(form.ToString(), out var proto) || !HasBlockingAddiction(user, proto))
            return false;

        if (proto.AddictionBlockedPopup is { } popup)
            _popupSystem.PopupEntity(Loc.GetString(popup), user, user);

        return true;
    }

    private void ApplyMartialArtBonuses(Entity<MartialArtsKnowledgeComponent> ent, MartialArtPrototype proto, bool grantStrength)
    {
        ent.Comp.GrantsStrength |= grantStrength;
        Dirty(ent);

        UpdateAddictionBlock(ent, proto);
    }

    private void RemoveMartialArtBonuses(Entity<MartialArtsKnowledgeComponent> ent)
    {
        if (_proto.TryIndex<MartialArtPrototype>(ent.Comp.MartialArtsForm.ToString(), out var proto)
            && proto.StrengthModifier is { } modifier)
            _strength.RemoveModifier(ent.Owner, modifier);
    }

    private void UpdateAddictionBlock(Entity<MartialArtsKnowledgeComponent> ent, MartialArtPrototype proto)
    {
        var blocked = proto.BlockingAddictions.Count > 0 && HasBlockingAddiction(ent, proto);

        if (proto.BlockingAddictions.Count > 0 && ent.Comp.Blocked != blocked)
        {
            ent.Comp.Blocked = blocked;
            Dirty(ent);
        }

        if (ent.Comp.GrantsStrength && proto.StrengthModifier is { } modifier)
        {
            if (blocked)
                _strength.RemoveModifier(ent.Owner, modifier);
            else
                _strength.AddModifier(ent.Owner, modifier);
        }

        if (proto.ReflectProb <= 0f)
            return;

        var reflect = EnsureComp<ReflectComponent>(ent);
        reflect.ReflectProb = blocked ? 0f : proto.ReflectProb;
        reflect.Spread = proto.ReflectSpread;
        Dirty(ent, reflect);
    }

    private bool HasBlockingAddiction(EntityUid uid, MartialArtPrototype proto)
    {
        if (proto.BlockingAddictions.Count == 0 || !TryComp<AddictionComponent>(uid, out var addiction))
            return false;

        foreach (var channel in addiction.Channels)
        {
            if (channel.WasAddicted && proto.BlockingAddictions.Contains(channel.Kind))
                return true;
        }

        return false;
    }
}
