using System.Globalization;
using System.Linq;
using System.Text;
using Content.Server.ADT.Conjurer;
using Content.Server.Administration.Managers;
using Content.Server.GameTicking;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Conjurer;
using Content.Shared.ADT.Devil;
using Content.Shared.Administration;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Ghost.Components;
using Content.Shared.Heretic;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Paper;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private ConjurerSystem _conjurer = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private PaperSystem _paper = default!;

    private void InitializeContracts()
    {
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilContractActionEvent>(OnContractAction);
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, DamageChangedEvent>(OnSoldBodyDamage, before: new[] { typeof(MobThresholdSystem) });
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, MobStateChangedEvent>(OnSoldBodyMobState);
        SubscribeLocalEvent<ADTDevilContractPaperComponent, GetVerbsEvent<Verb>>(OnPaperVerbs);
        SubscribeLocalEvent<ADTDevilContractPaperComponent, ExaminedEvent>(OnPaperExamined);
    }

    private void OnContractAction(Entity<ADTDevilStatusComponent> ent, ref ADTDevilContractActionEvent args)
    {
        if (args.Handled || !TryGetDevil(ent, out _, out var role) || !TryComp<ActorComponent>(ent, out var actor))
            return;

        if (HasSoldSoul(args.Target)
            && OnSameGrid(ent, args.Target)
            && _interaction.InRangeUnobstructed(ent.Owner, args.Target, role.ContractRange))
        {
            _popup.PopupEntity(Loc.GetString("adt-devil-contract-soul-sold"), args.Target, ent);
            args.Handled = true;
            return;
        }

        if (!CanSelectSeller(ent, args.Target, role))
            return;

        var ui = new ADTDevilContractEui(this, ent, args.Target);
        _euis.OpenEui(ui, actor.PlayerSession);
        ui.StateDirty();
        args.Handled = true;
    }

    public void RequestItemCatalog(EntityUid author, Action<List<ConjurerCatalogEntry>> onReady)
    {
        if (!TryGetDevil(author, out _, out var role))
            return;

        if (_conjurer.TryGetCatalog(role.ItemSafety, role.ItemFilters, out var catalog, ready => onReady(GetCatalogEntries(role, ready))))
            onReady(GetCatalogEntries(role, catalog));
    }

    private List<ConjurerCatalogEntry> GetCatalogEntries(ADTDevilRoleComponent role, ConjurerCatalog catalog)
    {
        var entries = new List<ConjurerCatalogEntry>(catalog.Items.Count);
        foreach (var (id, item) in catalog.Items)
        {
            entries.Add(new ConjurerCatalogEntry(id, item.Info.IsItem, FixedPoint2.New((float) GetItemCost(role, item)), Array.Empty<int>()));
        }

        return entries;
    }

    private bool TryGetContractItem(ADTDevilRoleComponent role, string? id, out ConjurerCatalogItem item)
    {
        item = default!;

        if (id == null || !_conjurer.TryGetCatalog(role.ItemSafety, role.ItemFilters, out var catalog))
            return false;

        if (!catalog.Items.TryGetValue(id, out var found))
            return false;

        item = found;
        return true;
    }

    private static decimal GetItemCost(ADTDevilRoleComponent role, ConjurerCatalogItem item)
    {
        var cost = (decimal) role.ItemBaseCost + (decimal) (item.Info.Price * role.ItemCostPerPrice);
        cost = Math.Min(cost, (decimal) role.ItemMaxCost);
        return Math.Ceiling(cost * 10) / 10;
    }

    private bool CanOfferContract(EntityUid author, EntityUid seller, out EntityUid sellerMind)
    {
        sellerMind = default;

        if (!IsSellerBody(author, seller) || !TryComp<ActorComponent>(seller, out var actor))
            return false;

        if (!_minds.TryGetMind(actor.PlayerSession.UserId, out var mind, out var data))
            return false;

        if (data.OwnedEntity != seller && (data.VisitingEntity != seller || !HasComp<GhostComponent>(seller)))
            return false;

        sellerMind = mind.Value;
        return !HasSoldSoul(seller);
    }

    private bool IsSellerBody(EntityUid author, EntityUid seller)
    {
        if (author == seller || TerminatingOrDeleted(seller) || TerminatingOrDeleted(author))
            return false;

        if (!HasComp<GhostComponent>(seller) && (!HasComp<MobStateComponent>(seller) || _mobState.IsDead(seller)))
            return false;

        return _mobState.IsAlive(author) && !HasComp<ADTDevilPhaseComponent>(author) && OnSameGrid(author, seller);
    }

    private bool CanRunTests(EntityUid author)
    {
        if (!TryGetDevil(author, out _, out var role) || !TryComp<ActorComponent>(author, out var actor))
            return false;

        if ((_ticker.CurrentPreset ?? _ticker.Preset)?.ID != role.TestPreset)
            return false;

        return _admins.HasAdminFlag(actor.PlayerSession, AdminFlags.Debug) || _admins.HasAdminFlag(actor.PlayerSession, AdminFlags.Fun);
    }

    private bool CanSelectSeller(EntityUid author, EntityUid seller, ADTDevilRoleComponent role)
    {
        if (CanOfferContract(author, seller, out _) && _interaction.InRangeUnobstructed(author, seller, role.ContractRange))
            return true;

        return CanRunTests(author) && IsSellerBody(author, seller);
    }

    private bool CanCreatePaper(EntityUid author, EntityUid seller)
    {
        return !HasSoldSoul(seller) && TryGetDevil(author, out _, out var role) && CanSelectSeller(author, seller, role);
    }

    private void RememberGhostOrigin(EntityUid ghost, EntityUid previous)
    {
        var body = previous;
        if (HasComp<GhostComponent>(body))
        {
            if (!TryComp<ADTDevilSoulOriginComponent>(body, out var origin))
                return;

            body = origin.Body;
        }

        EnsureComp<ADTDevilSoulOriginComponent>(ghost).Body = body;

        if (TryComp<ADTDevilSoulSoldComponent>(body, out var sold) || TryComp(previous, out sold))
            MarkSoulSold(ghost, sold.Contract);
    }

    private void MarkSoulSold(EntityUid body, EntityUid contract)
    {
        EnsureComp<StatusIconComponent>(body);
        EnsureComp<ADTDevilSoulSoldComponent>(body).Contract = contract;
    }

    private EntityUid ResolveSaleBody(EntityUid seller)
    {
        if (TryComp<ADTDevilSoulOriginComponent>(seller, out var origin) && !TerminatingOrDeleted(origin.Body))
            return origin.Body;

        if (HasComp<GhostComponent>(seller)
            && _minds.TryGetMind(seller, out _, out var mind)
            && mind.OwnedEntity is { } owned
            && owned != seller)
        {
            return owned;
        }

        return seller;
    }

    private bool HasSoldSoul(EntityUid seller)
    {
        return HasComp<ADTDevilSoulSoldComponent>(seller) || HasComp<ADTDevilSoulSoldComponent>(ResolveSaleBody(seller));
    }

    private bool TryGetSale(EntityUid seller, out ADTDevilSoulComponent sale)
    {
        sale = default!;

        if (!TryComp<ADTDevilSoulSoldComponent>(seller, out var sold) || !TryComp<ADTDevilSoulComponent>(sold.Contract, out var contract))
            return false;

        sale = contract;
        return true;
    }

    public EntityUid ResolveAuthor(EntityUid mind)
    {
        return CompOrNull<MindComponent>(mind)?.OwnedEntity ?? EntityUid.Invalid;
    }

    public string OfferContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices)
    {
        if (seller == EntityUid.Invalid)
            return Loc.GetString("adt-devil-contract-select-seller");

        if (choices.Count is 0 or > DevilContractRules.MaxTerms
            || !TryGetDevil(author, out var economy, out var role)
            || !_minds.TryGetMind(author, out var authorMind, out _))
        {
            return Loc.GetString("adt-devil-contract-empty");
        }

        if (HasSoldSoul(seller))
            return Loc.GetString("adt-devil-contract-soul-sold");

        if (!CanCreatePaper(author, seller))
            return Loc.GetString("adt-devil-contract-seller-unavailable");

        var tests = CanRunTests(author);
        var price = 0m;
        foreach (var choice in choices)
        {
            if (!ValidateChoice(author, seller, choice, tests) || GetEffectTarget(author, seller, choice) is not { } target)
                return Loc.GetString("adt-devil-contract-invalid");

            price += GetEffectCost(choice, target, role, out _, out _);
        }

        if (price > economy.Souls)
            return Loc.GetString("adt-devil-contract-over-capacity", ("cost", FormatSouls(price)), ("souls", economy.Souls));

        CreatePaper(author, authorMind, seller, choices, role);
        return string.Empty;
    }

    public bool ValidateChoice(EntityUid author, EntityUid seller, DevilContractChoice choice)
    {
        return ValidateChoice(author, seller, choice, CanRunTests(author));
    }

    private bool ValidateChoice(EntityUid author, EntityUid seller, DevilContractChoice choice, bool preview)
    {
        if (!TryGetDevil(author, out _, out var role) || !HasValidTerms(choice, role))
            return false;

        if (seller == EntityUid.Invalid && choice.Target == NetEntity.Invalid)
            return true;

        return GetEffectTarget(author, seller, choice) is { } target
            && CanApplyEffect(choice, target, role, preview)
            && CanResolveRelationship(choice, target);
    }

    private bool HasValidTerms(DevilContractChoice choice, ADTDevilRoleComponent role)
    {
        if (!DevilContractRules.TryGetCard(_prototypes, choice.Effect, out _))
            return false;

        if (choice.Effect == DevilContractEffect.BodyChange)
        {
            if (choice.BodyChange is not { } change || !DevilBodyChanges.IsValid(change))
                return false;
        }
        else if (choice.BodyChange != null)
        {
            return false;
        }

        if (choice.Effect == DevilContractEffect.SummonItem)
        {
            if (!TryGetContractItem(role, choice.ItemId, out _))
                return false;
        }
        else if (choice.ItemId != null)
        {
            return false;
        }

        if (DevilContractRules.IsRelationship(choice.Effect) != choice.RelationshipTarget.HasValue)
            return false;

        if (choice.Effect == DevilContractEffect.Roleplay)
        {
            if (choice.RoleplayTitle is { } title && !IsValidText(title, DevilContractRules.MaxRoleplayTitle))
                return false;

            if (choice.RoleplayText is not { } text || !IsValidText(text, DevilContractRules.MaxRoleplayLength))
                return false;
        }
        else if (choice.RoleplayTitle != null || !string.IsNullOrEmpty(choice.RoleplayText))
        {
            return false;
        }

        return choice.Trigger switch
        {
            DevilContractTrigger.Signing or DevilContractTrigger.Death => choice.Threshold == 0,
            DevilContractTrigger.Delay => choice.Threshold is > 0 and <= DevilContractRules.MaxDelaySeconds,
            DevilContractTrigger.Damage => choice.Threshold is > 0 and <= DevilContractRules.MaxDamage,
            _ => false,
        };
    }

    private static bool IsValidText(string text, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(text) && text.Length <= maxLength && !text.Any(char.IsControl);
    }

    private EntityUid? GetEffectTarget(EntityUid author, EntityUid seller, DevilContractChoice choice)
    {
        if (choice.Target == NetEntity.Invalid)
            return OnSameGrid(author, seller) ? seller : null;

        if (!TryGetEntity(choice.Target, out var target) || TerminatingOrDeleted(target))
            return null;

        return HasComp<MobStateComponent>(target) && OnSameGrid(author, target.Value) ? target : null;
    }

    private (int Multiplier, string Reason) GetProtection(EntityUid target)
    {
        if (TryComp<HolyShieldComponent>(target, out var shield) && shield.EndTime > _timing.CurTime)
            return (4, Loc.GetString("adt-devil-contract-shield"));

        var reasons = new List<string>();

        _mindShield.GetMindshieldStatus(target, out var mindshielded, out _);
        if (mindshielded)
            reasons.Add(Loc.GetString("adt-devil-contract-mindshield"));

        if (HasComp<ChaplainComponent>(target) || HasComp<ChaplainFollowerComponent>(target))
            reasons.Add(Loc.GetString("adt-devil-contract-holy"));

        if (TryComp<HereticComponent>(target, out var heretic) && heretic.Ascended)
            reasons.Add(Loc.GetString("adt-devil-contract-ascended"));

        return reasons.Count > 0 ? (2, string.Join(", ", reasons)) : (1, string.Empty);
    }

    private decimal GetEffectCost(DevilContractChoice choice, EntityUid target, ADTDevilRoleComponent role, out int multiplier, out string reason)
    {
        (multiplier, reason) = GetProtection(target);

        decimal cost;
        if (choice.Effect == DevilContractEffect.SummonItem && TryGetContractItem(role, choice.ItemId, out var item))
            cost = GetItemCost(role, item);
        else if (choice.BodyChange is { } change)
            cost = DevilBodyChanges.Price(change);
        else if (DevilContractRules.TryGetCard(_prototypes, choice.Effect, out var card))
            cost = (decimal) card.Cost;
        else
            cost = 0m;

        return cost * multiplier;
    }

    private string DescribeTerm(DevilContractChoice choice, EntityUid target, ADTDevilRoleComponent role, bool preview = false)
    {
        string effect;
        if (choice.Effect == DevilContractEffect.SummonItem && choice.ItemId != null && _prototypes.TryIndex<EntityPrototype>(choice.ItemId, out var item))
        {
            effect = Loc.GetString("adt-devil-effect-summonitem-name", ("item", item.Name));
        }
        else if (choice.BodyChange is { } change)
        {
            effect = DevilBodyChanges.Describe(change);
        }
        else
        {
            var partner = TryResolveRelationshipTarget(choice, out var other) ? Name(other) : "?";
            effect = Loc.GetString($"adt-devil-effect-{choice.Effect.ToString().ToLowerInvariant()}",
                ("text", choice.RoleplayTitle ?? Loc.GetString("adt-devil-roleplay-other")),
                ("other", partner));
        }

        var type = DevilContractRules.TryGetCard(_prototypes, choice.Effect, out var card) ? card.Section : DevilContractEffectType.Effect;
        return Loc.GetString("adt-devil-contract-line",
            ("type", Loc.GetString($"adt-devil-contract-type-{type.ToString().ToLowerInvariant()}")),
            ("when", Loc.GetString($"adt-devil-contract-when-{choice.Trigger.ToString().ToLowerInvariant()}", ("amount", choice.Threshold))),
            ("effect", effect),
            ("target", preview ? Loc.GetString("adt-devil-contract-seller-target") : Name(target)));
    }

    public DevilContractState DescribeContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices, string warning)
    {
        var lines = new List<DevilContractLine>();
        var targets = new List<DevilContractTarget>();
        var selectedSeller = default(DevilContractTarget);
        var total = 0m;
        var preview = seller == EntityUid.Invalid;
        var tests = CanRunTests(author);
        TryGetDevil(author, out var economy, out var role);

        foreach (var choice in choices)
        {
            var validTerms = role != null && HasValidTerms(choice, role);
            if (validTerms && preview && choice.Target == NetEntity.Invalid)
            {
                lines.Add(new DevilContractLine(DescribeTerm(choice, author, role!, true), "-"));
                continue;
            }

            if (!validTerms
                || GetEffectTarget(author, seller, choice) is not { } target
                || !CanApplyEffect(choice, target, role!, tests)
                || !CanResolveRelationship(choice, target))
            {
                var issue = Loc.GetString("adt-devil-contract-invalid");
                if (warning.Length == 0)
                    warning = issue;

                lines.Add(new DevilContractLine(issue, "-"));
                continue;
            }

            var cost = GetEffectCost(choice, target, role!, out var multiplier, out var reason);
            total += cost;

            var price = FormatSouls(cost);
            if (multiplier > 1)
                price = Loc.GetString("adt-devil-contract-multiplier", ("cost", price), ("factor", multiplier), ("reason", reason));

            lines.Add(new DevilContractLine(DescribeTerm(choice, target, role!), price));
        }

        var query = EntityQueryEnumerator<MobStateComponent>();
        while (query.MoveNext(out var mob, out _))
        {
            if (mob == seller || TerminatingOrDeleted(mob) || !OnSameGrid(author, mob))
                continue;

            var (multiplier, reason) = GetProtection(mob);
            var label = mob == author ? Loc.GetString("adt-devil-contract-executor-target", ("name", Name(author))) : Name(mob);
            targets.Add(new DevilContractTarget(GetNetEntity(mob), label, PriceMultiplier: multiplier, PriceReason: reason));
        }

        if (Exists(seller))
        {
            var (multiplier, reason) = GetProtection(seller);
            selectedSeller = new DevilContractTarget(GetNetEntity(seller),
                Name(seller),
                CanCreatePaper(author, seller),
                PriceMultiplier: multiplier,
                PriceReason: reason);
        }

        var capacity = economy == null ? string.Empty : Loc.GetString("adt-devil-contract-capacity", ("souls", economy.Souls));
        var totalText = preview
            ? Loc.GetString("adt-devil-contract-preview")
            : Loc.GetString("adt-devil-contract-total", ("cost", FormatSouls(total)));

        return new DevilContractState(Exists(seller) ? Name(seller) : string.Empty,
            capacity,
            totalText,
            warning,
            lines.ToArray(),
            targets.OrderBy(target => target.Name).ToArray(),
            selectedSeller);
    }

    public string SignContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices)
    {
        return SignContract(author, seller, choices, false);
    }

    private string SignContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices, bool test, EntityUid? paper = null)
    {
        if (HasSoldSoul(seller))
            return Loc.GetString("adt-devil-contract-soul-sold");

        EntityUid sellerMind = default;
        var validSeller = test
            ? CanRunTests(author) && IsSellerBody(author, seller)
            : CanOfferContract(author, seller, out sellerMind);

        if (!validSeller)
            return Loc.GetString(test ? "adt-devil-contract-test-unavailable" : "adt-devil-contract-seller-unavailable");

        if (choices.Count is 0 or > DevilContractRules.MaxTerms
            || !TryGetDevil(author, out var economy, out var role)
            || !_minds.TryGetMind(author, out var authorMind, out _))
        {
            return Loc.GetString("adt-devil-contract-invalid");
        }

        var cost = 0m;
        var terms = new List<DevilContractTerm>(choices.Count);
        foreach (var choice in choices)
        {
            if (!HasValidTerms(choice, role)
                || GetEffectTarget(author, seller, choice) is not { } target
                || !CanApplyEffect(choice, target, role, test)
                || !CanResolveRelationship(choice, target))
            {
                return Loc.GetString("adt-devil-contract-invalid");
            }

            cost += GetEffectCost(choice, target, role, out _, out _);
            terms.Add(new DevilContractTerm(choice, target, Transform(target).GridUid, DescribeTerm(choice, target, role))
            {
                ReadyAt = choice.Trigger switch
                {
                    DevilContractTrigger.Signing => _timing.CurTime,
                    DevilContractTrigger.Delay => _timing.CurTime + TimeSpan.FromSeconds(choice.Threshold),
                    _ => null,
                },
            });
        }

        if (economy.Souls == int.MaxValue)
            return Loc.GetString("adt-devil-contract-soul-limit");

        if (cost > economy.Souls)
            return Loc.GetString("adt-devil-contract-over-capacity", ("cost", FormatSouls(cost)), ("souls", economy.Souls));

        if (paper is { } signedPaper)
        {
            PlayCue(_transform.GetMoverCoordinates(signedPaper), role);
            Del(signedPaper);
        }

        var soldBody = ResolveSaleBody(seller);
        var contract = Spawn(null, MapCoordinates.Nullspace);
        var sale = EnsureComp<ADTDevilSoulComponent>(contract);
        MarkSoulSold(seller, contract);
        MarkSoulSold(soldBody, contract);
        sale.Creditor = authorMind;
        sale.SellerMind = test ? null : sellerMind;
        sale.Body = soldBody;
        sale.SellerEntity = seller;
        sale.SignedAsGhost = HasComp<GhostComponent>(seller);
        sale.IsTestContract = test;
        sale.PendingTerms.AddRange(terms);

        if (sale.SignedAsGhost && (HasComp<GhostComponent>(soldBody) || _mobState.IsDead(soldBody)))
            MarkTrigger(sale, DevilContractTrigger.Death);

        economy.Souls++;
        SyncResources(author, economy);

        var notice = Loc.GetString(test ? "adt-devil-contract-test-signed" : "adt-devil-contract-signed");
        _popup.PopupEntity(notice, seller, seller);
        _popup.PopupEntity(notice, author, author);
        ExecuteReadyTerms(sale, _timing.CurTime);
        return string.Empty;
    }

    private void CreatePaper(EntityUid author, EntityUid creditor, EntityUid seller, List<DevilContractChoice> choices, ADTDevilRoleComponent role)
    {
        var paper = SpawnAtPosition(role.ContractPaper, _transform.GetMoverCoordinates(author));
        var contract = EnsureComp<ADTDevilContractPaperComponent>(paper);
        contract.Creditor = creditor;
        contract.Seller = seller;
        CanOfferContract(author, seller, out contract.SignatoryMind);
        contract.Choices.AddRange(choices);

        var terms = new StringBuilder();
        foreach (var choice in choices)
        {
            if (GetEffectTarget(author, seller, choice) is { } target)
                terms.AppendLine("- " + DescribeTerm(choice, target, role));
        }

        contract.Terms = terms.ToString();

        var text = new StringBuilder();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-heading"));
        text.AppendLine(FormattedMessage.EscapeText(Loc.GetString("adt-devil-contract-paper-parties", ("seller", Name(seller)), ("author", Name(author)))));
        text.AppendLine();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-price"));
        text.Append(FormattedMessage.EscapeText(contract.Terms));
        text.AppendLine();
        text.AppendLine(Loc.GetString("adt-devil-contract-paper-instruction"));
        _paper.SetContent(paper, text.ToString());
    }

    private void OnPaperExamined(Entity<ADTDevilContractPaperComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Terms.Length == 0)
            return;

        args.PushMarkup(Loc.GetString("adt-devil-contract-paper-price"));
        args.PushText(ent.Comp.Terms);
    }

    private void OnPaperVerbs(Entity<ADTDevilContractPaperComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        var user = args.User;
        var author = ResolveAuthor(ent.Comp.Creditor);

        if (user == ent.Comp.Seller && (args.CanAccess || HasComp<GhostComponent>(user) && _transform.InRange(user, ent.Owner, 2f)))
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("adt-devil-contract-paper-sign"),
                Act = () => SignPaper(ent, user),
            });
        }

        if (user == author && args.CanAccess && args.CanInteract && CanRunTests(author) && !HasSoldSoul(ent.Comp.Seller))
        {
            args.Verbs.Add(new Verb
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
    }

    private void SignPaper(Entity<ADTDevilContractPaperComponent> ent, EntityUid signer)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var author = ResolveAuthor(ent.Comp.Creditor);
        var error = signer != ent.Comp.Seller || CanOfferContract(author, signer, out var mind) && mind != ent.Comp.SignatoryMind
            ? Loc.GetString("adt-devil-contract-paper-wrong-signer")
            : SignContract(author, signer, ent.Comp.Choices, false, paper: ent);

        if (error.Length != 0)
            _popup.PopupEntity(error, ent, signer);
    }

    private void OnSoldBodyDamage(Entity<ADTDevilSoulSoldComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta == null)
            return;

        if (!TryComp<ADTDevilSoulComponent>(ent.Comp.Contract, out var sale) || sale.Body != ent.Owner)
            return;

        if (!sale.PendingTerms.Any(term => term.Choice.Trigger == DevilContractTrigger.Damage && term.ReadyAt == null))
            return;

        foreach (var amount in args.DamageDelta.DamageDict.Values)
        {
            if (amount > 0)
                sale.ContractDamage += FixedPoint2.Min(amount, DevilContractRules.MaxDamage - sale.ContractDamage);
        }

        foreach (var term in sale.PendingTerms)
        {
            if (term.Choice.Trigger == DevilContractTrigger.Damage && sale.ContractDamage >= term.Choice.Threshold)
                term.ReadyAt ??= _timing.CurTime;
        }
    }

    private void OnSoldBodyMobState(Entity<ADTDevilSoulSoldComponent> ent, ref MobStateChangedEvent args)
    {
        if (!TryComp<ADTDevilSoulComponent>(ent.Comp.Contract, out var sale) || sale.Body != ent.Owner || sale.Claimed)
            return;

        if (args.NewMobState != MobState.Dead)
        {
            sale.ClaimAt = null;
            return;
        }

        sale.ClaimAt = _timing.CurTime + GetClaimDelay(sale);
        MarkTrigger(sale, DevilContractTrigger.Death);
    }

    private void MarkTrigger(ADTDevilSoulComponent sale, DevilContractTrigger trigger)
    {
        foreach (var term in sale.PendingTerms)
        {
            if (term.Choice.Trigger == trigger)
                term.ReadyAt ??= _timing.CurTime;
        }
    }

    private TimeSpan GetClaimDelay(ADTDevilSoulComponent sale)
    {
        return _roles.MindHasRole<ADTDevilRoleComponent>(sale.Creditor, out var role)
            ? role.Value.Comp2.SoulClaimDelay
            : TimeSpan.FromSeconds(6.66);
    }

    private void UpdateContracts(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilSoulComponent>();
        while (query.MoveNext(out var contract, out var sale))
        {
            if (sale.PendingTerms.Count > 0)
                ExecuteReadyTerms(sale, now);

            if (sale.IsTestContract || sale.Claimed || sale.SellerMind is not { } mind || !TryComp<MindComponent>(mind, out var state))
            {
                if (sale.PendingTerms.Count == 0 && !Exists(sale.Body) && !Exists(sale.SellerEntity))
                    QueueDel(contract);

                continue;
            }

            if (Exists(sale.Body) && !HasComp<GhostComponent>(sale.Body) && !_mobState.IsDead(sale.Body))
            {
                sale.ClaimAt = null;
                continue;
            }

            sale.ClaimAt ??= now + GetClaimDelay(sale);
            if (now < sale.ClaimAt)
                continue;

            if (state.OwnedEntity is { } newBody && newBody != sale.Body && !HasComp<GhostComponent>(newBody))
            {
                sale.Claimed = true;
                continue;
            }

            var current = state.VisitingEntity ?? state.OwnedEntity;
            if (current is { } ghost && TryComp<GhostComponent>(ghost, out var ghostComp))
            {
                _ghosts.SetCanReturnToBody((ghost, ghostComp), false);
                if (state.OwnedEntity != ghost)
                    _minds.TransferTo(mind, ghost, ghostCheckOverride: true, mind: state);
            }
            else
            {
                EntityCoordinates? position = Exists(sale.Body) ? _transform.GetMoverCoordinates(sale.Body) : null;
                if (_ghosts.SpawnGhost((mind, state), position, canReturn: false) == null)
                    continue;
            }

            sale.Claimed = true;
            EnsureComp<ADTDevilClaimedMindComponent>(mind);
        }
    }

    private static string FormatSouls(decimal cost)
    {
        return cost.ToString("0.##", CultureInfo.CurrentCulture);
    }
}
