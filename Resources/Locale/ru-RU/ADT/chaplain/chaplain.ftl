chaplain-not-enough-power = Силы вашей веры недостаточно для этого!
chaplain-believer-already = { CAPITALIZE($target) } уже верующий.
chaplain-believer-too-much = Слишком много последователей!
chaplain-believer-start-self = Вы начинаете посвящать { CAPITALIZE($target) } в свою религию.
chaplain-believer-start-target = { CAPITALIZE($issuer) } хочет сделать вас последователем своей религии.
chaplain-believer-success-self = Вы посвятили { CAPITALIZE($target) } в свою религию.
chaplain-believer-success-target = Вы стали последователем религии { CAPITALIZE($issuer) }.
chaplain-holy-water-success = Вы успешно освятили содержимое { $target }!
chaplain-holy-water-nothing = Внутри { $target } нечего освящать...
chaplain-cursed-touch = Вы коснулись ЗЛА!
chaplain-holy-touch-fail-self = Вы касаетесь { $target }, но ничего не происходит.
chaplain-holy-touch-fail-target = { CAPITALIZE($issuer) } касается вас. Вы чувствуете благословение.
chaplain-candle-transform-success = Вы успешно освятили { $target }!
chaplain-holy-shield-start = Вас окутывает святой свет.
chaplain-holy-shield-end = Святой щит рассеивается.
chaplain-prayer-cooldown = Эта молитва ещё не может быть услышана снова.
chaplain-prayer-no-chaplain = Ваш священник не может услышать вашу молитву.
chaplain-prayer-chaplain-far = Ваш священник слишком далеко.
chat-speech-verb-name-prayer = Молитва
chat-speech-verb-prayer-1 = молится
chat-speech-verb-prayer-2 = возносит молитву
chaplain-believer-mindshield = Имплант защиты разума не даёт { CAPITALIZE($target) } принять вашу веру.
chaplain-exorcism-self = Вы обрушиваете святую силу на { $target }.
chaplain-exorcism-target = Святая сила жжёт вас изнутри!
chaplain-blessing-self = Вы благословляете { $target }.
chaplain-blessing-target = { CAPITALIZE($issuer) } благословляет вас.
chaplain-briefing = Вы - священник. Ваша вера в бога столь сильна, что он одарил вас частью своих сил. Взамен вы должны защитить станцию от нечистых сил.
chaplain-briefing-wrapped = [color=gold][bold]{ $message }[/bold][/color]
# EUI
accept-religion-window-title = Религия
accept-religion-window-prompt-text-part = Согласитесь ли вы стать последователем религии?
accept-religion-window-accept-button = Принять
accept-religion-window-deny-button = Отказаться
# Обновление алтарей
altar-only-chaplain-use = вы кладете предмет на алтарь, но ничего не происходит...
chaplain-for-the-worthy = вы почувствовали шок от того, что не достойны этого орудия...
chaplain-for-the-worthy-equip = Лишь достойный слуга веры может облачиться в это.
chaplain-relic-required = Без святого креста вы бессильны.

reagent-comp-condition-chaplain = священник
unholy-ward-examine = [color=gold]Освящённый доспех ослабляет удары нечисти, пока на носителе святой крест.[/color]
reagent-effect-guidebook-holy-damage =
    { $chance ->
        [1] Наносит
       *[other] наносят
    } нечисти { $amount } единиц святого урона
