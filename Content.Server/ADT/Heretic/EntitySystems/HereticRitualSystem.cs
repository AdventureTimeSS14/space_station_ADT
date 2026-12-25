using Content.Server.Chat.Managers;
using Content.Server.Heretic.Components;
using Content.Server.Heretic.Components.PathSpecific;
using Content.Server.Heretic.Ritual;
using Content.Shared.ADT.Heretic.Prototypes;
using Content.Shared.Chat;
using Content.Shared.Heretic.Prototypes;
using Content.Shared.Heretic;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using System.Text;
using System.Linq;
using Content.Shared.Examine;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Stacks;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Heretic.EntitySystems;

public sealed partial class HereticRitualSystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly HereticSystem _heretic = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _uiSystem = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedStackSystem _stack = default!;
    [Dependency] private readonly GhoulSystem _ghoul = default!;
    [Dependency] private readonly IChatManager _chatManager = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly TagSystem _tag = default!;

    public SoundSpecifier RitualSuccessSound = new SoundPathSpecifier("/Audio/ADT/Heretic/castsummon.ogg");

    public HereticRitualPrototype GetRitual(ProtoId<HereticRitualPrototype>? id)
    {
        if (id == null) throw new ArgumentNullException();
        return _proto.Index<HereticRitualPrototype>(id);
    }

    /// <summary>
    ///     Try to perform a selected ritual
    /// </summary>
    /// <returns> If the ritual succeeded or not </returns>
    public bool TryDoRitual(EntityUid performer,
        EntityUid mind,
        HereticComponent heretic,
        EntityUid platform,
        ProtoId<HereticRitualPrototype> ritualId)
    {
        // here i'm introducing locals for basically everything
        // because if i access stuff directly shit is bound to break.
        // please don't access stuff directly from the prototypes or else shit will break.
        // regards

        var rit = _proto.Index(ritualId);

        List<EntityUid>? limited = null;
        var exists = false;

        if (rit.Limit > 0)
            limited = heretic.LimitedTransmutations.GetOrNew(ritualId, out exists);

        if (limited != null)
        {
            if (exists)
                limited.RemoveAll(x => !Exists(x));

            if (limited.Count >= rit.Limit)
            {
                _popup.PopupEntity(Loc.GetString("heretic-ritual-fail-limit"), platform, performer);
                return false;
            }
        }

        var lookup = _lookup.GetEntitiesInRange(platform, 1.5f);

        var missingList = new Dictionary<string, float>();
        var toDelete = new List<EntityUid>();
        var toSplit = new List<(Entity<StackComponent> ent, int amount)>();

        var behaviors = rit.CustomBehaviors ?? new();
        var required = GetRequirements(rit);

        foreach (var behavior in behaviors)
        {
            var ritData = new RitualData(performer, platform, (mind, heretic), ritualId, EntityManager, limited, rit.Limit);

            if (!behavior.Execute(ritData, out var missingStr))
            {
                if (missingStr != null)
                    _popup.PopupEntity(missingStr, platform, performer);
                return false;
            }
        }

        foreach (var look in lookup)
        {
            if (look == performer || _container.IsEntityInContainer(look))
                continue;

            foreach (var key in required.Keys.ToList())
            {
                if (required[key] <= 0 || !IsRequirementMet(look, key, rit))
                    continue;

                TryComp(look, out StackComponent? stack);
                var amount = stack == null ? 1 : Math.Min(stack.Count, required[key]);

                required[key] -= amount;

                if (stack == null || stack.Count <= amount)
                    toDelete.Add(look);
                else
                    toSplit.Add(((look, stack), amount));
            }
        }

        foreach (var (key, amount) in required)
        {
            if (amount > 0)
                missingList.Add(key, amount);
        }

        // are we missing anything?
        if (missingList.Count > 0)
        {
            // we are! notify the performer about that!
            var sb = new StringBuilder();
            for (int i = 0; i < missingList.Keys.Count; i++)
            {
                var key = missingList.Keys.ToList()[i];
                var missing = $"{GetRitualItemName(key)} x{missingList[key]}";

                // makes a nice, list, of, missing, items.
                if (i != missingList.Count - 1)
                    sb.Append($"{missing}, ");
                else sb.Append(missing);
            }

            _popup.PopupEntity(Loc.GetString("heretic-ritual-fail-items", ("itemlist", sb.ToString())), platform, performer);
            return false;
        }

        // yay! ritual successfull!

        // reset fields to their initial values
        // BECAUSE FOR SOME REASON IT DOESN'T FUCKING WORK OTHERWISE!!!

        // finalize all of the custom ones
        foreach (var behavior in behaviors)
        {
            var ritData = new RitualData(performer, platform, (mind, heretic), ritualId, EntityManager, limited, rit.Limit);
            behavior.Finalize(ritData);
        }

        // ya get some, ya lose some
        foreach (var ent in toDelete)
            QueueDel(ent);

        foreach (var ((ent, stack), amount) in toSplit)
        {
            _stack.SetCount(ent, stack.Count - amount, stack);
        }

        var ghoulQuery = GetEntityQuery<GhoulComponent>();

        // add stuff
        var output = rit.Output ?? new();
        foreach (var ent in output.Keys)
        {
            for (var i = 0; i < output[ent]; i++)
            {
                var spawned = Spawn(ent, Transform(platform).Coordinates);

                if (ghoulQuery.TryComp(spawned, out var ghoul))
                    _ghoul.SetBoundHeretic(spawned, performer);

                if (TryComp(spawned, out LabyrinthPortalComponent? labyrinthPortal))
                    labyrinthPortal.HereticMind = mind;

                if (limited == null)
                    continue;

                limited.Add(spawned);
                if (limited.Count >= rit.Limit)
                    break;
            }
        }

        if (rit.OutputEvent != null)
            RaiseLocalEvent(mind, rit.OutputEvent, true);

        if (rit.OutputKnowledge != null)
            _heretic.TryAddKnowledge((mind, heretic),  rit.OutputKnowledge.Value, performer);

        return true;
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticRitualRuneComponent, InteractHandEvent>(OnInteract);
        SubscribeLocalEvent<HereticRitualRuneComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<HereticRitualRuneComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<HereticRitualRuneComponent, HereticRitualMessage>(OnRitualChosenMessage);
    }

    private void OnInteract(Entity<HereticRitualRuneComponent> ent, ref InteractHandEvent args)
    {
        if (!_heretic.TryGetHereticComponent(args.User, out var heretic, out var mind))
            return;

        if (heretic.KnownRituals.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("heretic-ritual-norituals"), args.User, args.User);
            return;
        }

        _uiSystem.OpenUi(ent.Owner, HereticRitualRuneUiKey.Key, args.User);
    }

    private void OnRitualChosenMessage(Entity<HereticRitualRuneComponent> ent, ref HereticRitualMessage args)
    {
        var user = args.Actor;

        if (!_heretic.TryGetHereticComponent(user, out var heretic, out _) || !heretic.KnownRituals.Contains(args.ProtoId))
            return;

        heretic.ChosenRitual = args.ProtoId;

        var ritualName = Loc.GetString(GetRitual(heretic.ChosenRitual).LocName);
        _popup.PopupEntity(Loc.GetString("heretic-ritual-switch", ("name", ritualName)), user, user);

        SendRitualRequirements(user, GetRitual(heretic.ChosenRitual.Value));
    }

    private void OnInteractUsing(Entity<HereticRitualRuneComponent> ent, ref InteractUsingEvent args)
    {
        if (!_heretic.TryGetHereticComponent(args.User, out var heretic, out var mind))
            return;

        if (!HasComp<MansusGraspComponent>(args.Used))
            return;

        // ADT: the rune consumes the interaction so the grasp is not spent and gets no cooldown
        args.Handled = true;

        if (heretic.ChosenRitual == null)
        {
            _popup.PopupEntity(Loc.GetString("heretic-ritual-noritual"), args.User, args.User);
            return;
        }

        if (_timing.CurTime < ent.Comp.NextRitualTime)
            return;

        var successAnimation = _proto.Index(heretic.ChosenRitual.Value).RuneSuccessAnimation;

        if (!TryDoRitual(args.User, mind, heretic, ent, heretic.ChosenRitual.Value))
            return;

        ent.Comp.NextRitualTime = _timing.CurTime + TimeSpan.FromSeconds(1);
        Dirty(ent);

        if (successAnimation)
            RitualSuccess(ent, args.User);
    }

    private void OnExamine(Entity<HereticRitualRuneComponent> ent, ref ExaminedEvent args)
    {
        if (!_heretic.TryGetHereticComponent(args.Examiner, out var h, out _))
            return;

        var ritual = h.ChosenRitual != null ? GetRitual(h.ChosenRitual).LocName : null;
        var name = ritual != null ? Loc.GetString(ritual) : "None";
        args.PushMarkup(Loc.GetString("heretic-ritualrune-examine", ("rit", name)));
    }

    private static Dictionary<string, int> GetRequirements(HereticRitualPrototype ritual)
    {
        var required = new Dictionary<string, int>();

        if (ritual.RequiredTags != null)
        {
            foreach (var (tag, amount) in ritual.RequiredTags)
            {
                required[tag.Id] = amount;
            }
        }

        if (ritual.RequiredItems != null)
        {
            foreach (var (item, amount) in ritual.RequiredItems)
            {
                required[item.Id] = amount;
            }
        }

        return required;
    }

    private bool IsRequirementMet(EntityUid uid, string key, HereticRitualPrototype ritual)
    {
        if (ritual.RequiredItems != null && ritual.RequiredItems.ContainsKey(key))
            return IsRitualItem(uid, _proto.Index<HereticRitualItemPrototype>(key));

        return _tag.HasTag(uid, key);
    }

    public bool IsRitualItem(EntityUid uid, HereticRitualItemPrototype item)
    {
        if (MetaData(uid).EntityPrototype is not { } proto)
            return false;

        foreach (var (parent, _) in _proto.EnumerateAllParents<EntityPrototype>(proto.ID, true))
        {
            if (item.Entities.Contains(parent))
                return true;
        }

        return false;
    }

    public void RitualSuccess(EntityUid ent, EntityUid user)
    {
        _audio.PlayPvs(RitualSuccessSound, ent, AudioParams.Default.WithVolume(-3f));
        _popup.PopupEntity(Loc.GetString("heretic-ritual-success"), ent, user);
        Spawn("HereticRuneRitualAnimation", Transform(ent).Coordinates);
    }

    private void SendRitualRequirements(EntityUid user, HereticRitualPrototype ritual)
    {
        var required = GetRequirements(ritual);
        if (required.Count == 0)
        {
            if (ritual.CustomBehaviors?.Any(x => x is RitualKnowledgeBehavior) == true
                && _heretic.TryGetHereticComponent(user, out var heretic, out _))
            {
                var tags = _heretic.TryGetRequiredKnowledgeTags((user, heretic));
                if (tags is { Count: > 0 })
                {
                    var sb = new StringBuilder();
                    sb.AppendLine(Loc.GetString("heretic-ritual-info-header", ("name", Loc.GetString(ritual.LocName))));

                    foreach (var tag in tags)
                    {
                        AppendRequirementLine(sb, tag, 1);
                    }

                    if (sb.Length > 0)
                        SendRequirementsMessage(user, Loc.GetString("heretic-ritual-info-requirements", ("requirements", sb.ToString())));
                }

                return;
            }

            if (string.IsNullOrWhiteSpace(ritual.LocDesc))
                return;

            var desc = new StringBuilder();
            desc.AppendLine(Loc.GetString("heretic-ritual-info-header", ("name", Loc.GetString(ritual.LocName))));
            desc.AppendLine(Loc.GetString(ritual.LocDesc));

            SendRequirementsMessage(user, Loc.GetString("heretic-ritual-info-requirements", ("requirements", desc.ToString())));
            return;
        }

        var requirements = new StringBuilder();
        requirements.AppendLine(Loc.GetString("heretic-ritual-info-header", ("name", Loc.GetString(ritual.LocName))));

        foreach (var (key, amount) in required)
        {
            AppendRequirementLine(requirements, key, amount);
        }

        if (requirements.Length == 0)
            return;

        SendRequirementsMessage(user, Loc.GetString("heretic-ritual-info-requirements", ("requirements", requirements.ToString())));
    }

    private void AppendRequirementLine(StringBuilder sb, string tag, float amount)
    {
        var itemName = GetRitualItemName(tag);

        if (_proto.TryIndex<HereticRitualItemPrototype>(tag, out var icon))
        {
            sb.AppendLine(Loc.GetString("heretic-ritual-info-item",
                ("item", itemName),
                ("amount", amount),
                ("icon", icon.ID),
                ("tooltip", itemName)));
        }
        else
        {
            sb.AppendLine(Loc.GetString("heretic-ritual-info-item-plain", ("item", itemName), ("amount", amount)));
        }
    }

    private void SendRequirementsMessage(EntityUid user, string message)
    {
        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", message));

        if (_player.TryGetSessionByEntity(user, out var session))
            _chatManager.ChatMessageToOne(ChatChannel.Server,
                message,
                wrapped,
                default,
                false,
                session.Channel,
                Color.FromSrgb(new Color(186, 85, 211)));
    }

    public string GetRitualItemName(string tag)
    {
        if (_proto.TryIndex<HereticRitualItemPrototype>(tag, out var icon))
            return Loc.GetString(icon.Name);

        if (Loc.TryGetString($"heretic-guide-tag-{tag}", out var name))
            return name;

        if (TagToEntity.TryGetValue(tag, out var entityProtoId)
            && _proto.TryIndex<EntityPrototype>(entityProtoId, out var entityProto)
            && !string.IsNullOrEmpty(entityProto.Name))
            return entityProto.Name;

        return tag;
    }

    private Dictionary<string, string>? _tagToEntity;


    private Dictionary<string, string> TagToEntity => _tagToEntity ??= BuildTagToEntityMap();

    private Dictionary<string, string> BuildTagToEntityMap()
    {
        var map = new Dictionary<string, string>();

        foreach (var proto in _proto.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract || !proto.TryGetComponent<TagComponent>(out var tags))
                continue;

            foreach (var tag in tags.Tags)
            {
                if (!map.ContainsKey(tag.Id))
                    map.Add(tag.Id, proto.ID);
            }
        }

        return map;
    }
}
