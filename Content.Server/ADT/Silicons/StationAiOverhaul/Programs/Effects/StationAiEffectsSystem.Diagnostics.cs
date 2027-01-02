using Content.Server.Power.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Atmos;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Doors.Components;
using Content.Shared.Examine;
using Content.Shared.HealthExaminable;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Temperature.Components;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private BloodstreamSystem _blood = default!;

    private void InitializeDiagnostics()
    {
        SubscribeLocalEvent<HealthExaminableComponent, HealthBeingExaminedEvent>(OnHealthExamined);
        SubscribeLocalEvent<GetVerbsEvent<ExamineVerb>>(OnDiagnosticVerbs);
    }

    private void OnHealthExamined(Entity<HealthExaminableComponent> target, ref HealthBeingExaminedEvent args)
    {
        if (Diagnostics(args.Examiner, target) is not { } readings)
            return;

        args.Message.PushNewline();
        args.Message.AddMessage(readings);
    }

    private void OnDiagnosticVerbs(GetVerbsEvent<ExamineVerb> args)
    {
        var target = args.Target;
        if (HasComp<HealthExaminableComponent>(target) && HasComp<DamageableComponent>(target))
            return;

        if (Diagnostics(args.User, target) is not { } readings)
            return;

        var mob = HasComp<MobStateComponent>(target);
        args.Verbs.Add(new ExamineVerb
        {
            Text = Loc.GetString(mob ? "health-examinable-verb-text" : "adt-ai-project-medical"),
            Category = VerbCategory.Examine,
            Icon = new SpriteSpecifier.Texture(new(mob
                ? "/Textures/Interface/VerbIcons/rejuvenate.svg.192dpi.png"
                : "/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Act = () => _examine.SendExamineTooltip(args.User, target, readings, false, false),
        });
    }

    internal FormattedMessage? Diagnostics(EntityUid user, EntityUid target)
    {
        var basic = false;
        var detailed = false;
        StationAiBorgProgramsComponent? borg = null;
        if (TryComp<StationAiProjectsComponent>(user, out var brain))
        {
            if (!brain.Connected)
                return null;

            basic = brain.Projects[AiProjectId.MedicalHud].Running;
            detailed = brain.Projects[AiProjectId.Examine].Running && HasComp<MobStateComponent>(target);
            if ((!basic && !detailed) || !_projects.TryGetGrid(user, out _) || !Visible(user, target))
                return null;
        }
        else if (!TryComp(user, out borg) || CompOrNull<BorgChassisComponent>(user)?.Active != true ||
                 !_examine.IsInDetailsRange(user, target) || !_examine.CanExamine(user, target))
            return null;

        var msg = new FormattedMessage();
        void Line(Color color, string text)
        {
            if (!msg.IsEmpty)
                msg.PushNewline();
            msg.PushColor(color);
            msg.AddText(text);
            msg.Pop();
        }

        var damageable = CompOrNull<DamageableComponent>(target);
        if ((basic || borg?.Modifier(AiModifier.BorgDamageScan) > 0) && damageable != null)
        {
            var damage = (double) damageable.TotalDamage;
            Line(damage > 0 ? Color.Salmon : Color.LightGreen, Loc.GetString("adt-ai-hud-damage", ("value", damage)));
        }
        if (basic && TryComp<TemperatureComponent>(target, out var temp))
            Line(Color.LightSkyBlue, Loc.GetString("adt-ai-hud-temperature", ("value", Math.Round(temp.Temperature - Atmospherics.T0C, 1))));
        if ((basic || borg?.Modifier(AiModifier.BorgCellScan) > 0) && _cells.TryGetBatteryFromSlotOrEntity(target, out var cell))
        {
            var battery = cell.Value.AsNullable();
            var level = _battery.GetChargeLevel(battery);
            var charge = basic
                ? Loc.GetString("adt-ai-hud-charge", ("value", Math.Round(level * 100)))
                : Loc.GetString("adt-ai-borg-charge", ("current", Math.Round(_battery.GetCharge(battery))),
                    ("max", Math.Round(cell.Value.Comp.MaxCharge)), ("rate", Math.Round(cell.Value.Comp.ChargeRate, 2)));
            Line(level <= 0 ? Color.Salmon : Color.LightSkyBlue, charge);
        }
        if (borg?.Modifier(AiModifier.BorgPowerScan) > 0 && TryComp<ApcPowerReceiverComponent>(target, out var power))
            Line(power.Powered ? Color.LightSkyBlue : Color.Gold, Loc.GetString("adt-ai-borg-load", ("load", Math.Round(power.Load))));
        if (borg?.Modifier(AiModifier.BorgDoorScan) > 0 && TryComp<DoorComponent>(target, out var door))
        {
            var bolted = CompOrNull<DoorBoltComponent>(target)?.BoltsDown == true;
            var welded = door.State == DoorState.Welded;
            Line(bolted || welded ? Color.Gold : Color.LightGreen, Loc.GetString("adt-ai-borg-door",
                ("bolts", Loc.GetString(bolted ? "adt-ai-borg-bolted" : "adt-ai-borg-unbolted")),
                ("weld", Loc.GetString(welded ? "adt-ai-borg-welded" : "adt-ai-borg-unwelded"))));
        }
        if (detailed && TryComp<BloodstreamComponent>(target, out var blood))
        {
            var level = _blood.GetBloodLevel((target, blood));
            Line(blood.BleedAmount > 0 || level < blood.BloodlossThreshold ? Color.Salmon : Color.LightGreen,
                Loc.GetString("adt-ai-hud-blood", ("value", Math.Round(level * 100)), ("bleeding", Math.Round(blood.BleedAmount, 1))));
        }
        if (detailed && damageable != null)
        {
            foreach (var (type, value) in damageable.Damage.DamageDict)
            {
                if (value > 0)
                    Line(Color.Gold, Loc.GetString("adt-ai-hud-injury", ("type", ProtoMan.Index<DamageTypePrototype>(type).LocalizedName), ("value", value.Double())));
            }
        }
        return msg.IsEmpty ? null : msg;
    }
}
