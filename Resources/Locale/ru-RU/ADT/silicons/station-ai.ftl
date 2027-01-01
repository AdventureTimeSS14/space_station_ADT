ent-ADTPlayerStationAiDebug = отладочное ядро ИИ
    .desc = Тестовое ядро с 999 CPU и 999 RAM. После вселения все проекты ИИ изучены.
    .suffix = DEBUG

# Loadout
sai-loadout-name-label = Имя ИИ:
sai-loadout-screen-label = Экран:
sai-loadout-lawset-label = Набор законов:
sai-loadout-save-button = Сохранить имя ИИ
station-ai-customization-window = Кастомизация ИИ
# Info window
sai-info-name-label = Имя ИИ: [color=white]{ $name }[/color]
sai-ui-menu-title = Интерфейс ИИ
sai-ui-robotics-button = Манифест киборгов
# Action
ent-ActionStationAiRadar = Интерфейс сканера массы
    .desc = Просмотр интерфейса сканера массы.
ent-ActionStationAiCrewMonitoring = Интерфейс мониторинга экипажа
    .desc = Просмотр интерфейса мониторинга экипажа.
ent-ActionStationAiStationRecords = Интерфейс станционного учёта
    .desc = Просмотр интерфейса станционного учёта.
ent-ActionStationAiCommunications = Интерфейс связи
    .desc = Просмотр интерфейса связи.
ent-ActionStationAiAtmosphericAlerts = Интерфейс атмосферной сигнализации
    .desc = Просмотр интерфейса атмосферной сигнализации.
ent-ActionStationAiInfo = Просмотреть информацию
    .desc = Просмотрите общую информацию о станции.
ent-ActionStationAiNanoChat = НаноМакс
    .desc = Открыть мессенджер НаноМакс.

station-ai-nanochat-window-title = НаноМакс


ai-eye-teleport-button = ➤
ai-eye-teleport-success = Око ИИ перемещено к { $name }
ai-eye-teleport-hover = Переместить око ИИ
ai-eye-teleport-no-sensors = Цель не на датчиках костюма
ai-eye-teleport-not-on-camera = Цель не видна камерам
ai-eye-teleport-cooldown = Око ИИ перезаряжается. Подождите немного

ent-ActionStationAiProjects = Проекты ИИ
    .desc = Проекты, программы и распределение ЦП общие для всех ИИ станции. Станция сохраняет их после уничтожения ИИ.

adt-ai-research-search = Название или номер
adt-ai-research-clear = Очистить поиск
adt-ai-research-program = Программа
adt-ai-research-ability = Способность
adt-ai-research-passive = Пассивный эффект
adt-ai-research-branch-core = Ядро ИИ
adt-ai-research-branch-general = Системы станции
adt-ai-research-branch-borg = Борги
adt-ai-research-cpu = ЦП { $cpu } ТГц занято { $used } %
adt-ai-research-memory = Память { $used } / { $ram } ТБ
adt-ai-research-cpu-science = РНД
adt-ai-research-cpu-cargo = Карго
adt-ai-research-cpu-ai = ИИ { $percent } %
adt-ai-research-cpu-limit = РНД + Карго до { $percent } %
adt-ai-research-allocation = Доля ЦП
adt-ai-research-apply = Применить
adt-ai-research-all = Весь остаток
adt-ai-research-pause = Пауза
adt-ai-research-priority = Приоритет
adt-ai-research-priority-help = При нехватке памяти первыми отключаются программы с приоритетом 1, последними с приоритетом 3. Запустите их снова вручную.
adt-ai-research-current = ЦП { $percent } %
adt-ai-research-locked = Закрыто
adt-ai-research-cost = { $cost } ТГц
adt-ai-research-running = Работает
adt-ai-research-stopped = Выключено
adt-ai-research-charges = Заряды { $count } / { $max }
adt-ai-research-researched = Изучено
adt-ai-research-ram-cost = { $ram } ТБ
adt-ai-research-shared-charge = Пополняйте общие заряды в проекте { adt-ai-project-charge-borg }.
adt-ai-research-progress = { $progress } / { $cost } ТГц·с
adt-ai-research-start = Запустить
adt-ai-research-stop = Остановить
adt-ai-research-insufficient = Не хватает памяти. Остановите другую программу или добавьте память в серверный шкаф.
adt-ai-research-insufficient-cpu = Не хватает свободной доли ЦП. Уменьшите долю РНД, Карго или проекта.
adt-ai-research-filter-all = Все
adt-ai-research-filter-available = Доступные
adt-ai-research-filter-active = Активные
adt-ai-research-filter-complete = Изученные
adt-ai-research-empty = Измените запрос или фильтр
adt-ai-research-link-parent = Требуется
adt-ai-research-link-child = Открывает
adt-ai-research-cabinets = Шкафы { $value }
adt-ai-research-faults = Неисправно { $value }
adt-ai-research-temperature = До { $value } °C
adt-ai-research-load = Нагрузка { $value } Вт
adt-ai-research-paused = Пауза

ent-ADTActionAiShock = Защитный разряд
    .desc = Ударьте током всех живых существ рядом с вашим ядром.
ent-ADTActionAiInduction = Индукционная зарядка
    .desc = Зарядите батарею видимого борга или ЛКП.
ent-ADTActionAiUnlockBorg = Разблокировать борга
    .desc = { adt-ai-project-unlock-description }
ent-ADTActionAiResetBorg = Сбросить модель борга
    .desc = Извлеките модули и разрешите подключённому боргу выбрать новую модель.

adt-ai-induction-failed = Проверьте запас зарядов и исследование для этой цели.
adt-ai-service-failed = Проверьте запас зарядов, состояние борга и связь с ИИ.
adt-ai-borg-unlocked = ИИ разблокировал ваше шасси.
adt-ai-borg-reset = ИИ сбросил модель. Выберите новую модель.
adt-ai-shock-failed = Разряд никого не задел.
adt-ai-shock-complete = Разряд поразил { $count } { $count ->
    [one] цель
    [few] цели
   *[other] целей
}.
adt-ai-induction-complete = Заряд передан ({ $target }).
adt-ai-unlock-complete = Блокировка снята ({ $target }).
adt-ai-reset-complete = Модель сброшена ({ $target }).
adt-ai-hud-damage = Общий урон { $value }
adt-ai-hud-temperature = Температура { $value } °C
adt-ai-hud-charge = Заряд батареи { $value } %
adt-ai-hud-blood = Кровь { $value } % · Кровотечение { $bleeding }
adt-ai-hud-injury = { $type } { $value }

adt-ai-terminal-subsystems = Подсистемы
adt-ai-terminal-collapse = Свернуть действия
adt-ai-terminal-expand = Развернуть действия
adt-ai-terminal-actions-loading = Загрузка действий
adt-ai-terminal-unavailable = Действие недоступно
adt-ai-terminal-select-target = { $action }: выберите цель
adt-ai-terminal-cooldown = { $seconds } с
adt-ai-terminal-notice-ready = { $action }: готово
adt-ai-terminal-notice-researched = Изучено: { $project }
adt-ai-terminal-notice-online = Связь со станцией восстановлена
adt-ai-terminal-notice-offline = Связь со станцией потеряна
adt-ai-terminal-research = Исследования
adt-ai-terminal-search = Найти действие
adt-ai-terminal-search-empty = Нет совпадений
adt-ai-terminal-cpu = ЦП / ТГц
adt-ai-terminal-memory = Память / ТБ
adt-ai-terminal-research-empty = Нет активных исследований
adt-ai-terminal-research-offline = Нет связи с ядром
adt-ai-terminal-open-projects = Проекты ИИ
adt-ai-terminal-alert-waiting = Ожидание уровня тревоги
adt-ai-terminal-faults = Сбои: { $count }
adt-ai-terminal-alert-level = Уровень тревоги: { $level }
adt-ai-terminal-research-stale = Нет телеметрии
adt-ai-terminal-research-paused = Приостановлено
adt-ai-terminal-research-eta = Осталось { $time }
adt-ai-terminal-research-allocation = Выделено ЦП: { $allocation } %
