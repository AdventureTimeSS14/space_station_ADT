## Команда: banmass

cmd-banmass-desc = Банит сразу нескольких игроков по никнейму или ID.
cmd-banmass-help = Использование: banmass "Причина" <время> name1 name2 name3.. Время - продолжительность в минутах, 0 для пермабана.

## Команда: kick_hide

cmd-kick_hide-desc = Тайно кикает пользователя разрывая соединение.
cmd-kick_hide-help = Использование: kick_hide <nickname>
cmd-kick_hide-player = Сессия игрока не найдена.
cmd-kick_hide-error-arg = Не указан аргумент для команды.

## Команда: echo_chat

cmd-echo_chat-desc = Заставляет указанного игрока или сущности постить ваше message сообщение, если сущность имеет такую возможность.
cmd-echo_chat-help = Использование: echo_chat <userName/uid(сущности)> <message> <speak/emote/whisper>
echo_chat-hint = <userName/uid>
echo_chat-why-help = Тип постинга чата
echo_chat-message-help = Ваше сообщение для постинга сущностью "Ваше сообщение"
echo_chat-speak-help = Использовать обычную разговорную речь
echo_chat-emote-help = Использовать чат эмоций
echo_chat-whisper-help = Использование чата шёпотом
echo_chat-whisper-error-args = Ошибка: неверное количество аргументов! Ожидается 3 аргумента: <Никнейм/Uid> <Текст> <Тип чата>

## Команда: admin_toggle

cmd-admin_toggle-desc = Вводит в деадмин или реадмин указанного пользователя.
cmd-admin_toggle-help = Использование: admin_toggle <userName> <readmin/deadmin>
cmd-admin_toggle-hint-duration = Значение
cmd-admin_toggle-readmin = Вернуть права админу.
cmd-admin_toggle-deadmin = Ввести в деадмин.
cmd-admin_toggle-error-args = Указанный пользователь не найден.
# Команда: export
cmd-export-only-yml = Указанный файл должен иметь расширение .yml
cmd-export-help = Экспортирует на ваш компьютер указанный .yml файл
# Команда: lslawset_get
cmd-lslawset_get-desc = Выводит список законов у сущности которая имеет SiliconLawProviderComponent.
cmd-lslawset_get-error-component = Сущность не имеет SiliconLawProviderComponent.
cmd-lslawset_get-help = Использование: lslawset_get <userName/Uid>
# Команда: setmind_swap
set-mind-swap-command-description = Меняет местами сознания указанных сущностей. Сущности должна иметь { $requiredComponent }.
set-mind-swap-command-help-text = Использование: { $command } <entityUid1> <entityUid2> [unvisit]
set-mind-swap-success-message = Сознания успешно поменялись между собой.
set-mind-swap-command-minds-not-found = Ошибка: сознания не найдены или сущности некорректны.
set-mind-swap-command-target-has-no-mind-message = У одной из указанных сущностей нет компонента MindContainerComponent.
# Команда: adjstationjob
cmd-adjstationjob-desc = Изменить манифест рабочих мест на станции.
cmd-adjstationjob-help = Использование: adjstationjob <station id> <job id> <amount>
# Команда: zoom_tweak
cmd-zoom_tweak-command-description = Указанному игроку или uid меняет компонент { $component } устанавливая значения zoom.
cmd-zoom_tweak-command-help-text = Использование: { $command } <Username/Uid> <int-Zoom>
cmd-zoom_tweak-command-error-content-eye = У указанной сущности отсутствует { $component }.
# Команда: massmsg
massmsg-command-description = Отправляет скрытое сообщение всем указанным игрокам
massmsg-command-help-text = Использование: { $command } <сообщение> <всплывающее сообщение> <user1 [user2 [user3]] | all | radius:<float>>
massmsg-player-unable = Не удалось найти игрока с таким никнеймом.
massmsg-command-hint = username/all/radius:<int>
massmsg-command-hint-one-args = message
massmsg-command-hint-second-args = popupMessage
# Команда: languageadd
cmd-languageadd-desc = Добавляет язык сущности.
cmd-languageadd-help = Использование: languageadd <entity uid> <язык|all> [уровень]
cmd-languageadd-success = Язык { $language } ({ $knowledge }) добавлен сущности { $entity }.
cmd-languageadd-all-success = Добавлено { $count } языков сущности { $entity } с уровнем { $knowledge }.
cmd-languageadd-invalid-language = Язык { $language } не найден.
cmd-languageadd-invalid-knowledge = Неверный уровень знания языка. Используйте: Understand, BadSpeak, Speak.
cmd-languageadd-no-language-component = У сущности нет компонента языка.
# Команда: languageslist
cmd-languageslist-desc = Показывает список языков, которые знает сущность.
cmd-languageslist-help = Использование: languageslist <entity uid>
cmd-languageslist-header = Языки сущности { $entity }:
cmd-languageslist-empty = Сущность не знает ни одного языка.
cmd-languageslist-no-language-component = У сущности { $entity } нет компонента языка.
cmd-languageslist-line = - { $proto } ({ $id }): { $knowledge }{ $current }
cmd-languageslist-current-suffix = [Текущий]
# Команда: languageremove
cmd-languageremove-desc = Удаляет язык у сущности.
cmd-languageremove-help = Использование: languageremove <entity uid> <язык|all>
cmd-languageremove-success = Язык { $language } удалён у сущности { $entity }.
cmd-languageremove-all-success = Удалено { $count } языков у сущности { $entity }.
cmd-languageremove-invalid-language = Язык { $language } не найден.
cmd-languageremove-no-language-component = У сущности { $entity } нет компонента языка.
cmd-languageremove-not-known = Сущность { $entity } не знает язык { $language }.
cmd-language-hint = Язык
cmd-knowledge-hint = Уровень

cmd-convertToDungeonRoom-desc = Превращает грид в комнату данжа для лаваленда
cmd-convertToDungeonRoom-help = Использование: convertToDungeonRoom <путь к .yml> [id комнаты] [теги...]. Файл не сохраняется на сервере.
cmd-adt-converttodungeonroom-server = Эту команду нельзя выполнить с консоли сервера, файл некому отдавать.
cmd-adt-converttodungeonroom-usage = Нужен путь к .yml с гридом или картой. Использование: convertToDungeonRoom <путь> [id комнаты] [теги...]
cmd-adt-converttodungeonroom-no-grid = Не удалось загрузить грид из { $path }. В файле должен быть ровно один грид.
cmd-adt-converttodungeonroom-empty = На гриде нет ни одного тайла, конвертировать нечего.
cmd-adt-converttodungeonroom-too-many-tiles = В комнате слишком много разных тайлов, не вмещает.
cmd-adt-converttodungeonroom-done = Комната { $room } собрана, выберите куда её сохранить.

cmd-dungeonRoomToMap-desc = Пересобирает комнату данжа в файл карты, чтобы её можно было помаппить
cmd-dungeonRoomToMap-help = Использование: dungeonRoomToMap <id комнаты> [путь к .yml]. Дальше открыть через mapping и вернуть обратно через convertToDungeonRoom.
cmd-adt-dungeonroomtomap-usage = Нужен id комнаты. Использование: dungeonRoomToMap <id комнаты> [путь к .yml]
cmd-adt-dungeonroomtomap-no-room = Комнаты { $room } не существует.
cmd-adt-dungeonroomtomap-save-failed = Не удалось записать карту в { $path }: { $reason }
cmd-adt-dungeonroomtomap-bad-size = У комнаты { $room } нулевой размер, разворачивать нечего.
cmd-adt-dungeonroomtomap-bad-tile = В легенде комнаты { $room } неизвестный тайл { $tile }.
cmd-adt-dungeonroomtomap-empty = В комнате { $room } нет ни одного тайла.
cmd-adt-dungeonroomtomap-done = Комната { $room } размером { $size } развёрнута в { $path }. Теперь: mapping <номер карты> { $path }
cmd-adt-dungeonroomtomap-hint-room = id комнаты
cmd-linkbodies-desc = Связывает сущности, давая каждой действия для мгновенного перемещения в остальные.
cmd-linkbodies-help = Использование: linkbodies <entity uid> <entity uid> [entity uid...]
cmd-linkbodies-hint = <entity uid...>
cmd-linkbodies-same = Нужно указать хотя бы две разные сущности.
cmd-linkbodies-success = Связано сущностей: { $count }.
cmd-unlinkbodies-desc = Отвязывает сущности от всех связанных с ними тел.
cmd-unlinkbodies-help = Использование: unlinkbodies <entity uid> [entity uid...]

cmd-organs-desc = Показывает органы сущности: категорию, тип, урон и стадию. Использование: organs <uid>
cmd-organs-none = У сущности нет органов.
cmd-organs-hint-entity = <uid>
cmd-organdamage-desc = Задаёт урон органам сущности. Использование: organdamage <uid> <категория|all> <урон>
cmd-organdamage-hint-category = <категория|all>
cmd-organdamage-result = Изменено органов: { $count }.
cmd-surgeryskill-desc = Выдаёт или снимает навык хирургии. Использование: surgeryskill <uid> [true|false]
cmd-surgeryskill-given = { $entity } получает навык хирургии.
cmd-surgeryskill-removed = { $entity } теряет навык хирургии.
cmd-surgerystate-desc = Показывает текущую операцию пациента: граф, узел и доступные переходы. Использование: surgerystate <uid>
cmd-surgerystate-none = У пациента нет активной операции.
cmd-surgerygraph-desc = Ставит пациенту граф операции (и узел) без инструментов или сбрасывает операцию. Использование: surgerygraph <uid> <граф|none> [узел]
cmd-surgerygraph-hint = <граф|none>
cmd-surgerygraph-invalid = Неизвестный граф или узел.
cmd-surgerygraph-done = Операция обновлена.
cmd-surgerydo-desc = Мгновенно выполняет переход текущего узла операции, без инструментов, шансов и провалов. Использование: surgerydo <uid> <переход>
cmd-surgerydo-failed = Переход не найден или его условия не выполнены.
cmd-surgerydo-done = Переход выполнен.

cmd-fracture-desc = Ломает кость сущности. Использование: fracture <uid> <категория> <тип перелома>
cmd-fracture-hint-category = <категория>
cmd-fracture-hint-type = <тип перелома>
cmd-fracture-unknown-type = Неизвестный тип перелома.
cmd-fracture-failed = Не удалось сломать кость: нет такой конечности, она не ломается или уже сломана сильнее.
cmd-fracture-done = Кость сломана.
cmd-mendbones-desc = Сращивает все переломы и снимает шины. Использование: mendbones <uid>
cmd-mendbones-done = Все кости срощены.
cmd-embedshrapnel-desc = Вгоняет осколки в конечность. Использование: embedshrapnel <uid> <категория> [количество]
cmd-embedshrapnel-hint-count = [количество]
cmd-embedshrapnel-done = Застряло осколков: { $count }.
cmd-organdamage-hint-damage = <урон>
cmd-organ-not-found = У сущности нет органа этой категории.
cmd-organ-hint-category = <категория>
cmd-organremove-desc = Извлекает орган или конечность из тела. Использование: organremove <uid> <категория> [удалить: true|false]
cmd-organremove-hint-delete = [удалить]
cmd-organremove-failed = Не удалось извлечь орган.
cmd-organremove-done = Извлечено: { $organ }.
cmd-organremove-deleted = Извлечено и удалено: { $organ }.
cmd-organinsert-desc = Вставляет орган или конечность в тело: прототип или uid существующего органа. Использование: organinsert <uid> <прототип|uid органа> [категория родителя]
cmd-organinsert-hint-organ = <прототип органа>
cmd-organinsert-hint-parent = [категория родителя]
cmd-organinsert-unknown = Это не орган.
cmd-organinsert-occupied = Место занято: сначала извлеките орган этой категории.
cmd-organinsert-failed = Не удалось вставить орган (нет родительской конечности?).
cmd-organinsert-done = Вставлено: { $organ }.
cmd-organreplace-desc = Заменяет орган или конечность той же категории новой из прототипа, старая удаляется. Использование: organreplace <uid> <прототип>
cmd-surgeryskill-hint = [true|false]
cmd-surgerygraph-hint-node = [узел]
cmd-surgerydo-hint = <переход>

shell-invalid-metabolism-type = Неверный способ применения

# Команда: hallucinate
hallucinate-command-description = Применяет определённые галлюцинации к сущности
hallucinate-command-help-text = Использование: { $command } <uid> <способ применения> <время> <паки галлюцинаций>
hallucinate-command-success = Применён пак галлюцинаций { $added } к сущности { $target }.

# Команда: add-as-hallucination
add-as-hallucination-command-description = Добавляет указанной сущности другую сущность как галлюцинацию.
add-as-hallucination-command-help-text = Использование: { $command } <uid цели> <uid галлюцинации>
add-as-hallucination-command-success = Сущность { $added } теперь является галлюцинацией сущности { $target }.

# Команда: stopglobalsounds
stop-global-sounds-command-description = Останавливает все глобальные звуки для выбранного игрока или для каждого подключённого игрока, если не выбран конкретный.
stop-global-sounds-command-help = stopglobalsounds <длительность затихания> [user 1] ... [user n]
