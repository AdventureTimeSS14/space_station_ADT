namespace Content.Shared.ADT.Humanoid;

public abstract class SharedADTCharacterHeightSystem : EntitySystem
{
    public void SetHeight(EntityUid uid, float height)
    {
        if (!TryComp<ADTCharacterHeightComponent>(uid, out var comp))
        {
            if (MathHelper.CloseTo(height, 1f))
                return;

            comp = AddComp<ADTCharacterHeightComponent>(uid);
        }

        if (comp.Height.Equals(height))
            return;

        comp.Height = height;
        Dirty(uid, comp);
        UpdateVisuals((uid, comp));
    }

    public float GetHeight(EntityUid uid)
    {
        if (!TryComp<ADTCharacterHeightComponent>(uid, out var comp))
            return 1f;

        return comp.Height;
    }

    protected virtual void UpdateVisuals(Entity<ADTCharacterHeightComponent> ent)
    {
    }
}
