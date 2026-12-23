using System.Linq;
using Content.Shared.Chat.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Eui;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Interactions;

[Serializable, NetSerializable]
public sealed class OpenSocialPanelEvent(NetEntity target) : EntityEventArgs
{
    public NetEntity Target = target;
}

[Serializable, NetSerializable]
public readonly record struct SocialReactionSelection(string Id, bool Hidden = false);

[Serializable, NetSerializable]
public sealed class SocialPreferencesEvent(NetEntity user, bool allowCustom, List<CustomInteraction> actions)
    : EntityEventArgs
{
    public NetEntity User = user;
    public bool AllowCustom = allowCustom;
    public List<CustomInteraction> Actions = actions;
    public Dictionary<string, SocialActionOverride>? Overrides;
    public Dictionary<SocialReaction, SocialReactionSelection> Reactions = new();
}

[Serializable, NetSerializable]
public readonly record struct SocialGestureState(bool Busy, ProtoId<SocialInteractionPrototype>? Incoming = null,
    uint IncomingOfferId = SocialGestureState.NoOfferId)
{
    public const uint NoOfferId = 0;

    public bool CanUse(string key) => !Busy || Incoming?.Id == key;
}

[Serializable, NetSerializable]
public sealed class SocialPanelState : EuiStateBase
{
    public string UserName = string.Empty;
    public string TargetName = string.Empty;
    public bool Self;
    public bool Blacklisted;
    public SocialRequirement ReactionParts;
    public List<ProtoId<SocialInteractionPrototype>> Available = new();
    public List<ProtoId<EmotePrototype>> Emotes = new();
    public List<CustomInteraction> OwnActions = new();
    public List<CustomInteraction> PartnerActions = new();
    public SocialGestureState Gestures;

    public const string EmotePrefix = "emote:";
    public const string OwnPrefix = "mine:";
    public const string PartnerPrefix = "partner:";

    public static ResPath IconPath(string icon) => new($"/Textures/ADT/Interface/Interactions/{icon}.png");

    public bool HasSameRows(SocialPanelState other) =>
        TargetName == other.TargetName && UserName == other.UserName && Self == other.Self &&
        Available.SequenceEqual(other.Available) && Emotes.SequenceEqual(other.Emotes) &&
        SameActions(OwnActions, other.OwnActions) && SameActions(PartnerActions, other.PartnerActions);

    private static bool SameActions(List<CustomInteraction> left, List<CustomInteraction> right)
    {
        if (left.Count != right.Count)
            return false;
        for (var i = 0; i < left.Count; i++)
        {
            if (!left[i].Matches(right[i]))
                return false;
        }
        return true;
    }
}

[Serializable, NetSerializable]
public sealed class SocialPanelCommand(string key, bool hidden, bool answer = false, uint offerId = SocialGestureState.NoOfferId,
    string? revision = null)
    : EuiMessageBase
{
    public const int MaxKeyLength = 128;
    public const int MaxRevisionLength = 64;
    public string Key = key;
    public bool Hidden = hidden;
    public bool Answer = answer;
    public uint OfferId = offerId;
    public string? Revision = revision;
}

[Serializable, NetSerializable]
public sealed class SetSocialOverrideEvent(NetEntity user, string key, SocialActionOverride? value) : EntityEventArgs
{
    public readonly NetEntity User = user;
    public readonly string Key = key;
    public readonly SocialActionOverride? Value = value;
}

[Serializable, NetSerializable]
public sealed class FocusSocialPanel : EuiMessageBase;

[Serializable, NetSerializable]
public sealed partial class SocialCarryDoAfterEvent : DoAfterEvent
{
    [DataField] public ProtoId<SocialInteractionPrototype> Action;
    [DataField] public bool Hidden;

    public override DoAfterEvent Clone() => new SocialCarryDoAfterEvent { Action = Action, Hidden = Hidden };
}
