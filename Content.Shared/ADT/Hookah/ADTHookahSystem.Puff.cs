using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.ADT.Hookah;

public sealed partial class ADTHookahSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ReactiveSystem _reactive = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private record struct LiquidResult(
        float Harshness,
        float Strength,
        EntProtoId? Exhale,
        LocId? Message,
        LocId? TemperatureMessage,
        bool Dry);

    private void OnPuffDoAfter(Entity<ADTHookahComponent> ent, ref ADTHookahPuffDoAfterEvent args)
    {
        if (_net.IsClient)
            return;

        StopPuffing(ent);

        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        var user = args.User;

        if (GetBowlItem(ent) is not { } bowl)
        {
            _popup.PopupEntity(Loc.GetString("adt-hookah-puff-no-tobacco"), user, user);
            return;
        }

        var lit = CountCoals(ent, ADTHookahCoalState.Lit);
        if (lit == 0)
        {
            _popup.PopupEntity(Loc.GetString("adt-hookah-puff-no-heat"), user, user);
            return;
        }

        var heated = IsHeated(ent);
        var overheated = lit > ent.Comp.OptimalCoals;
        var liquid = EvaluateLiquid(ent);
        var flavor = CompOrNull<ADTHookahTobaccoComponent>(bowl)?.Flavor;

        var amount = ent.Comp.PuffAmount * liquid.Strength;
        if (!heated)
            amount *= ent.Comp.ColdPuffModifier;

        if (overheated)
            amount *= ent.Comp.OverheatBurnModifier;

        var inhaled = TakeFromBowl(ent, bowl, amount, user);
        if (inhaled.Volume <= 0)
        {
            _popup.PopupEntity(Loc.GetString("adt-hookah-puff-no-tobacco"), user, user);
            return;
        }

        if (TryComp<BloodstreamComponent>(user, out var bloodstream))
        {
            _reactive.DoEntityReaction(user, inhaled, ReactionMethod.Ingestion);
            _bloodstream.TryAddToBloodstream((user, bloodstream), inhaled);
        }

        Spawn(liquid.Exhale ?? ent.Comp.ExhaleEffect, Transform(user).Coordinates);
        _audio.PlayPvs(ent.Comp.ExhaleSound, user);

        var parts = new List<string>
        {
            Loc.GetString(heated ? "adt-hookah-puff-self" : "adt-hookah-puff-self-cold"),
        };

        if (overheated)
            parts.Add(Loc.GetString("adt-hookah-puff-overheat"));
        else if (flavor != null)
            parts.Add(Loc.GetString(flavor.Value));

        if (liquid.Message is { } message)
            parts.Add(Loc.GetString(message));

        if (liquid.TemperatureMessage is { } temperatureMessage)
            parts.Add(Loc.GetString(temperatureMessage));

        _popup.PopupEntity(string.Join(" ", parts), user, user);
        _popup.PopupEntity(Loc.GetString("adt-hookah-puff-others", ("user", user)), user, Filter.PvsExcept(user), true);

        var harshness = liquid.Harshness;
        if (overheated)
            harshness += ent.Comp.OverheatHarshness;

        if (liquid.Dry)
            _damageable.TryChangeDamage(user, ent.Comp.DryDamage, origin: ent);

        var coughed = harshness > 0 && _random.Prob(Math.Clamp(harshness, 0f, 1f));
        if (coughed)
            _chat.TryEmoteWithChat(user, ent.Comp.CoughEmote, ignoreActionBlocker: true);

        if (!liquid.Dry)
            ApplyHigh(ent, user, liquid.Strength, !coughed);

        TryOverflow(ent, user);
    }

    private void ApplyHigh(Entity<ADTHookahComponent> ent, EntityUid user, float strength, bool canLaugh)
    {
        var (before, after) = AddCappedStatus(user, ent.Comp.HighEffect, ent.Comp.HighPerPuff * strength, ent.Comp.HighMax);

        if (after >= ent.Comp.LaughThreshold && before < ent.Comp.LaughThreshold)
            _popup.PopupEntity(Loc.GetString("adt-hookah-high-dizzy"), user, user);

        if (after >= ent.Comp.VisionThreshold)
        {
            var (visionBefore, _) = AddCappedStatus(user, ent.Comp.VisionEffect, ent.Comp.VisionPerPuff * strength, ent.Comp.VisionMax);
            if (visionBefore == TimeSpan.Zero)
                _popup.PopupEntity(Loc.GetString("adt-hookah-high-vision"), user, user, PopupType.Medium);
        }

        if (canLaugh && after >= ent.Comp.LaughThreshold && _random.Prob(ent.Comp.LaughChance))
            _chat.TryEmoteWithChat(user, ent.Comp.LaughEmote, ignoreActionBlocker: true);
    }

    private (TimeSpan Before, TimeSpan After) AddCappedStatus(EntityUid user, EntProtoId effect, TimeSpan add, TimeSpan max)
    {
        var now = _timing.CurTime;
        var before = TimeSpan.Zero;
        if (_statusEffects.TryGetTime(user, effect, out var time) && time.EndEffectTime is { } end && end > now)
            before = end - now;

        var after = before + add;
        if (after > max)
            after = max;

        if (after <= before || !_statusEffects.TrySetStatusEffectDuration(user, effect, after))
            return (before, before);

        return (before, after);
    }

    private Solution TakeFromBowl(Entity<ADTHookahComponent> ent, EntityUid bowl, FixedPoint2 amount, EntityUid user)
    {
        var taken = new Solution();
        var remaining = false;

        foreach (var (_, soln) in _solutions.EnumerateSolutions(bowl))
        {
            var needed = amount - taken.Volume;
            if (needed > 0 && soln.Comp.Solution.Volume > 0)
                taken.AddSolution(_solutions.SplitSolution(soln, needed), ProtoMan);

            if (soln.Comp.Solution.Volume > 0)
                remaining = true;
        }

        if (!remaining)
        {
            Del(bowl);
            UpdateHookah(ent);
            _popup.PopupEntity(Loc.GetString("adt-hookah-bowl-burnt"), ent, user);
        }

        return taken;
    }

    private LiquidResult EvaluateLiquid(Entity<ADTHookahComponent> ent)
    {
        if (!_solutions.TryGetSolution(ent.Owner, ent.Comp.FlaskSolution, out _, out var flask) || flask.Volume <= 0)
            return new LiquidResult(ent.Comp.DryHarshness, 1f, null, "adt-hookah-puff-dry", null, true);

        var total = flask.Volume.Float();
        var harshness = 0f;
        var strength = 0f;
        var shares = new Dictionary<ADTHookahLiquidProfile, float>();

        foreach (var reagent in flask.Contents)
        {
            var quantity = reagent.Quantity.Float();
            var profile = FindLiquidProfile(ent, reagent.Reagent.Prototype);

            harshness += (profile?.Harshness ?? 0f) * quantity;
            strength += (profile?.Strength ?? 1f) * quantity;

            if (profile != null)
                shares[profile] = shares.GetValueOrDefault(profile) + quantity;
        }

        harshness /= total;
        strength /= total;

        ADTHookahLiquidProfile? dominant = null;
        if (shares.Count > 0)
        {
            var best = shares.MaxBy(pair => pair.Value);
            if (best.Value >= total * 0.3f)
                dominant = best.Key;
        }

        LocId? temperatureMessage = null;
        if (flask.Temperature <= ent.Comp.ColdTemperature)
        {
            harshness += ent.Comp.ColdHarshness;
            temperatureMessage = "adt-hookah-puff-cold-liquid";
        }
        else if (flask.Temperature >= ent.Comp.HotTemperature)
        {
            harshness += ent.Comp.HotHarshness;
            temperatureMessage = "adt-hookah-puff-hot-liquid";
        }

        return new LiquidResult(harshness, strength, dominant?.Exhale, dominant?.Message, temperatureMessage, false);
    }

    private static ADTHookahLiquidProfile? FindLiquidProfile(Entity<ADTHookahComponent> ent, ProtoId<ReagentPrototype> reagent)
    {
        foreach (var profile in ent.Comp.Liquids)
        {
            foreach (var id in profile.Reagents)
            {
                if (id == reagent)
                    return profile;
            }
        }

        return null;
    }

    private void TryOverflow(Entity<ADTHookahComponent> ent, EntityUid user)
    {
        if (!_solutions.TryGetSolution(ent.Owner, ent.Comp.FlaskSolution, out var soln, out var flask)
            || flask.Volume < ent.Comp.OverflowVolume)
        {
            return;
        }

        var sip = _solutions.SplitSolution(soln.Value, ent.Comp.OverflowSip);
        if (sip.Volume <= 0)
            return;

        if (TryComp<BloodstreamComponent>(user, out var bloodstream))
        {
            _reactive.DoEntityReaction(user, sip, ReactionMethod.Ingestion);
            _bloodstream.TryAddToBloodstream((user, bloodstream), sip);
        }

        _popup.PopupEntity(Loc.GetString("adt-hookah-puff-overflow"), user, user, PopupType.SmallCaution);
        _chat.TryEmoteWithChat(user, ent.Comp.CoughEmote, ignoreActionBlocker: true);
    }
}
