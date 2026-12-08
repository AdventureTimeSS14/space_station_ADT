using System.Globalization;
using System.Linq;
using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Server.Administration.Managers;
using Content.Server.GameTicking;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.ADT.Devil;
using Content.Shared.Administration;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Heretic;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction;
using Content.Shared.Mindshield;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Player;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private EuiManager _euis = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private GhostSystem _ghosts = default!;
    [Dependency] private InitialBodySystem _initialBody = default!;
    [Dependency] private SharedInteractionSystem _contractInteraction = default!;
    [Dependency] private IAdminManager _contractAdmins = default!;
    [Dependency] private GameTicker _contractTicker = default!;

    private static readonly TimeSpan SoulClaimDelay = TimeSpan.FromSeconds(6.66);
    private static readonly ProtoId<DamageTypePrototype> Heat = "Heat";
    private static readonly ProtoId<OrganCategoryPrototype> LeftHand = "HandLeft";
    private static readonly ProtoId<OrganCategoryPrototype> RightHand = "HandRight";
    private static readonly Dictionary<DevilContractEffect, decimal> OtherContractCosts = new()
    {
        [DevilContractEffect.SummonItem] = 0m, // The chosen prototype supplies its own price.
        [DevilContractEffect.RestoreLeftHand] = 2m,
        [DevilContractEffect.RestoreRightHand] = 2m,
        [DevilContractEffect.Roleplay] = 0m,
        [DevilContractEffect.Love] = 2m,
        [DevilContractEffect.Separation] = 2m,
        [DevilContractEffect.Hatred] = 3m,
        [DevilContractEffect.CancelContracts] = 1m,
        [DevilContractEffect.BodyChange] = 0m,
    };

    private void InitializeContracts()
    {
        InitializeContractPaper();
        SubscribeLocalEvent<ADTDevilStatusComponent, ADTDevilContractActionEvent>(OnContractAction);
        SubscribeLocalEvent<ADTDevilBodyAdaptationComponent, Content.Shared.Temperature.TemperatureThresholdsEvent>(OnContractTemperature);
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, DamageChangedEvent>(OnSoldBodyDamage, before: [typeof(MobThresholdSystem)]);
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, Content.Shared.Mobs.MobStateChangedEvent>(OnSoldBodyDeath);
        _devilPrototypes.PrototypesReloaded += _ => _restrictedContractItems = null;
    }

    public bool IsSoulClaimed(EntityUid? mind)
    {
        return HasComp<ADTDevilClaimedMindComponent>(mind);
    }

    public bool IsSoulClaimed(Robust.Shared.Player.ICommonSession player)
    {
        return _minds.TryGetMind(player.UserId, out var mind, out _) && IsSoulClaimed(mind);
    }

    private void OnContractAction(Entity<ADTDevilStatusComponent> ent, ref ADTDevilContractActionEvent args)
    {
        if (GetEconomy(ent) == null || !TryComp<ActorComponent>(ent, out var actor))
            return;

        if (HasSoldSoul(args.Target) && OnSameGrid(ent, args.Target) &&
            _contractInteraction.InRangeUnobstructed(ent.Owner, args.Target, range: 2f))
        {
            _popup.PopupEntity(Loc.GetString("adt-devil-contract-soul-sold"), args.Target, ent);
            args.Handled = true;
            return;
        }

        if (!CanSelectContractSeller(ent, args.Target))
            return;

        var ui = new ADTDevilContractEui(this, ent, args.Target, [], true);
        _euis.OpenEui(ui, actor.PlayerSession);
        ui.StateDirty();
        args.Handled = true;
    }

    private bool CanOfferContract(EntityUid author, EntityUid seller, out EntityUid sellerMind)
    {
        sellerMind = default;
        if (!IsContractSellerBody(author, seller) || !TryComp<ActorComponent>(seller, out var actor) ||
            !_minds.TryGetMind(actor.PlayerSession.UserId, out var mind, out var data) ||
            (data.OwnedEntity != seller && (data.VisitingEntity != seller || !HasComp<GhostComponent>(seller))))
            return false;

        sellerMind = mind.Value;
        return !HasSoldSoul(seller);
    }

    private bool IsContractSellerBody(EntityUid author, EntityUid seller)
    {
        return author != seller && !TerminatingOrDeleted(seller) && !TerminatingOrDeleted(author) &&
            (HasComp<GhostComponent>(seller) || HasComp<MobStateComponent>(seller) && !_mobState.IsDead(seller)) &&
            _mobState.IsAlive(author) && !HasComp<ADTDevilPhaseComponent>(author) && OnSameGrid(author, seller);
    }

    private bool CanRunContractTests(EntityUid author)
    {
        return (_contractTicker.CurrentPreset ?? _contractTicker.Preset)?.ID == "Sandbox" &&
            TryComp<ActorComponent>(author, out var actor) &&
            (_contractAdmins.HasAdminFlag(actor.PlayerSession, AdminFlags.Debug) ||
                _contractAdmins.HasAdminFlag(actor.PlayerSession, AdminFlags.Fun));
    }

    public void RememberGhostSoulOrigin(EntityUid ghost, EntityUid? previous)
    {
        if (previous is not { } body)
            return;

        if (HasComp<GhostComponent>(body))
        {
            if (!TryComp<ADTDevilSoulOriginComponent>(body, out var origin))
                return;
            body = origin.Body;
        }

        EnsureComp<ADTDevilSoulOriginComponent>(ghost).Body = body;
        if (TryComp<ADTDevilSoulSoldComponent>(body, out var sold) ||
            TryComp<ADTDevilSoulSoldComponent>(previous, out sold))
            MarkSoulSold(ghost, sold.Contract);
    }

    private void MarkSoulSold(EntityUid body, EntityUid contract)
    {
        EnsureComp<StatusIconComponent>(body);
        EnsureComp<ADTDevilSoulSoldComponent>(body).Contract = contract;
    }

    private EntityUid ResolveSaleBody(EntityUid seller) =>
        TryComp<ADTDevilSoulOriginComponent>(seller, out var origin) && !TerminatingOrDeleted(origin.Body)
            ? origin.Body
            : seller;

    private bool HasSoldSoul(EntityUid seller) => HasComp<ADTDevilSoulSoldComponent>(seller) ||
        HasComp<ADTDevilSoulSoldComponent>(ResolveSaleBody(seller));

    private bool TryGetSale(EntityUid seller, out ADTDevilSoulComponent sale)
    {
        if (TryComp<ADTDevilSoulSoldComponent>(seller, out var sold) &&
            TryComp<ADTDevilSoulComponent>(sold.Contract, out var contract))
        {
            sale = contract;
            return true;
        }

        sale = default!;
        return false;
    }

    private bool HasPendingTestContract(EntityUid seller) =>
        TryGetSale(seller, out var sale) && sale.IsTestContract && sale.PendingTerms.Count > 0;

    private bool CanOfferNearby(EntityUid author, EntityUid seller) =>
        CanOfferContract(author, seller, out _) &&
        _contractInteraction.InRangeUnobstructed(author, seller, range: 2f);

    private bool CanSelectContractSeller(EntityUid author, EntityUid seller) =>
        CanOfferNearby(author, seller) ||
        (CanRunContractTests(author) && IsContractSellerBody(author, seller));

    private bool CanCreateContractPaper(EntityUid author, EntityUid seller) =>
        !HasSoldSoul(seller) && CanSelectContractSeller(author, seller);

    public string OfferContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices)
    {
        if (seller == EntityUid.Invalid)
            return Loc.GetString("adt-devil-contract-select-seller");
        if (choices.Count is 0 or > DevilContractRules.MaxTerms || GetEconomy(author) is not { } economy ||
            !_minds.TryGetMind(author, out var authorMind, out _))
            return Loc.GetString("adt-devil-contract-empty");
        if (HasSoldSoul(seller))
            return Loc.GetString("adt-devil-contract-soul-sold");
        if (!CanCreateContractPaper(author, seller))
            return Loc.GetString("adt-devil-contract-seller-unavailable");
        if (choices.Any(choice => !ValidateChoice(author, seller, choice, previewRoleplay: CanRunContractTests(author))))
            return Loc.GetString("adt-devil-contract-invalid");

        var price = choices.Sum(choice => GetEffectCost(choice, GetEffectTarget(author, seller, choice)!.Value, out _, out _));
        if (price > economy.Souls)
            return Loc.GetString("adt-devil-contract-over-capacity", ("cost", FormatSoulCost(price)), ("souls", economy.Souls));

        CreateContractPaper(author, authorMind, seller, choices);
        return "";
    }

    public EntityUid ResolveContractAuthor(EntityUid mind) =>
        CompOrNull<Content.Shared.Mind.MindComponent>(mind)?.OwnedEntity ?? EntityUid.Invalid;

    public string CancelTestContract(EntityUid author, EntityUid seller)
    {
        if (!CanRunContractTests(author) || GetEconomy(author) == null ||
            !_minds.TryGetMind(author, out var mind, out _) ||
            !TryGetSale(seller, out var sale) ||
            !sale.IsTestContract || sale.Creditor != mind || sale.PendingTerms.Count == 0)
            return Loc.GetString("adt-devil-contract-test-nothing-to-cancel");

        sale.PendingTerms.Clear();
        sale.ContractDamage = 0;
        return Loc.GetString("adt-devil-contract-test-cancelled");
    }

    public bool ValidateChoice(EntityUid author, EntityUid seller, DevilContractChoice choice) =>
        ValidateChoice(author, seller, choice, previewRoleplay: CanRunContractTests(author));

    private bool ValidateChoice(EntityUid author, EntityUid seller, DevilContractChoice choice, bool previewRoleplay)
    {
        if (!HasValidTerms(choice))
            return false;

        return (seller == EntityUid.Invalid && choice.Target == NetEntity.Invalid) ||
            (GetEffectTarget(author, seller, choice) is { } target &&
                CanApplyEffect(choice, target, previewRoleplay) && CanResolveRelationship(choice, target));
    }

    private bool HasValidTerms(DevilContractChoice choice)
    {
        if (!OtherContractCosts.ContainsKey(choice.Effect) && !DevilContractCards.Entries.ContainsKey(choice.Effect))
            return false;

        if (choice.Effect == DevilContractEffect.BodyChange
            ? choice.BodyChange is not { } change || !DevilBodyChanges.IsValid(change)
            : choice.BodyChange != null)
            return false;

        if (choice.Effect == DevilContractEffect.SummonItem
            ? !TryGetContractItem(choice.ItemId, out _)
            : choice.ItemId != null)
            return false;

        if (DevilContractRules.IsRelationship(choice.Effect) != choice.RelationshipTarget.HasValue ||
            (choice.Effect != DevilContractEffect.Roleplay && choice.RoleplayTitle != null))
            return false;

        if (choice.Effect == DevilContractEffect.Roleplay)
        {
            if (choice.RoleplayTitle is { } title && (string.IsNullOrWhiteSpace(title) ||
                title.Length > DevilContractRules.MaxRoleplayTitle || title.Any(char.IsControl)))
                return false;
            if (string.IsNullOrWhiteSpace(choice.RoleplayText) ||
                choice.RoleplayText.Length > DevilContractRules.MaxRoleplayLength ||
                choice.RoleplayText.Any(char.IsControl))
                return false;
        }
        else if (!string.IsNullOrEmpty(choice.RoleplayText))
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

    private EntityUid? GetEffectTarget(EntityUid author, EntityUid seller, DevilContractChoice choice)
    {
        if (choice.Target == NetEntity.Invalid)
            return OnSameGrid(author, seller) ? seller : null;

        return TryGetEntity(choice.Target, out var target) && HasComp<MobStateComponent>(target) &&
            OnSameGrid(author, target.Value) && !TerminatingOrDeleted(target)
            ? target
            : null;
    }

    private bool CanApplyEffect(DevilContractChoice choice, EntityUid target, bool previewRoleplay = false)
    {
        return choice.Effect switch
        {
            DevilContractEffect.Stun or DevilContractEffect.Knockdown or DevilContractEffect.SuperSlip or DevilContractEffect.Electrocute => HasComp<MobStateComponent>(target) && !_mobState.IsDead(target),
            DevilContractEffect.CreamPie => HasComp<Content.Shared.Nutrition.Components.CreamPiedComponent>(target) && !_mobState.IsDead(target),
            DevilContractEffect.BackwardsSpeech => HasComp<MobStateComponent>(target) && !_mobState.IsDead(target),
            DevilContractEffect.Burn => HasComp<DamageableComponent>(target) && !_mobState.IsDead(target),
            DevilContractEffect.RestoreLeftHand => !_mobState.IsDead(target) && _initialBody.HasInitialOrgan(target, LeftHand),
            DevilContractEffect.RestoreRightHand => !_mobState.IsDead(target) && _initialBody.HasInitialOrgan(target, RightHand),
            DevilContractEffect.WhiteFlash => HasComp<MobStateComponent>(target) && !_mobState.IsDead(target),
            DevilContractEffect.Silence => !_mobState.IsDead(target) && _contractBodyStatuses.CanAddStatusEffect(target, ContractMute),
            DevilContractEffect.BloodHaste => !_mobState.IsDead(target) && _contractBodyStatuses.CanAddStatusEffect(target, ContractHaste),
            DevilContractEffect.ChronoSlow => !_mobState.IsDead(target) && _contractBodyStatuses.CanAddStatusEffect(target, ContractSlow),
            DevilContractEffect.MouseForm or DevilContractEffect.LizardForm => CanPolymorphContractTarget(target),
            DevilContractEffect.BodyChange => choice.BodyChange is { } change && CanChangeBody(target, change),
            DevilContractEffect.Roleplay => previewRoleplay || HasComp<ActorComponent>(target),
            DevilContractEffect.Love or DevilContractEffect.Separation or DevilContractEffect.Hatred => _mobState.IsAlive(target),
            _ => true,
        };
    }

    private string DescribeTerm(DevilContractChoice choice, EntityUid target, bool preview = false)
    {
        var type = DevilContractRules.GetEffectType(choice.Effect).ToString().ToLowerInvariant();
        var trigger = choice.Trigger.ToString().ToLowerInvariant();
        var action = choice.Effect.ToString().ToLowerInvariant();
        var effect = choice.Effect == DevilContractEffect.SummonItem && TryGetContractItem(choice.ItemId, out var item)
            ? Loc.GetString("adt-devil-effect-summonitem-name", ("item", item.Name))
            : choice.BodyChange is { } change ? DevilBodyChanges.Describe(change)
            : Loc.GetString($"adt-devil-effect-{action}", ("text", choice.RoleplayTitle ?? Loc.GetString("adt-devil-roleplay-other")),
                ("other", TryResolveRelationshipTarget(choice, out var partner) ? Name(partner) : "?"));
        return Loc.GetString("adt-devil-contract-line",
            ("type", Loc.GetString($"adt-devil-contract-type-{type}")),
            ("when", Loc.GetString($"adt-devil-contract-when-{trigger}", ("amount", choice.Threshold))),
            ("effect", effect),
            ("target", preview ? Loc.GetString("adt-devil-contract-seller-target") : Name(target)));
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

        return reasons.Count > 0 ? (2, string.Join(", ", reasons)) : (1, "");
    }

    private decimal GetEffectCost(DevilContractChoice choice, EntityUid target, out int multiplier, out string reason)
    {
        (multiplier, reason) = GetProtection(target);
        var cost = choice.Effect == DevilContractEffect.SummonItem
            ? DevilContractCatalog.GetPrice(_devilPrototypes.Index<EntityPrototype>(choice.ItemId!))
            : choice.BodyChange is { } change ? DevilBodyChanges.Price(change)
            : DevilContractCards.Entries.TryGetValue(choice.Effect, out var card) ? card.Cost : OtherContractCosts[choice.Effect];
        return cost * multiplier;
    }

    public DevilContractState DescribeContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices,
        bool draft, string warning)
    {
        var lines = new List<DevilContractLine>();
        var targets = new List<DevilContractTarget>();
        var selectedSeller = default(DevilContractTarget);
        var total = 0m;
        var preview = draft && seller == EntityUid.Invalid;
        var canRunTests = draft && CanRunContractTests(author);
        foreach (var choice in choices)
        {
            var validTerms = HasValidTerms(choice);
            if (validTerms && preview && choice.Target == NetEntity.Invalid)
            {
                lines.Add(new DevilContractLine(DescribeTerm(choice, author, preview: true), "—"));
                continue;
            }

            if (!validTerms || GetEffectTarget(author, seller, choice) is not { } target ||
                (!CanApplyEffect(choice, target, previewRoleplay: canRunTests) || !CanResolveRelationship(choice, target)))
            {
                var issue = Loc.GetString("adt-devil-contract-invalid");
                if (warning.Length == 0)
                    warning = issue;
                lines.Add(new DevilContractLine(issue, "—"));
                continue;
            }

            var cost = GetEffectCost(choice, target, out var multiplier, out var reason);
            total += cost;
            var description = DescribeTerm(choice, target);
            var price = draft ? FormatSoulCost(cost) : "";
            if (draft && multiplier > 1)
                price = Loc.GetString("adt-devil-contract-multiplier", ("cost", price), ("factor", multiplier), ("reason", reason));

            lines.Add(new DevilContractLine(description, price));
        }

        if (draft)
        {
            _minds.TryGetMind(author, out var viewerMind, out _);
            var query = EntityQueryEnumerator<MobStateComponent>();
            while (query.MoveNext(out var mob, out _))
            {
                if (!OnSameGrid(author, mob) || TerminatingOrDeleted(mob))
                    continue;

                var (multiplier, reason) = GetProtection(mob);
                if (mob == seller)
                    continue;
                var label = mob == author ? Loc.GetString("adt-devil-contract-executor-target", ("name", Name(author))) : Name(mob);
                targets.Add(new DevilContractTarget(GetNetEntity(mob), label, PriceMultiplier: multiplier, PriceReason: reason));
            }

            if (Exists(seller))
            {
                var canOffer = CanCreateContractPaper(author, seller);
                var canTest = canRunTests && IsContractSellerBody(author, seller);
                var pending = canTest && HasPendingTestContract(seller);
                var canCancel = pending && TryGetSale(seller, out var sale) && sale.Creditor == viewerMind;
                var (multiplier, reason) = GetProtection(seller);
                selectedSeller = new DevilContractTarget(GetNetEntity(seller), Name(seller), canOffer,
                    canTest && !HasSoldSoul(seller), pending, canCancel, PriceMultiplier: multiplier, PriceReason: reason);
            }
        }

        var economy = GetEconomy(author);
        var capacity = economy == null ? "" : Loc.GetString("adt-devil-contract-capacity", ("souls", economy.Souls));
        var totalText = preview
            ? Loc.GetString("adt-devil-contract-preview")
            : Loc.GetString("adt-devil-contract-total", ("cost", FormatSoulCost(total)));
        var selected = Exists(seller) ? GetNetEntity(seller) : NetEntity.Invalid;
        return new DevilContractState(draft, selected != NetEntity.Invalid ? Name(seller) : "", capacity, totalText,
            warning, [.. lines], targets.OrderBy(target => target.Name).ToArray(),
            selectedSeller);
    }

    public string SignContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices) =>
        SignContract(author, seller, choices, testContract: false);

    private string SignContract(EntityUid author, EntityUid seller, List<DevilContractChoice> choices, bool testContract,
        bool validateOnly = false, EntityUid? paper = null)
    {
        if (HasSoldSoul(seller))
            return Loc.GetString("adt-devil-contract-soul-sold");

        EntityUid sellerMind = default;
        var validSeller = testContract
            ? CanRunContractTests(author) && IsContractSellerBody(author, seller)
            : CanOfferContract(author, seller, out sellerMind);
        if (!validSeller)
            return Loc.GetString(testContract ? "adt-devil-contract-test-unavailable" : "adt-devil-contract-seller-unavailable");
        if (choices.Count is 0 or > DevilContractRules.MaxTerms || GetEconomy(author) is not { } economy ||
            !_minds.TryGetMind(author, out var authorMind, out _))
            return Loc.GetString("adt-devil-contract-invalid");

        var soldBody = ResolveSaleBody(seller);

        var cost = 0m;
        var terms = new List<DevilContractTerm>(choices.Count);
        foreach (var choice in choices)
        {
            if (!HasValidTerms(choice) || GetEffectTarget(author, seller, choice) is not { } target ||
                (!CanApplyEffect(choice, target, previewRoleplay: testContract) || !CanResolveRelationship(choice, target)))
                return Loc.GetString("adt-devil-contract-invalid");

            var price = GetEffectCost(choice, target, out _, out _);
            cost += price;
            terms.Add(new DevilContractTerm(choice, target, Transform(target).GridUid, DescribeTerm(choice, target))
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
            return Loc.GetString("adt-devil-contract-over-capacity", ("cost", FormatSoulCost(cost)), ("souls", economy.Souls));

        if (validateOnly)
            return "";

        if (paper is { } signedPaper)
        {
            PlayContractBurn(_transform.GetMoverCoordinates(signedPaper));
            Del(signedPaper);
        }

        var contract = Spawn(null, Robust.Shared.Map.MapCoordinates.Nullspace);
        var sale = EnsureComp<ADTDevilSoulComponent>(contract);
        MarkSoulSold(seller, contract);
        MarkSoulSold(soldBody, contract);
        sale.Creditor = authorMind;
        sale.SellerMind = testContract ? null : sellerMind;
        sale.Body = soldBody;
        sale.SellerEntity = seller;
        sale.SignedAsGhost = HasComp<GhostComponent>(seller);
        sale.IsTestContract = testContract;
        sale.ContractDamage = 0;
        sale.PendingTerms.AddRange(terms);
        if (sale.SignedAsGhost && (HasComp<GhostComponent>(soldBody) || _mobState.IsDead(soldBody)))
            MarkContractDeath(sale);
        economy.Souls++;
        SyncResources(author, economy);

        var notice = Loc.GetString(testContract ? "adt-devil-contract-test-signed" : "adt-devil-contract-signed");
        _popup.PopupEntity(notice, seller, seller);
        _popup.PopupEntity(notice, author, author);
        ExecuteReadyTerms(sale, _timing.CurTime);
        return "";
    }

    private void UpdateContracts(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilSoulComponent>();
        while (query.MoveNext(out var contract, out var soul))
        {
            if (soul.PendingTerms.Count > 0)
                ExecuteReadyTerms(soul, now);

            if (soul.IsTestContract || soul.Claimed || soul.SellerMind is not { } mind ||
                !TryComp<Content.Shared.Mind.MindComponent>(mind, out var state))
            {
                if (soul.PendingTerms.Count == 0 && !Exists(soul.Body) && !Exists(soul.SellerEntity))
                    QueueDel(contract);
                continue;
            }

            if (Exists(soul.Body) && !HasComp<GhostComponent>(soul.Body) && !_mobState.IsDead(soul.Body))
            {
                soul.ClaimAt = null;
                continue;
            }

            soul.ClaimAt ??= now + SoulClaimDelay;
            if (now < soul.ClaimAt)
                continue;

            var current = state.VisitingEntity ?? state.OwnedEntity;
            if (state.OwnedEntity is { } newBody && newBody != soul.Body && !HasComp<GhostComponent>(newBody))
            {
                soul.Claimed = true;
                continue;
            }

            if (current is { } ghost && TryComp<GhostComponent>(ghost, out var existingGhost))
            {
                _ghosts.SetCanReturnToBody((ghost, existingGhost), false);
                if (state.OwnedEntity != ghost)
                    _minds.TransferTo(mind, ghost, ghostCheckOverride: true, mind: state);
            }
            else
            {
                var position = Exists(soul.Body) ? _transform.GetMoverCoordinates(soul.Body) : (Robust.Shared.Map.EntityCoordinates?)null;
                if (_ghosts.SpawnGhost((mind, state), position, canReturn: false) == null)
                    continue;
            }

            soul.Claimed = true;
            EnsureComp<ADTDevilClaimedMindComponent>(mind);
        }
    }

    private bool OnSameGrid(EntityUid first, EntityUid second)
    {
        return TryComp<TransformComponent>(first, out var left) && left.GridUid is { } grid &&
            TryComp<TransformComponent>(second, out var right) && right.GridUid == grid;
    }

    private static string FormatSoulCost(decimal cost) => cost.ToString("0.##", CultureInfo.CurrentCulture);
}
