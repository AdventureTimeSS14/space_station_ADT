device-pda-slot-component-slot-name-cartridge = Картридж
default-program-name = Программа
notekeeper-program-name = Заметки
nano-task-program-name = НаноДела
news-read-program-name = Новости станции
crew-manifest-program-name = Манифест экипажа
crew-manifest-cartridge-loading = Загрузка...
crew-manifest-station-count = { $station } · { $count } чел.
crew-manifest-section-count = { $count }
net-probe-program-name = Зонд сетей
net-probe-scan = Просканирован { $device }!
net-probe-label-name = Название
net-probe-label-address = Адрес
net-probe-label-frequency = Частота
net-probe-label-network = Сеть
log-probe-program-name = Зонд логов
log-probe-scan = Загружены логи устройства { $device }!
log-probe-label-time = Время
log-probe-label-accessor = Использовано:
log-probe-label-number = #
log-probe-print-button = Распечатать логи
log-probe-scanned-source = Источник
log-probe-printout-device = Сканированное устройство: { $name }
log-probe-printout-header = Последние логи:
log-probe-printout-entry = #{ $number } / { $time } / { $accessor }
astro-nav-program-name = АстроНав
med-tek-program-name = МедТек

# NanoTask cartridge

nano-task-ui-heading-high-priority-tasks =
    { $amount ->
        [zero] Нет задач высокого приоритета
        [one] 1 задача высокого приоритета
        [few] { $amount } задачи высокого приоритета
       *[other] { $amount } задач высокого приоритета
    }
nano-task-ui-heading-medium-priority-tasks =
    { $amount ->
        [zero] Нет задач среднего приоритета
        [one] 1 задача среднего приоритета
        [few] { $amount } задачи среднего приоритета
       *[other] { $amount } задач среднего приоритета
    }
nano-task-ui-heading-low-priority-tasks =
    { $amount ->
        [zero] Нет задач низкого приоритета
        [one] 1 задача низкого приоритета
        [few] { $amount } задачи низкого приоритета
       *[other] { $amount } задач низкого приоритета
    }
nano-task-ui-done = Готово
nano-task-ui-revert-done = Отмена
nano-task-ui-priority-low = Низкий
nano-task-ui-priority-medium = Средний
nano-task-ui-priority-high = Высокий
nano-task-ui-cancel = Отмена
nano-task-ui-print = Распечатать
nano-task-ui-delete = Удалить
nano-task-ui-save = Сохранить
nano-task-ui-new-task = Новая задача
nano-task-ui-description-label = Описание:
nano-task-ui-description-placeholder = Взять что-то важное
nano-task-ui-requester-label = Заявитель:
nano-task-ui-requester-placeholder = Джон Нанотрейзен
nano-task-ui-item-title = Редактировать задачу
nano-task-printed-description = [bold]Описание:[/bold] { $description }
nano-task-printed-requester = [bold]Заявитель:[/bold] { $requester }
nano-task-printed-high-priority = [bold]Приоритет[/bold]: [color=red]Высокий[/color]
nano-task-printed-medium-priority = [bold]Приоритет[/bold]: Средний
nano-task-printed-low-priority = [bold]Приоритет[/bold]: Низкий
# Wanted list cartridge
wanted-list-program-name = Список разыскиваемых
wanted-list-label-no-records = Всё спокойно, ковбой.
wanted-list-search-placeholder = Поиск по имени и статусу
wanted-list-age-label = [color={$label}]Возраст:[/color] [color={$value}]{ $age }[/color]
wanted-list-job-label = [color={$label}]Должность:[/color]
wanted-list-job-name = [color={$value}]{ $job }[/color]
wanted-list-species-label = [color={$label}]Вид:[/color] [color={$value}]{ $species }[/color]
wanted-list-gender-label = [color={$label}]Гендер:[/color] [color={$value}]{ $gender }[/color]
wanted-list-fingerprint-label = [color={$label}]Отпечатки:[/color] [color={$value}]{ $fingerprint }[/color]
wanted-list-dna-label = [color={$label}]ДНК:[/color] [color={$value}]{ $dna }[/color]
wanted-list-reason-label = [color={$label}]Причина:[/color] [color={$value}]{ $reason }[/color]
wanted-list-unknown-reason-label = неизвестная причина
wanted-list-initiator-label = [color={$label}]Инициатор:[/color] [color={$value}]{ $initiator }[/color]
wanted-list-unknown-initiator-label = неизвестный инициатор
wanted-list-status-label = [color={$label}]статус:[/color] { $status ->
        [suspected] [color=yellow]подозревается[/color]
        [wanted] [color=red]разыскивается[/color]
        [detained] [color=#b18644]под арестом[/color]
        [paroled] [color=green]освобождён по УДО[/color]
        [discharged] [color=green]освобождён[/color]
        [hostile] [color=darkred]враждебен[/color]
        [eliminated] [color=gray]ликвидирован[/color]
       *[other] нет
    }
wanted-list-history-label = История
wanted-list-history-table-time-col = Время
wanted-list-history-table-reason-col = Преступление
wanted-list-history-table-initiator-col = Инициатор
crew-manifest-cartridge-loading-failed = Не удалось загрузить манифест экипажа!
