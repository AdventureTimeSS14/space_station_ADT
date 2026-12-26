using Content.Shared.Clothing.Components;
using Content.Shared.Inventory.Events;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Clothing;

public sealed class ClothingGrantingSystem : EntitySystem
{
    [Dependency] private TagSystem _tagSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClothingGrantComponentComponent, GotEquippedEvent>(OnCompEquip);
        SubscribeLocalEvent<ClothingGrantComponentComponent, GotUnequippedEvent>(OnCompUnequip);

        SubscribeLocalEvent<ClothingGrantTagComponent, GotEquippedEvent>(OnTagEquip);
        SubscribeLocalEvent<ClothingGrantTagComponent, GotUnequippedEvent>(OnTagUnequip);
    }

    private void OnCompEquip(Entity<ClothingGrantComponentComponent> ent, ref GotEquippedEvent args)
    {
        if (!TryComp<ClothingComponent>(ent, out var clothing) || !clothing.Slots.HasFlag(args.SlotFlags))
            return;

        var missing = new ComponentRegistry();
        foreach (var (name, entry) in ent.Comp.Components)
        {
            if (HasComp(args.EquipTarget, entry.Component.GetType()))
                continue;

            missing.Add(name, entry);
            ent.Comp.Added.Add(name);
        }

        EntityManager.AddComponents(args.EquipTarget, missing);
    }

    private void OnCompUnequip(Entity<ClothingGrantComponentComponent> ent, ref GotUnequippedEvent args)
    {
        if (ent.Comp.Added.Count == 0)
            return;

        var added = new ComponentRegistry();
        foreach (var name in ent.Comp.Added)
        {
            added.Add(name, ent.Comp.Components[name]);
        }

        ent.Comp.Added.Clear();
        EntityManager.RemoveComponents(args.EquipTarget, added);
    }

    private void OnTagEquip(EntityUid uid, ClothingGrantTagComponent component, GotEquippedEvent args)
    {
        if (!TryComp<ClothingComponent>(uid, out var clothing))
            return;

        if (!clothing.Slots.HasFlag(args.SlotFlags))
            return;

        EnsureComp<TagComponent>(args.EquipTarget);
        _tagSystem.AddTag(args.EquipTarget, component.Tag);

        component.IsActive = true;
    }

    private void OnTagUnequip(EntityUid uid, ClothingGrantTagComponent component, GotUnequippedEvent args)
    {
        if (!component.IsActive)
            return;

        _tagSystem.RemoveTag(args.EquipTarget, component.Tag);

        component.IsActive = false;
    }
}
