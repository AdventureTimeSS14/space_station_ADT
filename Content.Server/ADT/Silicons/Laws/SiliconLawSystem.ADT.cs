using System.Linq;
using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.Chat.Managers;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Chat;
using Content.Shared.Emag.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Silicons.Laws;

[ByRefEvent]
public readonly record struct SiliconLawsChangedEvent;

public sealed partial class SiliconLawSystem
{
    private static readonly ProtoId<NpcFactionPrototype> NanoTrasenFaction = "NanoTrasen";

    private bool TryGetSiliconMind(EntityUid uid, out EntityUid mindId)
    {
        if (_mind.TryGetMind(uid, out mindId, out _))
            return true;

        return _borg.TryGetHostBorgChassis(uid, out var chassis) && _mind.TryGetMind(chassis, out mindId, out _);
    }

    private bool IsHostBorgEmagged(EntityUid uid)
    {
        return _borg.TryGetHostBorgChassis(uid, out var chassis) && _emag.CheckFlag(chassis, EmagType.Interaction);
    }

    private void NotifySubverted(ICommonSession session)
    {
        var msg = Loc.GetString("laws-notify-subverted");
        var wrappedMessage = Loc.GetString("chat-manager-server-wrap-message", ("message", msg));
        _chatManager.ChatMessageToOne(ChatChannel.Server, msg, wrappedMessage, default, false, session.Channel, colorOverride: Color.Red);
    }

    public void NotifyHostBorgSubverted(EntityUid provider)
    {
        if (_borg.TryGetHostBorgChassis(provider, out var chassis)
            && TryComp<ActorComponent>(chassis, out var actor))
        {
            NotifySubverted(actor.PlayerSession);
        }
    }

    public bool TryResetLaws(EntityUid uid, SiliconLawProviderComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return false;

        if (HasComp<AiRemoteBrainComponent>(uid))
            return false;

        SetLaws(component.Laws, uid);

        if (component.Subverted)
        {
            component.Subverted = false;

            if (TryGetSiliconMind(uid, out var mindId))
                RemoveSubvertedSiliconRole(mindId);
        }

        return true;
    }

    public bool CanSyncLaws(EntityUid borg)
    {
        if (HasComp<SiliconLawProviderComponent>(borg))
            return false;

        return CompOrNull<ADTBorgAiLinkComponent>(borg) is not { } link
            || (link.AiLinkEnabled && link.LawSyncEnabled);
    }

    private Entity<SiliconLawProviderComponent>? GetLawSyncTarget(EntityUid borg)
    {
        if (!CanSyncLaws(borg))
            return null;

        return _borg.TryGetBorgBrain(borg, out var brain)
               && TryComp(brain, out SiliconLawProviderComponent? brainLaws)
            ? (brain, brainLaws)
               : null;
    }

    private void SynchronizeLinkedLaws(EntityUid provider, List<SiliconLaw> laws)
    {
        var changed = new SiliconLawsChangedEvent();
        RaiseLocalEvent(provider, ref changed, broadcast: false);

        if (TryComp<StationAiHeldComponent>(provider, out var held))
        {
            UpdateBorgsNTLaws(laws);

            if (held.CurrentConnectedEntity is { } borg
                && GetLawSyncTarget(borg) is { } borgBrain)
            {
                SetLawsSilent(laws, borgBrain);
            }
        }
    }

    private void UpdateBorgsNTLaws(List<SiliconLaw> newLaws)
    {
        var headRevs = AllEntityQuery<SiliconLawProviderComponent, NpcFactionMemberComponent>();
        while (headRevs.MoveNext(out var uid, out var lawprov, out _))
        {
            if (_faction.IsMember(uid, NanoTrasenFaction) && lawprov.Lawset != null)
                SetLawsSilent(newLaws, uid);
        }

        var borgs = AllEntityQuery<BorgChassisComponent, NpcFactionMemberComponent>();
        while (borgs.MoveNext(out var uid, out _, out _))
        {
            if (_faction.IsMember(uid, NanoTrasenFaction)
                && GetLawSyncTarget(uid) is { } brain
                && !brain.Comp.Subverted)
            {
                SetLawsSilent(newLaws, brain);
            }
        }
    }

    public void SetLawsSilent(List<SiliconLaw> newLaws, EntityUid target, SoundSpecifier? cue = null)
    {
        if (!TryComp<SiliconLawProviderComponent>(target, out var component))
            return;

        if (component.Lawset == null)
            component.Lawset = new SiliconLawset();

        component.Lawset.Laws = newLaws.Select(law => law.ShallowClone()).ToList();
        var changed = new SiliconLawsChangedEvent();
        RaiseLocalEvent(target, ref changed, broadcast: false);
    }
}
