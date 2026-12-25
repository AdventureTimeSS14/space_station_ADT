using Content.Shared.UserInterface;

namespace Content.Shared.Zombies;

public abstract partial class SharedZombieSystem
{
    private void InitializeInteraction()
    {
        SubscribeLocalEvent<ZombieComponent, UserOpenActivatableUIAttemptEvent>(OnOpenUiAttempt);
    }

    private void OnOpenUiAttempt(Entity<ZombieComponent> ent, ref UserOpenActivatableUIAttemptEvent args)
    {
        args.Cancel();
    }
}
