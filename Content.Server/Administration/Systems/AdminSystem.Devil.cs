using Content.Server.Administration.Logs;
using Content.Shared.ADT.Devil;
using Content.Shared.Administration;
using Content.Shared.Database;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Administration.Systems;

public sealed partial class AdminSystem
{
    [Dependency] private readonly IAdminLogManager _devilAdminLog = default!;

    private static readonly EntProtoId DevilRole = "ADTMindRoleDevil";

    public void TryMakeDevil(ICommonSession admin, NetUserId userId, EntityUid? expectedTarget = null)
    {
        if (!_adminManager.HasAdminFlag(admin, AdminFlags.Fun))
            return;

        if (!_playerManager.TryGetSessionById(userId, out var session) ||
            session.AttachedEntity is not { } target ||
            (expectedTarget != null && target != expectedTarget) ||
            !_minds.TryGetMind(target, out var mindId, out var mind) ||
            mind.OwnedEntity != target ||
            mind.UserId != session.UserId)
        {
            _chat.DispatchServerMessage(admin, Loc.GetString("player-panel-make-devil-no-character"));
            return;
        }

        if (_role.MindHasRole<ADTDevilRoleComponent>(mindId))
        {
            _chat.DispatchServerMessage(admin, Loc.GetString("player-panel-make-devil-already-assigned"));
            return;
        }

        _role.MindAddRole(mindId, DevilRole, mind);
        _devilAdminLog.Add(LogType.Action, LogImpact.High,
            $"{admin:actor} made {ToPrettyString(target):subject} a Devil");
        _chat.DispatchServerMessage(admin, Loc.GetString("player-panel-make-devil-success", ("player", session.Name)));
    }
}
