using Content.Server.Popups;
using Content.Shared.ADT.FSI654;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Paper;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.FSI654;

public sealed class CMBVerdictTerminalSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    private static readonly SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/scanning.ogg");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CMBVerdictTerminalComponent, InteractHandEvent>(OnInteractHand);
    }

    private void OnInteractHand(Entity<CMBVerdictTerminalComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = args.User;
        if (ent.Comp.Articles.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("fsi654-verdict-empty-db"), ent, user);
            return;
        }

        // Strict 1 verdict per player (by NetUserId when player-controlled, fallback by EntityUid).
        string? playerCkey = null;
        if (TryComp<ActorComponent>(user, out var actor))
        {
            var userId = actor.PlayerSession.UserId;
            if (ent.Comp.IssuedUsers.Contains(userId))
            {
                _popup.PopupEntity(Loc.GetString("fsi654-verdict-already-issued"), ent, user);
                return;
            }
            ent.Comp.IssuedUsers.Add(userId);
            playerCkey = actor.PlayerSession.Name;
        }
        else
        {
            if (ent.Comp.IssuedEntities.Contains(user))
            {
                _popup.PopupEntity(Loc.GetString("fsi654-verdict-already-issued"), ent, user);
                return;
            }
            ent.Comp.IssuedEntities.Add(user);
        }

        FSI654VerdictEntry? entry = null;
        if (!string.IsNullOrWhiteSpace(playerCkey))
        {
            foreach (var (ckey, overrideEntry) in ent.Comp.PlayerOverrides)
            {
                if (string.Equals(ckey, playerCkey, StringComparison.OrdinalIgnoreCase))
                {
                    entry = overrideEntry;
                    break;
                }
            }
        }

        entry ??= _random.Pick(ent.Comp.Articles);
        var caseNum = _random.Next(1000, 9999);
        var charName = MetaData(user).EntityName;

        var paperUid = Spawn(ent.Comp.PaperPrototype, Transform(ent).Coordinates);
        _meta.SetEntityName(paperUid, Loc.GetString("fsi654-verdict-paper-name", ("caseNum", caseNum), ("charName", charName)));
        _meta.SetEntityDescription(paperUid, Loc.GetString("fsi654-verdict-paper-desc", ("caseNum", caseNum)));

        // Only character name and article (+ punishment) — no station name or round time.
        var content = string.Join("\n",
            Loc.GetString("fsi654-verdict-header"),
            Loc.GetString("fsi654-verdict-case", ("caseNum", caseNum)),
            "",
            Loc.GetString("fsi654-verdict-convict", ("charName", charName)),
            Loc.GetString("fsi654-verdict-article", ("article", entry.Article)),
            Loc.GetString("fsi654-verdict-punishment", ("punishment", entry.Punishment)),
            "",
            Loc.GetString("fsi654-verdict-sign"));

        if (TryComp<PaperComponent>(paperUid, out var paperComp))
        {
            var paperEnt = (paperUid, paperComp);
            _paper.SetContent(paperEnt, content);
            var stampInfo = new StampDisplayInfo
            {
                StampedName = Loc.GetString("fsi654-verdict-stamp-name"),
                StampedColor = Color.FromHex("#8c6d1f"),
            };
            _paper.TryStamp(paperEnt, stampInfo, "paper_stamped");
        }

        _hands.TryPickupAnyHand(user, paperUid);
        _audio.PlayPvs(PrintSound, ent);
        _popup.PopupEntity(Loc.GetString("fsi654-verdict-printed", ("caseNum", caseNum)), user, user);
    }
}
