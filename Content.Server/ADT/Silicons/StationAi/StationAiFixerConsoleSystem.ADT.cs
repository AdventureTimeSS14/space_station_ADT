using Content.Server.Silicons.Laws;
using Content.Shared.Database;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiFixerConsoleSystem
{
    [Dependency] private readonly SiliconLawSystem _laws = default!;
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;

    protected override void ResetLaws(Entity<StationAiFixerConsoleComponent> ent, EntityUid user)
    {
        if (IsActionInProgress(ent) || !_power.IsPowered(ent.Owner))
            return;

        var target = TryGetTarget(ent, out var ai) ? ai : GetInsertedBorgBrain(ent);
        if (!TryComp<SiliconLawProviderComponent>(target, out var provider) || !_laws.TryResetLaws(target.Value, provider))
            return;

        _adminLogger.Add(LogType.SiliconLaw, LogImpact.High, $"{ToPrettyString(user):user} reset the laws of {ToPrettyString(target)} using {ToPrettyString(ent.Owner)}");
        _popup.PopupEntity(Loc.GetString("station-ai-fixer-console-laws-reset"), ent, user);
    }
}
