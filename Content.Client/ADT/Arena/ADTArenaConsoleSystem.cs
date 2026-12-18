using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaConsoleSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    public event Action<EntityUid>? Updated;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaConsoleComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ADTArenaGamepadComponent, GotEquippedHandEvent>(OnPadEquipped);
        SubscribeLocalEvent<ADTArenaGamepadComponent, GotUnequippedHandEvent>(OnPadUnequipped);
    }

    private void OnState(Entity<ADTArenaConsoleComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Updated?.Invoke(ent);
    }

    private void OnPadEquipped(Entity<ADTArenaGamepadComponent> ent, ref GotEquippedHandEvent args)
    {
        if (ent.Comp.Console is { } console)
            Updated?.Invoke(console);
    }

    private void OnPadUnequipped(Entity<ADTArenaGamepadComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (ent.Comp.Console is { } console)
            Updated?.Invoke(console);
    }

    public ADTArenaTeam? FindHeldTeam(EntityUid console, EntityUid user)
    {
        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (TryComp<ADTArenaGamepadComponent>(held, out var pad) && pad.Console == console)
                return pad.Team;
        }

        return null;
    }
}
