adt-pandemic-title = ПанД.Е.М.И.К 220
adt-pandemic-beaker-slot = Ёмкость
adt-pandemic-no-sample = Образец не загружен
adt-pandemic-dna = ДНК образца: { $dna }
adt-pandemic-unknown = Неизвестно
adt-pandemic-busy = Репликатор занят, подождите.

adt-pandemic-error-no-beaker = Ёмкость отсутствует!
adt-pandemic-error-empty = Ёмкость пуста!
adt-pandemic-error-no-blood = В ёмкости отсутствует образец крови!

adt-pandemic-clear-button = Слить
adt-pandemic-eject-button = Извлечь

adt-pandemic-diseases-header = Обнаруженные болезни
adt-pandemic-antibodies-header = Антитела
adt-pandemic-no-diseases = Болезни не обнаружены.
adt-pandemic-no-antibodies = Антитела не обнаружены.

adt-pandemic-agent = Возбудитель: { $agent }
adt-pandemic-route = Путь передачи: { $route }
adt-pandemic-cure = Лекарство: { $cure }
adt-pandemic-antibodies = Антитела: { $value }
adt-pandemic-present = присутствуют
adt-pandemic-absent = отсутствуют
adt-pandemic-symptoms = Симптомы:

adt-pandemic-create-culture = Создать культуру
adt-pandemic-create-vaccine = Создать вакцину
adt-pandemic-print-form = Печать формы
adt-pandemic-rename = Переименовать
adt-pandemic-add-symptom = Добавить симптом
adt-pandemic-remove-symptom = Убрать
adt-pandemic-choose-symptom = Выберите симптом, который нужно добавить:

adt-pandemic-rename-title = Название вируса
adt-pandemic-rename-prompt = Введите новое название вируса

adt-pandemic-culture-label = культура «{ $name }»
adt-pandemic-vaccine-label = вакцина «{ $name }»

adt-pandemic-form-header = ВЫПУСК ВИРУСА
adt-pandemic-form-name = Название вируса: { $name }
adt-pandemic-form-symptoms = Симптомы: { $symptoms }
adt-pandemic-form-route = Путь передачи: { $route }
adt-pandemic-form-cure = Лекарство от вируса: { $cure }
adt-pandemic-form-none = отсутствуют
adt-pandemic-form-responsibility = Вирусолог несёт ответственность за любые биологические угрозы, возникшие вследствие выпуска вируса.
adt-pandemic-form-label = выпуск вируса «{ $name }»
adt-pandemic-symptom-stats = Уровень: { $level } | Скрытность: { $stealth } | Устойчивость: { $resistance } | Скорость стадий: { $stageSpeed } | Заразность: { $transmittable } | Тяжесть: { $severity }
adt-disease-viewer-verb = Сканировать кровь

adt-pandemic-scan = Сканировать
adt-pandemic-scan-done = Состав открыт
adt-pandemic-scan-studied = Кровь уже изучена
adt-pandemic-scan-no-blood = Для сканирования нужно { $amount } ед. крови ещё не изученного заражённого.
adt-pandemic-scan-found = Найден компонент сыворотки { $name }.

adt-pandemic-serum-composition = Состав сыворотки, открыто { $known } из { $limit }
adt-pandemic-serum-recipe =
    { CAPITALIZE($name) }, первые { $count } { $count ->
        [one] компонент
        [few] компонента
       *[other] компонентов
    } по { $amount } ед. и { $blood } ед. заражённой крови
adt-pandemic-serum-create = Создать
adt-pandemic-serum-disperse = Распылить сыворотку ({ $amount } из { $required } ед.)
adt-pandemic-dispersal-started = ПанД.Е.М.И.К готовится выпустить облако сыворотки.
adt-pandemic-dispersal-announcement = Начата подготовка к распылению сыворотки рядом с локацией { $location }. Распыление начнётся через { $seconds } секунд.
adt-pandemic-release-felt = Сыворотка проникает в вашу кровь.
