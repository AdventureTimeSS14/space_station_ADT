using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Virology;
using Content.Shared.ADT.Virology.Components;
using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Body;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Virology;

public sealed partial class ADTDiseaseSystem
{
    [Dependency] private OrganHealthSystem _organHealth = default!;

    public const int MasterStageTime = 60;

    public const int MasterActiveStage = 4;

    private const float MasterViewRange = 8f;

    private const float MasterSwoonChance = 0.01f;

    private const int MasterSayChance = 5;

    private const int MasterSayCooldown = 3;

    private const float MasterDeathBrainDamage = 50f;

    private static readonly ProtoId<OrganCategoryPrototype> MasterDeathOrgan = "Brain";

    private static readonly ProtoId<DamageTypePrototype> MasterMissDamage = "Poison";

    private static readonly ProtoId<DamageTypePrototype>[] MasterHealTypes = { "Poison", "Asphyxiation" };

    private static readonly ProtoId<DamageGroupPrototype>[] MasterHealGroups = { "Brute", "Burn" };

    private void BindMaster(EntityUid uid, ADTDisease disease, ADTDiseasePrototype proto)
    {
        if (!proto.BindsMaster)
            return;

        if (disease.Master != null && TryGetEntity(disease.Master.Value, out var existing) && !Deleted(existing))
            return;

        disease.Master = GetNetEntity(uid);
        disease.MasterTimer = 0;
    }

    private void MasterAct(Entity<ADTDiseaseCarrierComponent> ent, ADTDisease disease)
    {
        if (disease.Master == null)
            return;

        var state = disease.Loyalty ??= new ADTLoyaltyState();
        ProcessLoyaltyDelays(ent, state);

        if (disease.Stage < MasterActiveStage)
            return;

        if (!TryGetEntity(disease.Master.Value, out var found) ||
            found is not { } master ||
            Deleted(master) ||
            _mobState.IsDead(master))
        {
            LoseMaster(ent, state);
            return;
        }

        if (master == ent.Owner)
            return;

        state.MasterName = Name(master);
        state.AwaitingDeath = true;
        state.SayTimer++;

        var sees = _examine.InRangeUnOccluded(ent.Owner, master, MasterViewRange);
        if (sees)
        {
            disease.MasterTimer = Math.Max(disease.MasterTimer - (disease.MasterTimer / 10 + 1), 0);

            if (_random.Prob(MasterSwoonChance))
            {
                SayLoyalty(ent, state, "admire", 4);
                state.Swooning = true;
            }
        }
        else
        {
            disease.MasterTimer++;
            state.AwaitingReunion = true;
        }

        var stage = GetMissStage(disease.MasterTimer);
        if (sees)
            ActNearMaster(ent, state, stage);
        else
            ActAwayFromMaster(ent, state, master, stage);

        if (Transform(ent).MapID == Transform(master).MapID)
            ApplyLoyaltyHealth(ent, disease.MasterTimer, stage, sees);
    }

    private static int GetMissStage(int timer)
    {
        return timer switch
        {
            <= MasterStageTime => 0,
            <= MasterStageTime * 2 => 1,
            <= MasterStageTime * 4 => 2,
            _ => 3,
        };
    }

    private void ActNearMaster(Entity<ADTDiseaseCarrierComponent> ent, ADTLoyaltyState state, int stage)
    {
        if (stage == 0)
        {
            if (!CanSayLoyalty(state))
                return;

            SayLoyalty(ent, state, "present", 7);
            state.SayTimer = 0;
            return;
        }

        if (!state.AwaitingReunion)
            return;

        state.AwaitingReunion = false;
        SayLoyalty(ent, state, $"found-{stage}");
        state.SayTimer = 0;
    }

    private void ActAwayFromMaster(Entity<ADTDiseaseCarrierComponent> ent, ADTLoyaltyState state, EntityUid master, int stage)
    {
        if (stage == 0)
        {
            if (_random.Prob(MasterSayChance / 100f))
                _popup.PopupEntity(PickLoyaltyLine(ent, state, "miss-soft", 2), ent.Owner, ent.Owner);

            return;
        }

        if (!CanSayLoyalty(state))
            return;

        SayLoyalty(ent, state, $"miss-{stage}", 3);
        state.SayTimer = 0;

        state.Whisper = Loc.GetString($"adt-disease-loyalty-voice-{stage}", ("direction", GetMasterDirection(ent, master)));
        state.WhisperStage = stage;
        state.WhisperTime = _timing.CurTime + TimeSpan.FromSeconds(_random.Next(2, 21));
    }

    private void ApplyLoyaltyHealth(Entity<ADTDiseaseCarrierComponent> ent, int timer, int stage, bool sees)
    {
        if (sees)
        {
            if (stage != 0)
                return;

            var heal = RoundTo(timer / (float) MasterStageTime, 0.25f) - 1f;
            if (heal >= 0f)
                return;

            foreach (var type in MasterHealTypes)
            {
                _damage.TryChangeDamage(ent.Owner, new DamageSpecifier(_proto.Index(type), heal), true, false);
            }

            foreach (var group in MasterHealGroups)
            {
                _damage.HealEvenly(ent.Owner, heal, group);
            }

            return;
        }

        var damage = stage switch
        {
            0 => 0f,
            1 => RoundTo(timer / (8f * MasterStageTime), 0.025f),
            2 => RoundTo(timer / (6f * MasterStageTime), 0.125f),
            _ => RoundTo(timer / (4f * MasterStageTime), 0.25f),
        };

        if (damage > 0f)
            _damage.TryChangeDamage(ent.Owner, new DamageSpecifier(_proto.Index(MasterMissDamage), damage), true, false);
    }

    private static float RoundTo(float value, float step)
    {
        return MathF.Floor(value / step + 0.5f) * step;
    }

    private void LoseMaster(Entity<ADTDiseaseCarrierComponent> ent, ADTLoyaltyState state)
    {
        if (!state.AwaitingDeath)
            return;

        state.AwaitingDeath = false;
        state.CryTime = _timing.CurTime + TimeSpan.FromSeconds(_random.Next(3, 11));

        _popup.PopupEntity(
            Loc.GetString("adt-disease-loyalty-master-dead", ("name", state.MasterName)),
            ent.Owner,
            ent.Owner,
            PopupType.LargeCaution);
        _chat.TryEmoteWithChat(ent.Owner, "Scream", ignoreActionBlocker: true, forceEmote: true);
        _organHealth.ChangeDamage(ent.Owner, MasterDeathOrgan, MasterDeathBrainDamage);
    }

    private void ProcessLoyaltyDelays(Entity<ADTDiseaseCarrierComponent> ent, ADTLoyaltyState state)
    {
        if (state.Swooning)
        {
            state.Swooning = false;
            _statusEffects.TryAddStatusEffectDuration(ent.Owner, "StatusEffectKnockdown", TimeSpan.FromSeconds(1));
        }

        if (state.Whisper is { } whisper && _timing.CurTime >= state.WhisperTime)
        {
            state.Whisper = null;
            var type = state.WhisperStage switch
            {
                1 => PopupType.Small,
                2 => PopupType.MediumCaution,
                _ => PopupType.LargeCaution,
            };
            _popup.PopupEntity(whisper, ent.Owner, ent.Owner, type);
        }

        if (state.CryTime is { } cry && _timing.CurTime >= cry)
        {
            state.CryTime = null;
            _chat.TryEmoteWithChat(ent.Owner, "Crying", ignoreActionBlocker: true, forceEmote: true);
        }
    }

    private string GetMasterDirection(EntityUid uid, EntityUid master)
    {
        var xform = Transform(uid);
        if (xform.MapID != Transform(master).MapID)
            return "far";

        var offset = _transform.GetWorldPosition(master) - _transform.GetWorldPosition(uid);
        if (xform.GridUid is { } grid)
            offset = (-_transform.GetWorldRotation(grid)).RotateVec(offset);

        return offset.GetDir().ToString().ToLowerInvariant();
    }

    private bool CanSayLoyalty(ADTLoyaltyState state)
    {
        return state.SayTimer > MasterSayCooldown &&
               _random.Prob(Math.Min((MasterSayChance + state.SayTimer) / 100f, 1f));
    }

    private string PickLoyaltyLine(EntityUid uid, ADTLoyaltyState state, string key, int count)
    {
        return Loc.GetString($"adt-disease-loyalty-{key}-{_random.Next(1, count + 1)}", ("name", state.MasterName), ("ent", uid));
    }

    private void SayLoyalty(EntityUid uid, ADTLoyaltyState state, string key, int count)
    {
        _chat.TrySendInGameICMessage(uid, PickLoyaltyLine(uid, state, key, count), InGameICChatType.Speak, hideChat: false, hideLog: true);
    }

    private void SayLoyalty(EntityUid uid, ADTLoyaltyState state, string key)
    {
        var message = Loc.GetString($"adt-disease-loyalty-{key}", ("name", state.MasterName), ("ent", uid));
        _chat.TrySendInGameICMessage(uid, message, InGameICChatType.Speak, hideChat: false, hideLog: true);
    }
}
