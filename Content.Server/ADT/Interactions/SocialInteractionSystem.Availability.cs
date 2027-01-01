using System.Linq;
using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Components.PickupHumans;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Interactions;
using Content.Shared.ADT.Systems.PickupHumans;
using Content.Shared.Body;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Speech;
using Content.Shared.Tag;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private PickupHumansSystem _pickup = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedVisualBodySystem _body = default!;
    [Dependency] private TagSystem _tags = default!;

    private static readonly ProtoId<TagPrototype> Telekinesis = "ADTSocialTelekinesis";
    private readonly Dictionary<EntProtoId, bool> _excludedNpcs = new();
    private EmotePrototype[] _emotes = [];
    private SocialInteractionPrototype[] _actions = [];
    private bool _hasGestureActions;
    private float _panelRange;

    private void CacheAvailability()
    {
        _excludedNpcs.Clear();
        _emotes = ProtoMan.EnumeratePrototypes<EmotePrototype>().Where(IsPanelEmote).ToArray();
        _actions = ProtoMan.EnumeratePrototypes<SocialInteractionPrototype>().ToArray();
        _hasGestureActions = false;
        _panelRange = SharedInteractionSystem.InteractionRange;
        foreach (var action in _actions)
        {
            if (action.Range is { } range)
                _panelRange = Math.Max(_panelRange, range);
            _hasGestureActions |= action.HandEmote != null;
        }
    }

    private bool IsExcludedNpc(EntityUid target)
    {
        if (MetaData(target).EntityPrototype is not { } proto)
            return false;
        if (_excludedNpcs.TryGetValue(proto.ID, out var excluded))
            return excluded;

        var exclusions = Rules.ExcludedNpcs;
        foreach (var parent in ProtoMan.EnumerateParents(proto, true))
        {
            if (exclusions.Contains(parent.ID))
                return _excludedNpcs[proto.ID] = true;
        }
        return _excludedNpcs[proto.ID] = false;
    }

    private bool HasHands(EntityUid uid) => TryComp<HandsComponent>(uid, out var hands) && hands.Count > 0;

    private SocialRequirement GetCapabilities(EntityUid uid)
    {
        var result = SocialRequirement.None;
        if (HasHands(uid))
            result |= SocialRequirement.Hands;

        _body.GetInteractionParts(uid, out var hasHead, out var hasTail, out var hasWings);
        if (hasTail)
            result |= SocialRequirement.Tail;
        if (hasWings)
            result |= SocialRequirement.Wings;

        if (hasHead || HasComp<BorgChassisComponent>(uid) ||
            !HasComp<HumanoidProfileComponent>(uid) && HasComp<BodyComponent>(uid))
        {
            var attempt = new IngestionAttemptEvent(IngestionSystem.DefaultFlags);
            RaiseLocalEvent(uid, ref attempt);
            if (!attempt.Cancelled)
                result |= SocialRequirement.Mouth;
        }

        if (_tags.HasTag(uid, Telekinesis))
            result |= SocialRequirement.Telekinesis;
        return result;
    }

    private struct InteractionContext(EntityUid user, EntityUid target)
    {
        public readonly EntityUid User = user;
        public readonly EntityUid Target = target;
        public float DistanceSquared;
        public bool InReach = true;
        public bool CarryOnly;
        public bool Blacklisted;
        public bool CanAct;
        public bool CanEmote;
        public SocialRequirement UserParts;
        public SocialRequirement TargetParts;
        public SocialPanelComponent? Partner;
        public bool PartnerAllowsCustom;

        public readonly bool Self => User == Target;
        public readonly bool Meets(SocialScope scope, bool ownerIsTarget, SocialRequirement from, SocialRequirement to)
        {
            if (scope == SocialScope.Self && !ownerIsTarget || scope == SocialScope.Others && ownerIsTarget)
                return false;

            return (from & UserParts) == from && (to & TargetParts) == to;
        }
    }

    private bool TryGetContext(EntityUid user, EntityUid target, out InteractionContext context)
    {
        context = new InteractionContext(user, target);
        if (TerminatingOrDeleted(user) || TerminatingOrDeleted(target) || !HasComp<ActorComponent>(user) ||
            !_mobs.IsAlive(user) || !TryComp<MobStateComponent>(target, out var mob))
            return false;

        context.CarryOnly = _mobs.IsDead(target, mob);
        if (context.CarryOnly && !HasComp<PickupHumansComponent>(target))
            return false;

        if (!context.Self)
        {
            var origin = _transform.GetMapCoordinates(user);
            var destination = _transform.GetMapCoordinates(target);
            context.DistanceSquared = Vector2.DistanceSquared(origin.Position, destination.Position);
            if (origin.MapId != destination.MapId || context.DistanceSquared > _panelRange * _panelRange ||
                !_interaction.IsAccessible(user, target))
                return false;

            context.InReach = _interaction.InRangeUnobstructed(user, target);
            if (!context.InReach && (context.CarryOnly || !_interaction.InRangeUnobstructed(user, target, _panelRange)))
                return false;
        }

        var playerTarget = HasComp<ActorComponent>(target);
        context.Blacklisted = !playerTarget && IsExcludedNpc(target);
        context.UserParts = GetCapabilities(user);
        var source = GetEmoteSource(user);
        context.CanEmote = !context.Blacklisted && _blocker.CanEmote(source);
        context.CanAct = source == user ? context.CanEmote : !context.Blacklisted && _blocker.CanEmote(user);
        if (!context.CanAct)
            return true;

        context.TargetParts = context.Self ? context.UserParts : GetCapabilities(target);
        if (context.CarryOnly)
            return true;

        TryComp(target, out context.Partner);
        context.PartnerAllowsCustom = !playerTarget || context.Partner is { AllowCustom: true };
        return true;
    }

    private bool CanShowAction(in InteractionContext context, SocialInteractionPrototype action,
        bool showGestures, out HandEmotePrototype? gesture)
    {
        gesture = null;
        if (action.Carry is { } carry)
            return MeetsCarryRequirements(context, action) && _pickup.CanPickup(context.User, context.Target, false, carry.Hands);

        if (!MeetsRequirements(context, action))
            return false;

        if (action.HandEmote is not { } id)
            return true;

        if (!showGestures)
            return false;

        gesture = ResolveGesture(id, context.Target);
        return gesture != null;
    }

    private static bool MeetsRequirements(in InteractionContext context, SocialInteractionPrototype action) =>
        (!context.CarryOnly || action.Carry != null) && action.Messages.Count != 0 &&
        (action.Range is { } range ? context.DistanceSquared <= (float) range * range : context.InReach) &&
        context.Meets(action.Scope, context.Self, action.User, action.Target);

    private bool MeetsCarryRequirements(in InteractionContext context, SocialInteractionPrototype action) =>
        context.InReach && MeetsRequirements(context, action) && HasComp<HumanoidProfileComponent>(context.User);

    private static bool IsPanelEmote(EmotePrototype emote) =>
        emote.Category != EmoteCategory.Invalid && emote.ChatTriggers.Count > 0;

    private bool CanUseEmote(EntityUid user, EmotePrototype emote, SpeechComponent? speech) =>
        (emote.Available || speech?.AllowedEmotes.Contains(emote.ID) == true) &&
        _whitelist.CheckBoth(user, emote.Blacklist, emote.Whitelist);

    private void RefreshPanel(SocialPanelEui panel, SocialPanelComponent comp, in InteractionContext context)
    {
        var state = panel.BeginRefresh();
        panel.EmoteSource = GetEmoteSource(panel.User);
        state.Self = context.Self;
        state.UserName = Identity.Name(panel.User, EntityManager, panel.User);
        state.TargetName = state.Self ? state.UserName : Identity.Name(panel.Target, EntityManager, panel.User);
        state.Blacklisted = context.Blacklisted;
        state.ReactionParts = context.UserParts & (SocialRequirement.Tail | SocialRequirement.Wings);
        if (state.Self && context.CanEmote)
        {
            var speech = CompOrNull<SpeechComponent>(panel.EmoteSource);
            foreach (var emote in _emotes)
            {
                if (CanUseEmote(panel.EmoteSource, emote, speech))
                    state.Emotes.Add(emote.ID);
            }
        }

        if (context.CanAct)
        {
            var showGestures = _hasGestureActions && !context.CarryOnly && context.InReach &&
                TryGetGestureState(context.User, context.Target, out state.Gestures);
            foreach (var action in _actions)
            {
                if (CanShowAction(context, action, showGestures, out _))
                    state.Available.Add(action.ID);
            }

            if (CanUseCustom(context, comp))
            {
                AddCustom(context, comp, state.Self, state.OwnActions);
                if (!state.Self && context.Partner is { } partner)
                    AddCustom(context, partner, true, state.PartnerActions);
            }
        }

        panel.EndRefresh();
    }

    private static bool CanUseCustom(in InteractionContext context, SocialPanelComponent comp) =>
        context.InReach && context.PartnerAllowsCustom && comp.AllowCustom;

    private static void AddCustom(in InteractionContext context, SocialPanelComponent owner, bool ownerIsTarget, List<CustomInteraction> actions)
    {
        foreach (var action in owner.Actions.Values)
        {
            if (context.Meets(action.Scope, ownerIsTarget, action.User, action.Target))
                actions.Add(action);
        }
    }

    private readonly record struct Selection(SocialInteractionPrototype? Action = null, HandEmotePrototype? Gesture = null,
        EmotePrototype? Emote = null, CustomInteraction? Custom = null);

    private bool TrySelect(in InteractionContext context, SocialPanelComponent comp, string key, out Selection selection)
    {
        selection = default;
        if (key.StartsWith(SocialPanelState.EmotePrefix, StringComparison.Ordinal))
        {
            var source = GetEmoteSource(context.User);
            if (!context.Self || !context.CanEmote ||
                !ProtoMan.TryIndex<EmotePrototype>(key[SocialPanelState.EmotePrefix.Length..], out var emote) ||
                !IsPanelEmote(emote) ||
                !CanUseEmote(source, emote, CompOrNull<SpeechComponent>(source)))
                return false;

            selection = new Selection(Emote: emote);
            return true;
        }

        if (!context.CanAct)
            return false;

        var own = key.StartsWith(SocialPanelState.OwnPrefix, StringComparison.Ordinal);
        if (own || key.StartsWith(SocialPanelState.PartnerPrefix, StringComparison.Ordinal))
        {
            var owner = own ? comp : context.Partner;
            var prefix = own ? SocialPanelState.OwnPrefix : SocialPanelState.PartnerPrefix;
            if (!CanUseCustom(context, comp) || owner == null || !own && context.Self ||
                !owner.Actions.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key.AsSpan(prefix.Length), out var custom) ||
                !context.Meets(custom.Scope, !own || context.Self, custom.User, custom.Target))
                return false;

            selection = new Selection(Custom: custom);
            return true;
        }

        if (!ProtoMan.TryIndex<SocialInteractionPrototype>(key, out var action))
            return false;
        var canGesture = action.HandEmote != null && context.InReach &&
            TryGetGestureState(context.User, context.Target, out var gestures) && gestures.CanUse(key);
        if (!CanShowAction(context, action, canGesture, out var gesture))
            return false;

        selection = new Selection(action, gesture);
        return true;
    }
}
