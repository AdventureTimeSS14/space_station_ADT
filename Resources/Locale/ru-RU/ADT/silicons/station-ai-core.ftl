adt-ai-project-camera = Ускорение камер
adt-ai-project-camera-description = Сокращает паузу между переходами ока ИИ на { $CameraCooldownReductionPercent } %.
adt-ai-project-medical = Диагностика
adt-ai-project-medical-description = В меню осмотра выберите { health-examinable-verb-text } для существ или { adt-ai-project-medical } для техники. Показывает урон, температуру и заряд батареи.
adt-ai-project-examine = Подробный осмотр
adt-ai-project-examine-description = При осмотре здоровья показывает урон по типам, запас крови и силу кровотечения.
adt-ai-project-compression = Сжатие памяти
adt-ai-project-compression-description = Добавляет { $ram } ТБ памяти за { $cpu } % ЦП.
adt-ai-project-memory-computing = Вычисления в памяти
adt-ai-project-memory-computing-description = Занимает { $ram } ТБ памяти и повышает частоту ЦП на { $cpu } %.
adt-ai-project-memory-computing-upgrade = Быстрый доступ к памяти
adt-ai-project-memory-computing-upgrade-description = Программа { adt-ai-project-memory-computing } занимает на { $ComputingSaving } ТБ меньше. Прибавка к частоте ЦП растёт на { $ComputingGainPercent } п.
adt-ai-research-stop-compression = Сначала остановите { adt-ai-project-compression }.
adt-ai-research-stop-computing = Сначала остановите { adt-ai-project-memory-computing }.
adt-ai-project-firewall = Защита от выгрузки
adt-ai-project-firewall-description = Выгрузка ИИ на карту занимает вдвое больше времени.
adt-ai-project-broadcast-cooldown = Перезарядка трансляции
adt-ai-project-broadcast-cooldown-description = Сокращает перезарядку экстренной трансляции голопадов на { $HolopadBroadcastCooldownReductionPercent } %.
adt-ai-project-intercom = Интерком
adt-ai-project-intercom-description = Выберите интерком, чтобы слышать речь в радиусе { $Intercom } м. Ответьте через канал { adt-ai-intercom-channel }.
adt-ai-project-intercom-range = Анализ речи
adt-ai-project-intercom-range-description = Увеличивает радиус приёма на { $IntercomRange } м.
adt-ai-project-scan-blackouts = Проверка питания
adt-ai-project-scan-blackouts-description = Показывает обесточенные устройства, нагрузку ЛКП, минимальный заряд батарей и число кабелей в радиусе { $ScanBlackouts } м.
adt-ai-project-compression-gain = Плотное сжатие
adt-ai-project-compression-gain-description = Сжатие даёт ещё { $CompressionGain } ТБ памяти и требует на { $CompressionSaving } п. меньше ЦП.
adt-ai-project-broadcast-duration = Защита трансляции
adt-ai-project-broadcast-duration-description = Продлевает защиту управления трансляцией на { $BroadcastDuration } с. Показывает число подключённых голопадов.

ent-ADTActionAiIntercom = Подключиться к интеркому
    .desc = Выберите интерком с питанием в поле зрения камер. Выберите его повторно, чтобы отключиться.
ent-ADTActionAiPowerScan = Проверить питание
    .desc = Выберите объект в поле зрения камер, чтобы проверить питание рядом с ним.

adt-ai-telemetry-unavailable = Камеры не видят цель на этой локации.
adt-ai-intercom-started = Связь с интеркомом установлена.
adt-ai-intercom-stopped = Связь с интеркомом прервана.
adt-ai-intercom-failed = Выберите исправный интерком с питанием в поле зрения камер.
adt-ai-intercom-lost = Связь с интеркомом потеряна.
adt-ai-intercom-channel = Интерком ИИ
adt-ai-intercom-bearing = { $speaker } ΔX { $x }, ΔY { $y }

adt-ai-scan-blackouts = Без питания { $count }
adt-ai-scan-no-batteries = Батарей нет
adt-ai-scan-battery = Батарей { $count }, минимальный заряд { $value } %
adt-ai-scan-load = ЛКП подают { $supplied } Вт из { $load } Вт
adt-ai-scan-voltages = Кабели ВН { $hv }, СН { $mv }, НН { $lv }
adt-ai-project-motiontracking = Контроль перемещения
adt-ai-project-motiontracking-description = Отслеживает до { $MotionTrackingLimit } целей одновременно. Сообщает, когда цель попадает в поле зрения камер или покидает его.
ent-ADTActionAiMotionTracking = { adt-ai-project-motiontracking }
    .desc = Выберите цель, чтобы начать или прекратить наблюдение за её перемещением.

adt-ai-project-threatrecognition = Распознавание оружия
adt-ai-project-threatrecognition-description = Выделяет носителей оружия в руках, на спине, поясе и креплении костюма.

adt-ai-project-coreoverdrive = Форсирование ядра
adt-ai-project-coreoverdrive-description = На { $OverdriveDuration } с повышает частоту ЦП на { $OverdriveCpuBoostPercent } %. Серверные шкафы выделяют больше тепла.
ent-ADTActionAiCoreOverdrive = { adt-ai-project-coreoverdrive }
    .desc = Временно повышает частоту ЦП. Серверные шкафы выделяют больше тепла.

adt-ai-project-computebank = Накопитель вычислений
adt-ai-project-computebank-description = Сохраняет до { $capacity } ТГц свободных вычислений для исследований и подзарядки способностей.
ent-ADTActionAiComputeBank = { adt-ai-project-computebank }
    .desc = Направьте резерв вычислений на исследование или подзарядку способности.

adt-ai-project-lawhistory = Журнал законов
adt-ai-project-lawhistory-description = Хранит до { $LawHistoryLimit } последних изменений законов.
ent-ADTActionAiLawHistory = { adt-ai-project-lawhistory }
    .desc = Открывает журнал изменений законов.

adt-ai-project-cameraspeech = Динамик камеры
adt-ai-project-cameraspeech-description = Позволяет отправить сообщение через выбранную камеру.
ent-ADTActionAiCameraSpeech = { adt-ai-project-cameraspeech }
    .desc = { adt-ai-project-cameraspeech-description }

adt-ai-project-dormancy = Аварийная консервация
adt-ai-project-dormancy-description = Останавливает программы и вычисления. Возвращает обзор к ядру и снижает расход резервной батареи до { $DormantIdleLoadPercent } % от обычного. Повторное применение пробуждает ИИ.
ent-ADTActionAiDormancy = { adt-ai-project-dormancy }
    .desc = Останавливает программы и вычисления, чтобы сэкономить заряд резервной батареи. Повторное применение пробуждает ИИ.

adt-ai-project-backupcore = Резервное ядро
adt-ai-project-backupcore-description = При отказе или уничтожении ядра переносит ИИ в свободное исправное ядро с питанием на той же станции.
