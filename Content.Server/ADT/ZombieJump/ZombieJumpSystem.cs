using Content.Shared.ADT.ZombieJump;
using Content.Shared.Stunnable;

namespace Content.Server.ADT.ZombieJump;
public sealed partial class ZombieJumpSystem : SharedZombieJumpSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    public bool CanJump(EntityUid uid)
    {
        return !Standing.IsDown(uid) && !Gravity.IsWeightless(uid);
    }

    protected override void TryStunAndKnockdown(EntityUid uid, TimeSpan duration)
    {
        _stun.TryAddStunDuration(uid, TimeSpan.FromSeconds(1));

        if (TryComp(uid, out StunVisualsComponent? starsComp) &&
            TryComp(uid, out AppearanceComponent? appearance))
        {
            _appearance.SetData(uid, SharedStunSystem.StunVisuals.SeeingStars, true, appearance);
        }

        if (duration > TimeSpan.FromSeconds(1))
        {
            _stun.TryKnockdown(uid, duration, force: true);
        }
    }
}
