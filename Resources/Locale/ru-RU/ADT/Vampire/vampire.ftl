# Classes
select-class-nonselected = Без класса
select-class-hemomancer = Гемомансер
select-class-umbrae = Умбра
select-class-gargantua = Гаргантюа
select-class-dantalion = Данталион
select-class-bestia = Бестия
vampire-class-goon = Вампир старой школы
vampire-class-hemomancer-desc = Повелитель крови, обращающий её в оружие и защиту.
vampire-class-umbrae-desc = Хитрый охотник, скрывающийся во мраке и тенях.
vampire-class-gargantua-desc = Воплощение грубой силы и невероятной живучести.
vampire-class-dantalion-desc = Манипулятор, подчиняющий чужую волю для достижения целей.
vampire-class-bestia-desc = Звероподобный хищник, черпающий силу из своих жертв.
vampire-class-goon-desc = Классический вампир не выбирает класс и получает свои силы по мере того, как растёт.
vampire-class-menu-hint = Наведите курсор на путь, чтобы узнать о нём больше.

# Progression
vampire-action-not-enough-vitae = Эта способность откроется, когда вы накопите { $amount } жизненной силы.
vampire-action-requires-full-power = Эта способность откроется, когда вы обретёте полную силу.
vampire-select-class-not-enough-vitae = Вы сможете выбрать класс, когда накопите { $amount } жизненной силы.
vampire-examine-self = [color=crimson]Вы накопили { $vitae } жизненной силы, и сейчас у вас { $blood } крови из { $maxBlood }. Вы испили { $victims } разных жертв, а для полной силы их нужно { $required }.[/color]
vampire-examine-next-threshold = [color=crimson]Следующий порог силы откроется, когда вы накопите { $vitae } жизненной силы.[/color]
vampire-rejuvenate-used = Вы стряхиваете с себя оковы и слабость.
vampire-true-power = Вы чувствуете, как к вам приходит истинная сила.

# Bite
vampire-blooddrink-countion = { CAPITALIZE($vampire) } впивается клыками в вашу шею!
vampire-blooddrink-self = Вы не можете пить собственную кровь.
vampire-blooddrink-rotted = { CAPITALIZE($target) } гниёт, поэтому эту кровь пить нельзя.
vampire-blooddrink-not-thrall = Вы не можете пить кровь своего раба.
vampire-blooddrink-not-sentient = Вы не можете пить кровь существа, у которого нет разума.
vampire-blooddrink-ssd = Вы не можете пить кровь того, кто погружён в глубокий сон.
vampire-blooddrink-empty = В жертве не осталось крови.
vampire-blooddrink-mouth-covered = Вы не можете укусить, пока ваш рот закрыт.
vampire-blooddrink-no-blood = В этом существе нет крови.
vampire-blooddrink-toxic = Фу! Эта кровь отдаёт плазмой и обжигает вам горло.
vampire-ingest-holyblood = ВЫ НЕ МОЖЕТЕ ПИТЬ СВЯТУЮ КРОВЬ!
vampire-bite-mark-examine = [color=darkred]На шее видны свежие следы клыков.[/color]
vampire-bite-mark-examine-many = [color=darkred]Шея покрыта множеством свежих следов клыков.[/color]

# Environment
vampire-holy-point = СВЯТАЯ СИЛА ВОСПЛАМЕНЯЕТ ВАШУ КОЖУ!
vampire-startlight-burning = Звёздный свет обжигает вашу кожу!
vampire-startlight-burning-blood = Звёздный свет обжигает вас, и кровь стремительно покидает ваше тело!
vampire-cloak-broken-fire = Огонь сорвал с вас покров тьмы!
vampire-garlic-weakened = Чеснок разъедает вашу нечестивую плоть!
vampire-blood-sacrifice-insufficient-blood = Вам не хватает крови, чтобы использовать эту способность.
vampire-heal-dead = Вы не можете восстановиться, пока вы мертвы.

# Diablerie
vampire-diablerie-aura-visible = [color=purple]Это существо окутано тёмной пульсирующей аурой, которая пронизывает всё вокруг.[/color]
vampire-diablerie-eyes-glow-examined = [color=red]Глаза этого существа горят неестественным красным светом, и это не сулит ничего хорошего.[/color]
vampire-diablerie-no-class = Вы сможете поглотить другого вампира, только когда выберете класс.
vampire-diablerie-target-no-class = Ничего не происходит, потому что этот вампир ещё не обрёл силу, которую можно забрать.
vampire-diablerie-target-conscious = Сородич должен быть беспомощен, чтобы вы смогли его поглотить.
vampire-diablerie-draining = Вы высасываете тёмную сущность, которой владеет { $target }.
vampire-diablerie-target-draining = Всё ваше тело пронзает боль, потому что кто-то забирает часть вашей силы.
vampire-diablerie-dust = { CAPITALIZE($target) } рассыпается в пепел!
vampire-diablerie-level-one = Ваше восстановление стало сильнее, поэтому теперь оно залечивает и внутренние кровотечения. Другие вампиры начинают чувствовать в вас угрозу.
vampire-diablerie-level-two = Ваш взгляд стал сильнее, поэтому вспышка ослепляет всех вокруг, несмотря на защиту. Ваши глаза наливаются кроваво-красным светом, и вы всего в шаге от вершины могущества!
vampire-diablerie-level-three = Ваше тело стало сильнее, и вы достигли пика своего могущества. Теперь все смертные будут стремиться уничтожить вас!
vampire-diablerie-level-four = Ваша власть достигла апогея, поэтому ваш взгляд охватывает всех вокруг, а ваши удары наливаются свинцовой тяжестью.
vampire-ascended-announcement =
    Сканеры дальнего действия зафиксировали мощный всплеск блюспейс-энергии, который указывает на появление вампира особого класса.
    Этого вампира зовут { $name }, и его дальнейшее возвышение необходимо немедленно предотвратить.
vampire-initiation-failed = Это существо не подходит для таинства посвящения.

# Hemomancer
vampire-predator-senses-warning = Вы чуете запах крови, который доносится с { $direction }а.
vampire-predator-senses-nobody = Вокруг тихо, потому что поблизости не бьётся ни одно сердце.
vampire-predator-senses-puddle = Под вашими ногами собирается лужа крови, и это не сулит ничего хорошего.
vampire-blood-eruption-effect-message = Кровь вскипает под вашими ногами и сбивает вас с ног!
vampire-blood-true-power-started = Вы чувствуете, как в вас пробуждается сила обряда.
vampire-blood-true-power-affected = Вы чувствуете, как кровь покидает ваше тело.

# Umbrae
vampire-stealth-enabled = Вы укрылись покровом тьмы.
vampire-stealth-disabled = Вы вышли из покрова тьмы.
vampire-teleport-failed = Вы не можете туда переместиться.
vampire-soul-anchor-placed = Вы оставили здесь якорь своей души.

# Gargantua
vampire-legs-ensnared = Ваши ноги опутаны!
vampire-blood-swell-already = Ваша кровь уже бурлит.
vampire-blood-swell-end = Сила крови покидает вас.

# Dantalion
vampire-trall-count-update = Теперь вы можете держать в подчинении до { $count } рабов.
vampire-max-trall-reached = Вы не можете поработить больше слуг, потому что достигли предела.
vampire-enthall-failed = Эта цель не поддаётся порабощению.
vampire-enthall-already = Эта цель уже служит вам.
vampire-enthall-success = { CAPITALIZE($target) } теперь ваш раб.
vampire-enthrall-target-warning = Чужая воля проникает в ваш разум.
vampire-no-thrall = У вас нет рабов.
vampire-pacify-failed = Эту цель нельзя умиротворить.

# Variants
vampire-hypnotise-success = Жертва погрузилась в глубокий сон.
vampire-hypnotise-target = Вас непреодолимо клонит в сон.
vampire-hypnotise-failed = Эту цель нельзя загипнотизировать.

# Bestia
vampire-trophies-ui-title = Трофеи Бестии
vampire-trophies-ui-trophies = Трофеи
vampire-trophies-ui-passives = Пассивные бонусы
vampire-trophies-ui-abilities = Способности
vampire-trophies-ui-no-bonuses = Эта способность не усиливается трофеями.
vampire-trophies-ui-organ-count = { CAPITALIZE($organ) } { $count } из { $max }
vampire-trophies-ui-maxed = { $text } Этот трофей собран до предела.

vampire-bestia-heart = сердце
vampire-bestia-lungs = лёгкие
vampire-bestia-liver = печень
vampire-bestia-kidneys = почки
vampire-bestia-eyes = глаза
vampire-bestia-stomach = желудок
vampire-bestia-ears = уши

vampire-bestia-devour-conscious = Жертва должна быть беспомощна или мертва, чтобы вы смогли поглотить её орган.
vampire-bestia-devour-type-maxed = Вы уже собрали максимум трофеев этого вида.
vampire-bestia-devour-success = Вы поглотили эссенцию органа и получили новый трофей ({ $organ }).
vampire-bestia-devour-option = { CAPITALIZE($organ) } { $count } из { $max }
vampire-bestia-dissect-self = Вы не можете поглотить собственный орган.
vampire-bestia-dissect-out-of-range = Цель находится слишком далеко.
vampire-bestia-dissect-ssd = Вы не можете поглотить орган того, кто погружён в глубокий сон.
vampire-bestia-dissect-no-organs = У цели нет органов, которые можно поглотить.
vampire-bestia-dissect-no-blood = В крови цели нет органики, поэтому поглощать нечего.
vampire-bestia-dissect-victim-limit-reached = Вы уже забрали с этой жертвы столько трофеев, сколько возможно.
vampire-bestia-dissect-extract-fail = Вам не удалось поглотить орган.
vampire-bestia-anabiosis-polymorphed = Вы не можете впасть в анабиоз, пока находитесь в другой форме.
vampire-bestia-mark-too-far = Добыча находится слишком далеко.
vampire-bestia-lunge-no-targets = Рядом нет добычи, на которую можно броситься.

vampire-bestia-passive-physical-protection = Травмы, ожоги и электричество ранят вас на { $value }% слабее.
vampire-bestia-passive-oxy-protection = Удушье вредит вам на { $value }% слабее.
vampire-bestia-passive-stamina = Вы теряете выносливость на { $value }% медленнее.
vampire-bestia-passive-toxin-protection = Токсины вредят вам на { $value }% слабее.
vampire-bestia-passive-blood-cost-reduction = Способности стоят на { $value }% меньше крови.
vampire-bestia-passive-suck-rate = Каждый глоток крови занимает на { $value } секунды меньше.
vampire-bestia-passive-cellular-protection = Клеточный урон вредит вам на { $value }% слабее.
vampire-bestia-passive-blood-gain = Каждый укус приносит на { $value } крови больше.
vampire-bestia-passive-healing-efficiency = Лечение действует на вас на { $value }% сильнее.
vampire-bestia-passive-flash-protection =
    { $unlocked ->
        [yes] Вы защищены от вспышек.
       *[other] Защита от вспышек откроется, когда число трофеев глаз дойдёт до { $required }.
    }
vampire-bestia-passive-welding-protection =
    { $unlocked ->
        [yes] Вы защищены от яркого света сварки.
       *[other] Защита от света сварки откроется, когда число трофеев глаз дойдёт до { $required }.
    }
vampire-bestia-passive-xray-vision =
    { $unlocked ->
        [yes] Вы видите сквозь стены.
       *[other] Зрение сквозь стены откроется, когда число трофеев глаз дойдёт до { $required }.
    }
vampire-bestia-passive-bang-protection =
    { $unlocked ->
        [yes] Вы защищены от светошумовых гранат.
       *[other] Защита от светошумовых гранат откроется, когда число трофеев ушей дойдёт до { $required }.
    }







# Effects
reagent-effect-guidebook-vampire-blood-restore =
    { $chance ->
        [1] Восполняет
       *[other] восполняют
    } вампиру { $amount } единиц крови

# Commands
cmd-vampire_class-desc = Устанавливает класс вампира для указанной сущности.
cmd-vampire_class-help = Введите vampire_class <entity> <класс>, чтобы задать вампиру класс.
cmd-vampire_class-error-args = Команде нужны два аргумента, а именно сущность и класс.
cmd-vampire_class-error-target = Сущность не найдена или не является вампиром.
cmd-vampire_class-error-class = Такого класса вампира не существует.
cmd-vampire_class-success = Сущность { $entity } теперь вампир класса { $class }.
cmd-vampire_class-hint-target = <entity>
cmd-vampire_class-hint-class = <класс>
cmd-vampire_vitae-desc = Добавляет вампиру жизненную силу.
cmd-vampire_vitae-help = Введите vampire_vitae <entity> <количество>, чтобы добавить вампиру жизненную силу.
cmd-vampire_vitae-error-args = Команде нужны два аргумента, а именно сущность и количество.
cmd-vampire_vitae-error-amount = Количество должно быть положительным целым числом.
cmd-vampire_vitae-success = Сущность { $entity } получила { $amount } жизненной силы.
cmd-vampire_vitae-hint-amount = <количество>

language-ADTVampireCollectiveMind-name = Кровная связь
language-ADTVampireCollectiveMind-description = Это телепатическая связь вампира-Данталиона с его рабами, и слышат её только они сами.

vampire-form-revert-name = [color=purple]Вернуть облик[/color]
vampire-form-revert-desc = Вы покидаете эту форму и возвращаетесь в своё обычное тело.

vampire-bestia-bonus-infected-trophy-heart = Трофеи сердца умножают урон снаряда на { $value }.
vampire-bestia-bonus-infected-trophy-liver = Трофеи печени дают снаряду шанс { $value } отравить цель.
vampire-bestia-bonus-infected-trophy-eyes = Трофеи глаз продлевают полёт снаряда на { $value } секунды.
vampire-bestia-bonus-infected-trophy-stomach = Трофеи желудка расширяют радиус взрыва на { $value } тайла.
vampire-bestia-bonus-lunge-heart = Трофеи сердца продлевают оглушение до { $value } секунды.
vampire-bestia-bonus-lunge-lungs = Трофеи лёгких увеличивают дальность выпада до { $value } тайлов.
vampire-bestia-bonus-lunge-finale-lungs = Трофеи лёгких позволяют искать жертв в { $value } тайлах.
vampire-bestia-bonus-lunge-kidneys = Трофеи почек выпускают у каждой жертвы до { $value } крови.
vampire-bestia-bonus-lunge-stomach = Трофеи желудка расширяют радиус удара до { $value } тайла.
vampire-bestia-bonus-mark-prey-chance = Трофеи сердца дают метке шанс { $value } обжечь цель.
vampire-bestia-bonus-mark-prey-heart = Трофеи сердца усиливают ожог метки до { $value } урона.
vampire-bestia-bonus-mark-prey-eyes = Трофеи глаз увеличивают дальность метки до { $value } тайлов.
vampire-bestia-bonus-mark-prey-kidneys = Трофеи почек продлевают метку до { $value } секунд.
vampire-bestia-bonus-metamorphosis-bats-health = Трофеи сердца дают рою { $value } здоровья.
vampire-bestia-bonus-metamorphosis-bats-heart = Трофеи сердца дают рою { $value } дополнительного урона.
vampire-bestia-bonus-metamorphosis-bats-lungs = Трофеи лёгких умножают скорость роя на { $value }.
vampire-bestia-bonus-metamorphosis-bats-kidneys = Трофеи почек умножают самолечение роя на { $value }.
vampire-bestia-bonus-metamorphosis-bats-liver = Трофеи печени приносят вам { $value } крови за каждый укус роя.
vampire-bestia-bonus-metamorphosis-hound-health = Трофеи сердца дают гончей { $value } здоровья.
vampire-bestia-bonus-metamorphosis-hound-heart = Трофеи сердца дают гончей { $value } дополнительного урона.
vampire-bestia-bonus-metamorphosis-hound-lungs = Трофеи лёгких умножают скорость гончей на { $value }.
vampire-bestia-bonus-metamorphosis-hound-kidneys = Трофеи почек умножают самолечение гончей на { $value }.
vampire-bestia-bonus-metamorphosis-hound-liver = Трофеи печени приносят вам { $value } крови за каждый укус гончей.
vampire-bestia-bonus-summon-bats-health = Трофеи сердца дают каждой мыши { $value } здоровья.
vampire-bestia-bonus-summon-bats-heart = Трофеи сердца дают каждой мыши { $value } дополнительного урона.
vampire-bestia-bonus-summon-bats-lungs = Трофеи лёгких умножают скорость мышей на { $value }.
vampire-bestia-bonus-summon-bats-kidneys = Трофеи почек умножают самолечение мышей на { $value }.
vampire-bestia-bonus-summon-bats-liver = Трофеи печени приносят вам { $value } крови за каждый укус мыши.
vampire-bestia-bonus-shriek-range = Трофеи желудка расширяют радиус крика до { $value } тайла.
vampire-bestia-bonus-shriek-stun = Трофеи сердца продлевают оглушение от крика до { $value } секунды.
vampire-soul-anchor-placing = Вы начинаете устанавливать маяк.
vampire-soul-anchor-cancelled = Установка маяка прервана.
vampire-shadow-boxing-invalid = Эту цель нельзя атаковать.
vampire-bestia-devour-nothing-left = В этой жертве не осталось органов, которые вы могли бы поглотить.
vampire-glare-failed = Ваш взгляд не подействовал на эту цель.
