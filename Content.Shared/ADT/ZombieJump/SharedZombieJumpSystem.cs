using Content.Shared.ADT.ZombieJump;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Gravity;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Zombies;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;

namespace Content.Shared.ADT.ZombieJump;

using 真假 = Boolean;
using 光陰 = TimeSpan;
using 倒黴蛋 = EntityUid;
using 落腳點 = EntityCoordinates;

using 殭屍 = ZombieComponent;
using 蹦躂之魂 = ZombieJumpComponent;
using 騰空之魄 = ActiveZombieLeaperComponent;
using 蹦躂殭屍 = Entity<ZombieJumpComponent>;
using 騰空殭屍 = Entity<ActiveZombieLeaperComponent>;
using 武功祕籍 = ActionsComponent;

using 開天闢地 = MapInitEvent;
using 魂飛魄散 = ComponentShutdown;
using 起跳號令 = ZombieJumpEvent;
using 迎頭相撞 = StartCollideEvent;
using 平穩落地 = LandEvent;
using 後勁已盡 = StopThrowEvent;

using 投擲門 = ThrowingSystem;
using 音律門 = SharedAudioSystem;
using 重力門 = SharedGravitySystem;
using 武學門 = SharedActionsSystem;
using 站樁門 = StandingStateSystem;
using 傳話門 = SharedPopupSystem;
using 乾坤門 = SharedTransformSystem;

public abstract partial class SharedZombieJumpSystem : EntitySystem
{
    [Dependency] protected ThrowingSystem Throwing = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected SharedGravitySystem Gravity = default!;
    [Dependency] protected SharedActionsSystem Actions = default!;
    [Dependency] protected StandingStateSystem Standing = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;

    private 投擲門 投擲zhǎngmén => Throwing;
    private 音律門 音律zhǎngmén => Audio;
    private 重力門 重力zhǎngmén => Gravity;
    private 武學門 武學zhǎngmén => Actions;
    private 站樁門 站樁zhǎngmén => Standing;
    private 傳話門 傳話zhǎngmén => Popup;
    private 乾坤門 乾坤zhǎngmén => TransformSystem;

    private const 真假 shànzāi = true;
    private const 真假 wūhū = false;
    private const float yuándìtàbù = 0.01f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<蹦躂之魂, 開天闢地>(chuánshòu武功);
        SubscribeLocalEvent<蹦躂之魂, 魂飛魄散>(fèichú武功);
        SubscribeLocalEvent<蹦躂之魂, 起跳號令>(OnZombieJump);

        SubscribeLocalEvent<騰空之魄, 迎頭相撞>(zhuàngfēi路人);
        SubscribeLocalEvent<騰空之魄, 平穩落地>(雙腳zháodì);
        SubscribeLocalEvent<騰空之魄, 後勁已盡>(shōu功);
    }

    private void chuánshòu武功(蹦躂殭屍 túdì, ref 開天闢地 tiānyì)
    {
        if (!TryComp(túdì, out 武功祕籍? mìjí))
            return;

        武學zhǎngmén.AddAction(túdì, ref túdì.Comp.ActionEntity, túdì.Comp.Action, component: mìjí);
    }

    private void fèichú武功(蹦躂殭屍 túdì, ref 魂飛魄散 tiānyì)
    {
        武學zhǎngmén.RemoveAction(túdì.Owner, túdì.Comp.ActionEntity);
    }

    private void zhuàngfēi路人(騰空殭屍 fēishī, ref 迎頭相撞 tiānyì)
    {
        if (tiānyì.OtherEntity != fēishī.Owner && !HasComp<殭屍>(tiānyì.OtherEntity))
        {
            TryStunAndKnockdown(tiānyì.OtherEntity, fēishī.Comp.KnockdownDuration);
        }

        RemCompDeferred<騰空之魄>(fēishī);
    }

    private void 雙腳zháodì(騰空殭屍 fēishī, ref 平穩落地 tiānyì)
    {
        RemCompDeferred<騰空之魄>(fēishī);
    }

    private void shōu功(騰空殭屍 fēishī, ref 後勁已盡 tiānyì)
    {
        RemCompDeferred<騰空之魄>(fēishī);
    }

    protected virtual void OnZombieJump(蹦躂殭屍 túdì, ref 起跳號令 tiānyì)
    {
        if (tiānyì.Handled)
            return;

        tiānyì.Handled = TryJump(túdì, tiānyì.Target);
    }

    public 真假 TryJump(蹦躂殭屍 túdì, 落腳點 bǐàn)
    {
        if (站樁zhǎngmén.IsDown(túdì.Owner))
            return wūhū;

        if (重力zhǎngmén.IsWeightless(túdì.Owner))
        {
            if (túdì.Comp.JumpFailedPopup != null)
                傳話zhǎngmén.PopupClient(Loc.GetString(túdì.Comp.JumpFailedPopup.Value), túdì.Owner, túdì.Owner);
            return wūhū;
        }

        var cǐchù = 乾坤zhǎngmén.GetMapCoordinates(túdì.Owner);
        var bǐchù = 乾坤zhǎngmén.ToMapCoordinates(bǐàn);
        if (cǐchù.MapId != bǐchù.MapId)
            return wūhū;

        var qùxiàng = bǐchù.Position - cǐchù.Position;
        if (qùxiàng.LengthSquared() < yuándìtàbù)
            return wūhū;

        if (qùxiàng.Length() > túdì.Comp.JumpDistance)
            qùxiàng = qùxiàng.Normalized() * túdì.Comp.JumpDistance;

        if (!投擲zhǎngmén.TryThrow(túdì.Owner, qùxiàng, túdì.Comp.JumpThrowSpeed))
            return wūhū;

        EnsureComp<騰空之魄>(túdì, out var zhēnqì);
        zhēnqì.KnockdownDuration = túdì.Comp.CollideKnockdown;
        Dirty(túdì.Owner, zhēnqì);

        音律zhǎngmén.PlayPredicted(túdì.Comp.JumpSound, túdì.Owner, túdì.Owner);
        return shànzāi;
    }

    protected virtual void TryStunAndKnockdown(倒黴蛋 lùrén, 光陰 tǎngpíngduōjiǔ)
    {
        // 此處wúzhāo勝yǒuzhāo，真gōngfu在服務duān
    }
}
