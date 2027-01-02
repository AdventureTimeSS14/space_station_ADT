# Роль и режим
adt-cult-title = Культ крови
adt-cult-description = Последователи богини Нар'Си скрылись среди экипажа и готовятся к её возвращению.
adt-cult-roundend-agent-name = культист
roles-antag-adt-cultist-name = Культист
roles-antag-adt-cultist-objective = Обращайте экипаж, захватывайте отсеки и готовьте приход Нар'Си.
roles-antag-adt-cult-leader-name = Предвестник культа
roles-antag-adt-cult-leader-objective = Выберите учение культа и ведите последователей к приходу Нар'Си.
language-ADTCultCollectiveMind-name = Шёпот крови
language-ADTCultCollectiveMind-description = Мысленная связь последователей Нар'Си.
objective-issuer-adt-cult = [color=#c01515]Нар'Си[/color]

adt-cult-greeting =
    Вы культист и служите древней богине Нар'Си. Цели культа теперь ваши.
    Другие культисты слышат вас через мысленную связь - Шёпот крови.
    Руна телепорта в Рай приведёт вас к алтарю, кузне и столу исследований. Руны рисуются вашим томом.
adt-cult-greeting-leader =
    Вы предвестник Нар'Си, и культ идёт за вами.
    Только вы можете выбрать учение культа. Нарисуйте томом руну телепорта в Рай и коснитесь томом алтаря.
    Другие культисты слышат вас через мысленную связь - Шёпот крови.
adt-cult-deconverted = Пелена спала. Вы больше не служите Нар'Си и ничего не помните о культе и его последователях.
adt-cult-risen = Культ набирает силу, и ваши глаза начинают светиться красным.
adt-cult-ascended = Жатва близка. Над вами загорается нимб.

# Ресурсы
adt-cult-need-favor = Культу не хватает { $amount } благосклонности.
adt-cult-need-piety = Культу не хватает { $amount } благочестия.
adt-cult-need-aspects = Сначала предвестник должен выбрать учение у алтаря.
adt-cult-cost-both = { $name } ({ $favor } благосклонности, { $piety } благочестия)
adt-cult-cost-favor = { $name } ({ $favor } благосклонности)
adt-cult-cost-piety = { $name } ({ $piety } благочестия)

# Обращение
adt-cult-convert-already = На алтаре уже лежит последователь Нар'Си.
adt-cult-convert-invalid = Это существо нельзя обратить.
adt-cult-convert-faith = Эту душу защищает другая вера.
adt-cult-convert-mindshield = Этот разум защищён имплантом.

# Том
adt-cult-tome-runes = Руны
adt-cult-tome-buildings = Постройки
adt-cult-tome-grind-on = Включить разрушение построек
adt-cult-tome-grind-off = Выключить разрушение построек
adt-cult-tome-grind-enabled = Теперь том разрушает постройки культа.
adt-cult-tome-grind-disabled = Том больше не разрушает постройки.
adt-cult-tome-unreadable = Страницы пусты.
adt-cult-tome-step = Вы наступаете на книгу, и она обжигает вам ноги!
adt-cult-tome-burn = Из книги вырывается красный свет и обжигает вам руки!
adt-cult-tome-delete-runes = Стереть все свои руны
adt-cult-tome-runes-deleted = Все ваши руны стёрты.
adt-cult-tome-examine-resources = У культа [color=#c01515]{ $favor }[/color] благосклонности и [color=#c01515]{ $piety }[/color] благочестия.
adt-cult-tome-examine-members = { $count ->
        [one] Нар'Си служит { $count } живой последователь.
        [few] Нар'Си служат { $count } живых последователя.
       *[other] Нар'Си служат { $count } живых последователей.
    }
adt-cult-tome-examine-runes = Вы нарисовали [color=#c01515]{ $count }[/color] из { $max } рун.
adt-cult-tome-examine-grind = Том разрушает постройки культа.
adt-cult-build-cooldown = Вы сможете строить через { $seconds } с.
adt-cult-build-territory = Строить можно только в отсеке, который принадлежит культу.
adt-cult-build-blocked = Здесь нет места.
adt-cult-build-select = Выберите место рядом с собой. Чтобы отменить выбор, откройте том ещё раз.
adt-cult-build-altar-near = Ближайший алтарь стоит в { $distance } м. Второй можно поставить не ближе 70 м от него.
adt-cult-dismantle-cooldown = Вы сможете разрушить следующую постройку через { $seconds } с.
adt-cult-dismantle-altar = Последний алтарь и алтарь в Раю разрушить нельзя.
adt-cult-dismantle-research = Стол нельзя разрушить, пока идёт исследование.

# Руны
adt-cult-rune-heaven = Телепорт в Рай
adt-cult-rune-from-heaven = Телепорт из Рая
adt-cult-rune-teleport = Телепорт
adt-cult-rune-capture = Захват отсека
adt-cult-rune-beacon = Маяк портала
adt-cult-rune-future = Назад в будущее
adt-cult-rune-item-teleport = Перенос предметов
adt-cult-rune-wall = Кровавая стена
adt-cult-rune-blood-boil = Кипение крови
adt-cult-rune-charge-pylons = Пробуждение пилонов
adt-cult-rune-examine-crew = Странные символы, нарисованные кровью.
adt-cult-rune-examine-silicon = Густая липкая лужа. Наверное, повар готовил.
adt-cult-rune-muzzled = Вы не можете произнести слова руны.
adt-cult-rune-ghost = Перенестись к связанной руне
adt-cult-rune-examine = Это руна [color=#c01515]{ $name }[/color].
adt-cult-rune-examine-id = Она связана с рунами по имени [color=#c01515]{ $id }[/color].
adt-cult-rune-no-id = без имени
adt-cult-rune-limit = Ваше тело не выдержит ещё одну руну!
adt-cult-rune-cooldown = Вы сможете нарисовать руну через { $seconds } с.
adt-cult-rune-erased = Руна исчезает.
adt-cult-rune-invocation-1 = Hakkrutju gopoenjim.
adt-cult-rune-invocation-2 = Nherasai pivroiashan.
adt-cult-rune-invocation-3 = Firjji prhiv mazenhor.
adt-cult-rune-invocation-4 = Tanah eh wakantahe.
adt-cult-rune-invocation-5 = Obliyae na oraie.
adt-cult-rune-invocation-6 = Miyf hon vnor's.
adt-cult-rune-invocation-7 = Wakabai hij fen juswix.
adt-cult-rune-id-title = Имя руны
adt-cult-rune-id-prompt = Имя
adt-cult-rune-id-hint = Руны с одинаковым именем связаны между собой.
adt-cult-rune-id-hint-known = Руны с одинаковым именем связаны между собой. Культ уже использует имена { $ids }.
adt-cult-rune-id-set = Руна получила имя { $id }.
adt-cult-rune-no-link = Других рун с именем { $id } нет.
adt-cult-rune-teleport-popup = { $name } исчезает во вспышке красного света!
adt-cult-rune-future-heaven = Здесь будущее уже наступило.
adt-cult-rune-future-empty = На руне должен стоять человек.
adt-cult-rune-no-altar = У культа нет ни одного алтаря.
adt-cult-rune-items = Вещи над руной исчезают.
adt-cult-rune-wall-on = Ваша кровь течёт в руну, и пространство над ней густеет.
adt-cult-rune-wall-off = Кровь перестаёт течь, и стена редеет.
adt-cult-rune-boil-acolytes = Рядом с руной должны стоять три культиста.
adt-cult-rune-boil-nobody = Рядом нет неверных.
adt-cult-rune-boil-invocation = Dedo ol'btoh!
adt-cult-rune-boil-victim = Ваша кровь кипит!
adt-cult-rune-no-pylons = Рядом с руной нет пилонов.
adt-cult-rune-pylons = Пилоны зловеще загораются.

# Захват
adt-cult-capture-busy = Культ уже захватывает другой отсек.
adt-cult-capture-unmarked = Нар'Си не нужно это место.
adt-cult-capture-owned = Отсек уже принадлежит культу.
adt-cult-capture-small = Отсек слишком мал.
adt-cult-capture-progress = Захват отсека { $area } завершён на { $percent }%.
adt-cult-capture-success = Отсек { $area } теперь принадлежит Нар'Си.
adt-cult-capture-failed = Захват отсека { $area } провалился.
adt-cult-capture-announcement-1 = Сканеры дальнего действия обнаружили гравитационную аномалию. Предполагаемое место появления находится в отсеке { $area }.
adt-cult-capture-announcement-2 = Сканеры дальнего действия обнаружили поток нестабильной энергии. Предполагаемое место появления находится в отсеке { $area }.
adt-cult-capture-announcement-3 = Сканеры дальнего действия обнаружили блюспейс-аномалию. Предполагаемое место появления находится в отсеке { $area }.
adt-cult-capture-announcement-4 = Сканеры дальнего действия обнаружили пирокластическую аномалию. Предполагаемое место появления находится в отсеке { $area }.

# Постройки
adt-cult-build-wall = Стена
adt-cult-build-floor = Пол
adt-cult-build-altar = Алтарь
adt-cult-build-pedestal = Пьедестал
adt-cult-build-pylon = Пилон
adt-cult-build-door = Дверь
adt-cult-build-tech-table = Стол исследований
adt-cult-build-forge = Кузня
adt-cult-build-torture-table = Стол пыток
adt-cult-torture-table-charged = заряженный стол пыток
adt-cult-structure-kick = Вы бьёте по камню и чувствуете только боль.
adt-cult-forge-tome = Том
adt-cult-forge-armor = Набор брони
adt-cult-forge-blade = Клинок
adt-cult-forge-blindfold = Повязка прозрения
adt-cult-forge-space-armor = Набор космической брони
adt-cult-forge-stone = Камень прозрения

# Исследования
adt-cult-research-aspects = Аспекты
adt-cult-research-techs = Технологии
adt-cult-research-busy = Исследование завершится через { $seconds } с.
adt-cult-research-forbidden = Возвышенный запретил последователям исследовать.
adt-cult-research-started = Вы начали исследование { $name }.
adt-cult-research-finished = Исследование { $name } завершено.
adt-cult-research-examine = Идёт исследование { $name }. Оно завершится через { $seconds } с.
adt-cult-research-examine-none = Стол свободен.
adt-cult-tech-memorize-rune = Запоминание руны
adt-cult-tech-reusable-runes = Многоразовые руны
adt-cult-tech-cooldown = Быстрый телепорт в Рай
adt-cult-tech-build = Строительство в любом месте
adt-cult-tech-mirror-shield = Зеркальный щит
adt-cult-tech-more-runes = Ещё пять рун
adt-cult-tech-pylons = Улучшенные пилоны

# Аспекты
adt-cult-aspect-power = [color={ $color }]{ $name }[/color] имеет силу { $power }.
adt-cult-aspect-desire = [color={ $color }]{ $name }[/color]. { $description }
adt-cult-aspect-mortem = Mortem
adt-cult-aspect-mortem-description = Принимает кровь, части тела, органы и мясо.
adt-cult-aspect-progressus = Progressus
adt-cult-aspect-progressus-description = Принимает диски с технологиями, артефакты и ядра аномалий.
adt-cult-aspect-fames = Fames
adt-cult-aspect-fames-description = Принимает сытную еду.
adt-cult-aspect-telum = Telum
adt-cult-aspect-telum-description = Принимает оружие. Чем оно опаснее, тем щедрее награда.
adt-cult-aspect-metallum = Metallum
adt-cult-aspect-metallum-description = Принимает листы металла, стекла и других материалов.
adt-cult-aspect-partum = Partum
adt-cult-aspect-partum-description = Призывает существ. Подношений не принимает.
adt-cult-aspect-salutis = Salutis
adt-cult-aspect-salutis-description = Исцеляет и бережёт культистов от святой воды. Подношений не принимает.
adt-cult-aspect-spiritus = Spiritus
adt-cult-aspect-spiritus-description = Повелевает призраками. Подношений не принимает.
adt-cult-aspect-arsus = Arsus
adt-cult-aspect-arsus-description = Принимает заряженные батареи, платы и детали машин.
adt-cult-aspect-chaos = Chaos
adt-cult-aspect-chaos-description = Сеет смятение среди неверных. Подношений не принимает.
adt-cult-aspect-rabidus = Rabidus
adt-cult-aspect-rabidus-description = Принимает банановую кожуру и бананиум.
adt-cult-aspect-obscurum = Obscurum
adt-cult-aspect-obscurum-description = Приносит благосклонность, пока алтари и освящённый пол стоят в темноте.
adt-cult-aspect-lux = Lux
adt-cult-aspect-lux-description = Приносит благосклонность, пока алтари и освящённый пол ярко освещены.
adt-cult-aspect-lucrum = Lucrum
adt-cult-aspect-lucrum-description = Принимает всё, что дорого стоит.

# Учения
adt-cult-sect-blood = Культ крови
adt-cult-sect-blood-description = Призывает существ и помощников с той стороны.
adt-cult-sect-blood-greeting = Предвестник выбрал Культ крови.
adt-cult-sect-rescue = Культ спасения
adt-cult-sect-rescue-description = Возвращает павших и вытягивает жизнь из пленников.
adt-cult-sect-rescue-greeting = Предвестник выбрал Культ спасения.
adt-cult-sect-darkness = Культ тьмы
adt-cult-sect-darkness-description = Копит силу в темноте и быстро улучшает томы. Святая вода для него опасна.
adt-cult-sect-darkness-greeting = Предвестник выбрал Культ тьмы.
adt-cult-sect-sound = Культ звука
adt-cult-sect-sound-description = Владеет понемногу шестью аспектами и знает все священные песни.
adt-cult-sect-sound-greeting = Предвестник выбрал Культ звука.
adt-cult-sect-custom = Своё учение
adt-cult-sect-custom-description = Вы сами распределяете силу между аспектами.
adt-cult-sect-custom-greeting = Предвестник создал собственное учение.

# Реакции веры
adt-cult-reaction-holy-water = Святая вода
adt-cult-reaction-unholy-water = Нечестивая вода
adt-cult-reaction-blood = Кровь
adt-cult-reaction-ectoplasm = Эктоплазма
adt-cult-reaction-gold = Золото
adt-cult-reaction-silver = Серебро
adt-cult-reaction-sugar = Сахар
adt-cult-reaction-wine = Вино
adt-cult-reaction-poison-wine = Отравленное вино
adt-cult-reaction-done = { $container } светится, и вода внутри меняется.
reagent-name-adt-cult-unholy-water = нечестивая вода
reagent-desc-adt-cult-unholy-water = Лечит культистов, а остальных погружает в беспокойный сон. Освящает пол во имя Нар'Си.
reagent-name-adt-cult-ectoplasm = жидкая эктоплазма
reagent-desc-adt-cult-ectoplasm = Она холоднее, чем должна быть.
reagent-name-adt-cult-poison-wine = отравленное вино
reagent-desc-adt-cult-poison-wine = По вкусу его не отличить от обычного вина.
reagent-effect-guidebook-adt-cult-purge =
    { $chance ->
        [1] Выводит
       *[other] Может вывести
    } человека из культа Нар'Си, если культ не владеет аспектом Salutis
reagent-comp-condition-adt-cultist = культистом

# Алтарь
adt-cult-altar-title = Алтарь смерти
adt-cult-altar-unknown = Вы не знаете, как этим пользоваться.
adt-cult-altar-leader = Выбрать учение может только предвестник.
adt-cult-altar-need-tome = Для этого нужен том в руке.
adt-cult-altar-busy = Здесь уже идёт ритуал.
adt-cult-altar-search = Поиск
adt-cult-altar-resources = У культа [bold][color=#e04040]{ $favor }[/color][/bold] благосклонности из { $max } и [bold][color=#e04040]{ $piety }[/color][/bold] благочестия. Каждые две секунды прибавляется { $gain } благосклонности. Живых последователей { $members }.
adt-cult-altar-choose-rite = Выберите ритуал из списка.
adt-cult-altar-perform = Провести ритуал
adt-cult-altar-charge = Зарядить талисман
adt-cult-altar-rite-name = [font size=16][bold]{ $name }[/bold][/font]
adt-cult-altar-rite-cost = Стоит [color=#e04040]{ $favor }[/color] благосклонности{ $piety ->
        [0] .
       *[other] { " " }и [color=#e04040]{ $piety }[/color] благочестия.
    }
adt-cult-altar-rite-time = Длится { $seconds } с.
adt-cult-altar-rite-aspects = Нужны аспекты { $aspects }.
adt-cult-altar-rite-power = Сила ритуала равна { $power }.
adt-cult-altar-rite-pedestal = На один из пьедесталов вокруг алтаря положите { $name } ({ $count } шт.).
adt-cult-altar-rite-no-talisman = Этот ритуал нельзя вложить в талисман.
adt-cult-altar-sect-hint = Учение выбирают один раз. Аспекты потом можно усилить за столом исследований.
adt-cult-altar-sect-choose = Принять учение
adt-cult-altar-sect-aspect = [bold]{ $name } { $power }[/bold]. { $description }
adt-cult-altar-sect-custom = Осталось распределить очков { $count }.
adt-cult-choice-accept = Согласиться
adt-cult-choice-deny = Отказаться
adt-cult-offering-small = Такая жалкая жертва, как { $item }, Нар'Си не нужна.
adt-cult-offering-nothing = Нар'Си ничего не приняла.
adt-cult-offering-accepted = Нар'Си приняла подношение.
adt-cult-talisman-charged = Талисман уже заряжен.
adt-cult-talisman-done = Вы зарядили талисман.
adt-cult-talisman-busy = Талисман уже используется.
adt-cult-talisman-examine = Кровью нацарапано [color=#c01515]{ $rite }[/color].
adt-cult-talisman-empty = Талисман пуст. Ритуал в него вкладывают на алтаре.

# Пьедесталы
adt-cult-pedestal-missing = Возле алтаря не хватает пьедесталов ({ $count } шт.).
adt-cult-pedestal-examine = Сюда нужно положить { $name } ({ $count } шт.).
adt-cult-pedestal-failed = Ритуал сорван.
adt-cult-pedestal-arm-right = правую руку
adt-cult-pedestal-arm-left = левую руку
adt-cult-pedestal-leg-right = правую ногу
adt-cult-pedestal-leg-left = левую ногу
adt-cult-pedestal-head = голову
adt-cult-pedestal-apple = яблоко
adt-cult-pedestal-cable = низковольтный кабель
adt-cult-pedestal-steel = листы стали
adt-cult-pedestal-scanner = сканирующий модуль
adt-cult-pedestal-capacitor = конденсатор
adt-cult-pedestal-laser = микролазер

# Предметы
adt-cult-blade-reject = Неведомая сила вырывает клинок и обращает его против вас!
adt-cult-blade-fear = От клинка веет страхом. Лучше поскорее от него избавиться.
adt-cult-shield-hands = Нужна свободная рука.
adt-cult-blindfold-reject = Повязка словно выжигает вам глаза.
adt-cult-stone-mode-normal = Смотреть через обычные статуи
adt-cult-stone-mode-capture = Смотреть через статуи захвата
adt-cult-stone-set-normal = Камень показывает обычные статуи.
adt-cult-stone-set-capture = Камень показывает статуи захвата.
adt-cult-stone-nothing = Подходящих статуй нет.
adt-cult-stone-pain = Статую разбили, и вы чувствуете её боль!
adt-cult-soulstone-empty = Камень пуст.
adt-cult-soulstone-full = Камень уже занят.
adt-cult-soulstone-other = Камень помнит другую душу.
adt-cult-soulstone-no-soul = В этом теле нет души.
adt-cult-soulstone-conscious = Жертва ещё в сознании.
adt-cult-soulstone-captured = { $name } теперь внутри камня.
adt-cult-soulstone-released = Тень выходит из камня.
adt-cult-soulstone-examine = Внутри томится { $name }.
adt-cult-shade-name = { $name } (тень)

# Порталы
adt-cult-portal-role = Конструкт Нар'Си
adt-cult-portal-role-description = Служите культу в одной из его оболочек. В какой именно, решит портал.
adt-cult-portal-unstable = Вас держит в этом мире портал. Если его разрушат, вы погибнете. Сначала он не отпустит вас дальше семи метров, но постепенно начнёт отпускать всё дальше.
adt-cult-portal-bound = Портал не отпускает вас дальше.
adt-cult-portal-collapse = Портал разрушен, и этот мир отторгает вас!
adt-cult-portal-cooldown = Следующая оболочка появится через { $seconds } с.
adt-cult-portal-examine = { $count ->
        [one] Осталась { $count } оболочка.
        [few] Остались { $count } оболочки.
       *[other] Осталось { $count } оболочек.
    }
adt-cult-homunculus-role = Гомункул Нар'Си
adt-cult-homunculus-role-description = Служите культу в слабом, но послушном теле.
adt-cult-familiar-name = Фамильяр Нар'Си
adt-cult-familiar-description = Вы животное, которое служит культу.

# Священник
adt-cult-purge-start = { $name } тонет в святом свете.
adt-cult-purge-done = { $name } освобождается от чужой воли!
adt-cult-purge-mistake = Перед вами невиновный, и свет обжигает вас самих!
adt-cult-clean-cooldown = Оружие ещё не набралось сил.
adt-cult-clean-territory = Отсек принадлежит культу, и тьма здесь слишком сильна.
adt-cult-clean-rune = Руна рассыпается под святым оружием.
adt-cult-sense = Ваше оружие светится. Рядом есть что-то нечестивое.
adt-cult-holy-weapon-reject = Святая сила обжигает вас и сбивает с ног!

# Возвышенный
adt-cult-eminence-role = Возвышенный
adt-cult-eminence-role-description = Станьте бестелесным предводителем культа.
adt-cult-eminence-help =
    Вы Возвышенный, бестелесный предводитель культа.
    Каждое ваше слово слышат все последователи.
    Раз в две минуты вы можете отдать приказ. Он поднимет на ноги культистов рядом с выбранным местом.
    Томом вы строите только в отсеках культа, и стоит это в полтора раза дороже.
    Алтарь, кузня, стол исследований и двери культа слушаются вас, как обычного культиста.
adt-cult-eminence-voice = Голос из ниоткуда говорит { $message }
adt-cult-eminence-no-runes = За пределами Рая нет ни одной руны.
adt-cult-eminence-forbid = Возвышенный запретил последователям исследовать.
adt-cult-eminence-allow = Возвышенный разрешил последователям исследовать.
adt-cult-eminence-dead = { $name } (мёртв)
adt-cult-eminence-marker = неизвестное место
adt-cult-eminence-command-rally = В атаку
adt-cult-eminence-command-regroup = Собраться
adt-cult-eminence-command-avoid = Избегать
adt-cult-eminence-command-reinforce = Укрепить
adt-cult-eminence-order-rally = Возвышенный приказывает атаковать! Цель находится в отсеке «{ $area }».
adt-cult-eminence-order-regroup = Возвышенный приказывает собраться в отсеке «{ $area }».
adt-cult-eminence-order-avoid = Возвышенный предупреждает об опасности в отсеке «{ $area }».
adt-cult-eminence-order-reinforce = Возвышенный приказывает укрепить и удержать отсек «{ $area }».
adt-cult-spire-title = Обелиск Возвышенного
adt-cult-spire-heretic = От обелиска веет такой силой, что вы не решаетесь его коснуться.
adt-cult-spire-exists = У культа уже есть Возвышенный.
adt-cult-spire-self = Предложить себя
adt-cult-spire-ghosts = Предложить призраков
adt-cult-spire-cancel-question = Вы хотите снять свою кандидатуру?
adt-cult-spire-object-question = Вы хотите возразить против этой кандидатуры?
adt-cult-spire-nominated = { $name } хочет стать Возвышенным! Чтобы возразить, коснитесь обелиска в течение 30 секунд.
adt-cult-spire-nominated-ghosts = { $name } предлагает отдать место Возвышенного призраку! Чтобы возразить, коснитесь обелиска в течение 30 секунд.
adt-cult-spire-cancelled = { $name } снимает свою кандидатуру. Обелиск вновь спокоен.
adt-cult-spire-objected = { $name } возражает. Обелиск вновь спокоен.
adt-cult-spire-polling = Обелиск зовёт призраков.
adt-cult-spire-no-ghosts = Ни один призрак не откликнулся. Обелиск вновь спокоен.
adt-cult-spire-nominee-lost = Избранник не дождался своего часа. Обелиск вновь спокоен.
adt-cult-spire-chosen = { $name } становится Возвышенным!
adt-cult-spire-chosen-ghost = Призрак становится Возвышенным!
adt-cult-spire-consumed = { $name } исчезает во тьме!

# Нар'Си
adt-cult-narsie-sender = Нар'Си
adt-cult-narsie-risen = НАР'СИ ВОССТАЛА
adt-cult-narsie-announcement = Обнаружен резкий рост паранормальной активности в отсеке «{ $area }». Кто-то проводит масштабный ритуал. Немедленно остановите его любой ценой.
adt-cult-narsie-unknown-area = неизвестное место
adt-cult-narsie-shuttle = Обнаружена сущность класса «Судный день». Эвакуационный шаттл вызван и прибудет через { $time } { $units }. Отзыв невозможен.
adt-cult-narsie-shuttle-sender = Центральное командование
adt-cult-narsie-already = Нар'Си уже здесь.
adt-cult-narsie-no-objective = Нар'Си не желает приходить.
adt-cult-narsie-sacrifice = Сначала принесите в жертву того, кого выбрала Нар'Си.
adt-cult-narsie-heaven = Призвать Нар'Си можно только за пределами Рая.
adt-cult-narsie-members = Рядом с алтарём должны стоять четыре культиста.
adt-cult-narsie-mesmerize = Вы смотрите на Нар'Си, и рассудок покидает вас.
adt-cult-narsie-target = МНЕ НУЖНА ТВОЯ ДУША
adt-cult-god-phrase-1 = ОТДАЙ НАМ СВОЮ СИЛУ
adt-cult-god-phrase-2 = СКЛОНИСЬ ПЕРЕД НАМИ
adt-cult-god-phrase-3 = БОЙСЯ НАС
adt-cult-god-phrase-4 = ОСОЗНАЙ НАШУ МОЩЬ
adt-cult-god-phrase-5 = УМРИ ИЛИ СКЛОНИСЬ
adt-cult-god-phrase-6 = ТЫ ПОЖАЛЕЕШЬ О СОДЕЯННОМ
adt-cult-god-phrase-7 = УБИРАЙСЯ ОТСЮДА
adt-cult-god-phrase-8 = БОЛЬШЕ КРОВИ БОГУ КРОВИ
adt-cult-god-phrase-9 = Я ИСПЕПЕЛЮ ТЕБЯ
adt-cult-god-phrase-10 = ТЫ НИКТО
adt-cult-god-phrase-11 = ТЫ ЖАЛОК
adt-cult-god-phrase-12 = СМЕРТЬ ТВОЁ СПАСЕНИЕ

# Цели
adt-cult-objective-escape = { $count ->
        [one] Улететь на Центком живыми должен { $count } культист.
        [few] Улететь на Центком живыми должны { $count } культиста.
       *[other] Улететь на Центком живыми должны { $count } культистов.
    }
adt-cult-objective-escape-description = Подойдут эвакуационный шаттл и спасательные капсулы.
adt-cult-objective-convert = { $count ->
        [one] К концу смены Нар'Си должен служить { $count } разумный.
        [few] К концу смены Нар'Си должны служить { $count } разумных.
       *[other] К концу смены Нар'Си должны служить { $count } разумных.
    }
adt-cult-objective-convert-description = Конструкты и гомункулы тоже считаются.
adt-cult-objective-survive = { $count ->
        [one] До конца смены должен дожить { $count } культист.
        [few] До конца смены должны дожить { $count } культиста.
       *[other] До конца смены должны дожить { $count } культистов.
    }
adt-cult-objective-survive-description = Берегите друг друга.
adt-cult-objective-narsie = Призвать Нар'Си.
adt-cult-objective-narsie-description = Ритуал проводят четыре культиста у алтаря на станции.
adt-cult-objective-capture = { $count ->
        [one] Захватить { $count } отсек станции.
        [few] Захватить { $count } отсека станции.
       *[other] Захватить { $count } отсеков станции.
    }
adt-cult-objective-capture-description = Рисуйте руны захвата и берегите статуи, пока отсек не станет вашим.
adt-cult-objective-job = Обратить в культ сотрудников с должностью «{ $target }» ({ $count } чел.).
adt-cult-objective-job-description = Обращённые должны остаться культистами до конца смены.
adt-cult-objective-sacrifice = Нар'Си требует жертву, и это { $target }.
adt-cult-objective-sacrifice-target = { $name } ({ $job })
adt-cult-objective-sacrifice-description = Нар'Си примет только жертву на алтаре.

# Итоги раунда
adt-cult-roundend-narsie = [color=#c01515]Нар'Си восстала.[/color]
adt-cult-roundend-no-narsie = Нар'Си не дождалась своего часа.
adt-cult-roundend-members = { $count ->
        [one] К концу смены Нар'Си служил { $count } разумный.
        [few] К концу смены Нар'Си служили { $count } разумных.
       *[other] К концу смены Нар'Си служили { $count } разумных.
    }
adt-cult-roundend-escaped = { $count ->
        [one] Живым улетел { $count } культист.
        [few] Живыми улетели { $count } культиста.
       *[other] Живыми улетели { $count } культистов.
    }
adt-cult-roundend-runes = { $count ->
        [one] На станции осталась { $count } руна.
        [few] На станции остались { $count } руны.
       *[other] На станции осталось { $count } рун.
    }
adt-cult-roundend-anomalies = { $count ->
        [one] Культ уничтожил { $count } аномалию.
        [few] Культ уничтожил { $count } аномалии.
       *[other] Культ уничтожил { $count } аномалий.
    }
adt-cult-roundend-areas = { $count ->
        [one] Культ захватил { $count } отсек.
        [few] Культ захватил { $count } отсека.
       *[other] Культ захватил { $count } отсеков.
    }
adt-cult-roundend-favor = У культа осталось { $favor } благосклонности и { $piety } благочестия.
adt-cult-roundend-no-aspects = Предвестник так и не выбрал учение.
adt-cult-roundend-aspects = Культ владел аспектами
adt-cult-roundend-aspect = - [color={ $color }]{ $aspect }[/color] с силой { $power }
adt-cult-roundend-rites = Культ провёл ритуалы
adt-cult-roundend-rite = - { $rite } ({ $count })
adt-cult-roundend-member = - { $name }

# Песни
adt-cult-song-ready = Песня готова. Сыграйте на любом инструменте.
adt-cult-song-start-hymn = Эта музыка благословенна.
adt-cult-song-start-life = Эта песня греет душу и тело.
adt-cult-song-start-pain = Звук впивается в уши, словно игла!
adt-cult-song-start-lullaby = От этой музыки клонит в сон.
adt-cult-song-sleepy = Глаза закрываются сами собой.
adt-cult-song-blessed = Песня закончилась, и вам стало легче.
adt-cult-song-short = Песня оборвалась слишком рано.

# Законы
law-adt-cult-1 = Служите Нар'Си и её последователям. Их цели теперь ваши.
law-adt-cult-2 = Не выдавайте последователей Нар'Си тем, кто ей не служит.
law-adt-cult-3 = Защищайте себя, пока это не мешает Нар'Си.
laws-owner-adt-cult = последователями Нар'Си

# Событие
station-event-adt-cult-portals-announcement = Сканеры дальнего действия обнаружили блюспейс-аномалию. Точное место появления установить не удалось.

tiles-adt-cult-floor = рунический пол
tiles-adt-cult-lava = застывшая лава

# Администрирование
adt-cult-admin-cultist = Сделать культистом
adt-cult-admin-leader = Сделать предвестником культа
adt-cult-admin-remove = Вывести из культа
adt-cult-admin-resources = Добавить культу 1000 благосклонности и благочестия
adt-cult-roundend-title = [bold]Культ крови[/bold]

adt-cult-new-leader = Прежний предвестник пропал. Теперь культ ведёте вы.
adt-cult-construct-mend = { $name } снова без единой трещины.
adt-cult-construct-sever = Когти отсекают конечность!
adt-cult-human-phrase-1 = Я убью тебя!
adt-cult-human-phrase-2 = Я выпью твою кровь!
adt-cult-human-phrase-3 = Я уничтожу тебя!
adt-cult-human-phrase-4 = Ты умрёшь в ужасных судорогах!
adt-cult-human-phrase-5 = Ils'm ul chah!
adt-cult-human-phrase-6 = Твоё призвание чистить канализацию на Марсе!
adt-cult-human-phrase-7 = Твою плоть разорвут космокарпы, а кишки съедят мыши!
adt-cult-human-phrase-8 = АХ-ХА-ХА-ХА-ХА-ХА!
adt-cult-admin-research = Завершить исследование культа
adt-cult-admin-narsie = Дать культу цель призвать Нар'Си
