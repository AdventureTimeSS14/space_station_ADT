using Content.Shared.ADT.Devil;
using Content.Shared.Paper;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private PaperSystem _contractPaper = default!;

    private static readonly EntProtoId ContractPaper = "ADTDevilContractPaper";
    private static readonly EntProtoId ContractPuff = "ADTDevilContractPuff";
    private static readonly EntProtoId ContractFlare = "ADTDevilContractFlare";
    private static readonly SoundSpecifier ContractBurnSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg");
    private static readonly SoundSpecifier ContractSuddenSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");
    private static readonly SoundSpecifier ContractFireSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg");

    private void InitializeContractPaper()
    {
        SubscribeLocalEvent<ADTDevilContractPaperComponent, PaperSignAttemptEvent>(OnContractPaperSignAttempt);
        SubscribeLocalEvent<ADTDevilContractPaperComponent, PaperSignedEvent>(OnContractPaperSigned);
        SubscribeLocalEvent<ADTDevilContractPaperComponent, PaperWriteAttemptEvent>(OnContractPaperWrite);
        SubscribeLocalEvent<ADTDevilContractPaperComponent, GetVerbsEvent<InteractionVerb>>(OnContractPaperTestVerb);
    }

    private void CreateContractPaper(EntityUid author, EntityUid creditor, EntityUid seller, List<DevilContractChoice> choices)
    {
        var paper = SpawnAtPosition(ContractPaper, _transform.GetMoverCoordinates(author));
        var contract = Comp<ADTDevilContractPaperComponent>(paper);
        contract.Creditor = creditor;
        contract.Seller = seller;
        CanOfferContract(author, seller, out var signerMind);
        contract.SignatoryMind = signerMind;
        contract.Choices.AddRange(choices);

        var text = new System.Text.StringBuilder();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-heading"));
        text.AppendLine(FormattedMessage.EscapeText(Loc.GetString("adt-devil-contract-paper-parties",
            ("seller", Name(seller)), ("author", Name(author)))));
        text.AppendLine();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-price"));
        foreach (var choice in choices)
        {
            if (GetEffectTarget(author, seller, choice) is { } target)
                text.AppendLine("• " + FormattedMessage.EscapeText(DescribeTerm(choice, target)));
        }
        text.AppendLine();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-instruction"));
        _contractPaper.SetContent(paper, text.ToString());
    }

    private static void OnContractPaperWrite(Entity<ADTDevilContractPaperComponent> ent, ref PaperWriteAttemptEvent args)
    {
        args.Cancelled = true;
        args.FailReason = "adt-devil-contract-paper-sealed";
    }

    private void OnContractPaperSignAttempt(Entity<ADTDevilContractPaperComponent> ent, ref PaperSignAttemptEvent args)
    {
        var author = ResolveContractAuthor(ent.Comp.Creditor);
        var error = args.Signer != ent.Comp.Seller ||
            CanOfferContract(author, args.Signer, out var currentMind) && currentMind != ent.Comp.SignatoryMind
            ? Loc.GetString("adt-devil-contract-paper-wrong-signer")
            : SignContract(author, args.Signer, ent.Comp.Choices, false, validateOnly: true);
        if (error.Length == 0)
            return;

        args.Cancelled = true;
        _popup.PopupEntity(error, ent, args.Signer);
    }

    private void OnContractPaperSigned(Entity<ADTDevilContractPaperComponent> ent, ref PaperSignedEvent args)
    {
        if (args.Signer == ent.Comp.Seller)
            SignContract(ResolveContractAuthor(ent.Comp.Creditor), args.Signer, ent.Comp.Choices, false, paper: ent);
    }

    private void OnContractPaperTestVerb(Entity<ADTDevilContractPaperComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        var author = args.User;
        if (!args.CanAccess || !args.CanInteract || author != ResolveContractAuthor(ent.Comp.Creditor) ||
            !CanRunContractTests(author) || HasSoldSoul(ent.Comp.Seller))
            return;

        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("adt-devil-contract-paper-test-sign"),
            Act = () =>
            {
                if (TerminatingOrDeleted(ent))
                    return;
                var error = SignContract(author, ent.Comp.Seller, ent.Comp.Choices, true, paper: ent);
                if (error.Length != 0)
                    _popup.PopupEntity(error, ent, author);
            },
        });
    }

    private void PlayContractBurn(EntityCoordinates coordinates)
    {
        SpawnAtPosition(ContractFlare, coordinates);
        _contractAudio.PlayPvs(ContractBurnSound, coordinates, AudioParams.Default.WithVolume(-11f));
        _contractAudio.PlayPvs(ContractSuddenSound, coordinates, AudioParams.Default.WithVolume(-15f));
    }

    private void PlayContractExecution(EntityCoordinates coordinates)
    {
        SpawnAtPosition(ContractPuff, coordinates);
        _contractAudio.PlayPvs(ContractSuddenSound, coordinates, AudioParams.Default.WithVolume(-14f));
    }

    private void PlayDevilCue(EntityCoordinates coordinates)
    {
        SpawnAtPosition(ContractFlare, coordinates);
        _contractAudio.PlayPvs(ContractFireSound, coordinates, AudioParams.Default.WithVolume(-13f));
    }
}

[RegisterComponent]
public sealed partial class ADTDevilContractPaperComponent : Component
{
    public EntityUid Creditor;
    public EntityUid Seller;
    public EntityUid SignatoryMind;
    public List<DevilContractChoice> Choices = new();
}
