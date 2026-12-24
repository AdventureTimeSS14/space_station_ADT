# Федеральный следственный изолятор № 654 (ФСИ № 654) — локализация

# --- Режим и отделы ---
fsi654-preset-title = ФСИ № 654 (Тюремный ивент)
fsi654-preset-description = Закрытый федеральный следственный изолятор № 654 (Сектор Омаха, ADT-1649). Администрация БКМ и спецконтингент.

fsi654-department-admin-name = ФСИ № 654 — Администрация и БКМ
fsi654-department-admin-description = Федеральный надзор, следствие и охрана изолятора № 654.

fsi654-department-prisoners-name = ФСИ № 654 — Спецконтингент
fsi654-department-prisoners-description = Заключённые и подпольные группировки федерального изолятора № 654.

# --- Кому подчиняются ---
fsi654-supervisors-tsf = Бюро Колониальных Маршалов и руководству Транс-Солнечной Федерации
fsi654-supervisors-warden = начальнику тюрьмы и его заместителю
fsi654-supervisors-guard = старшим надзирателям, заместителю и начальнику тюрьмы
fsi654-supervisors-prisoner = надзирателям, следователям и администрации ФСИ № 654

# --- Должности ---
fsi654-job-warden-chief-name = Начальник тюрьмы
fsi654-job-warden-chief-desc = Руководитель Федерального следственного изолятора № 654.

fsi654-job-deputy-chief-name = Зам. нач. тюрьмы
fsi654-job-deputy-chief-desc = Заместитель начальника изолятора № 654.

fsi654-job-investigator-name = Следователь БКМ
fsi654-job-investigator-desc = Маршал-следователь ФСИ № 654. Ведёт допросы и дела по УК ТСФ.

fsi654-job-senior-guard-name = Старший надзиратель
fsi654-job-senior-guard-desc = Старший офицер надзора и конвоя ФСИ № 654.

fsi654-job-guard-name = Конвоир ФСИ
fsi654-job-guard-desc = Конвоир и патрульный федерального изолятора № 654.

fsi654-job-engineer-name = Инженер ФСИ
fsi654-job-engineer-desc = Поддерживает питание, шлюзы и периметр изолятора № 654.

fsi654-job-medic-name = Медик ФСИ
fsi654-job-medic-desc = Медицинский сотрудник санчасти изолятора № 654.

fsi654-job-chef-name = Повар ФСИ
fsi654-job-chef-desc = Отвечает за питание персонала и спецконтингента.

fsi654-job-prisoner-name = Заключённый
fsi654-job-prisoner-desc = Осуждённый, доставленный в ФСИ № 654 по ордеру БКМ.

fsi654-job-elysium-name = Элизиумец «Чистая Кровь»
fsi654-job-elysium-desc = Политический заключённый из радикальной ячейки Элизиума.

fsi654-job-elysium-leader-name = Глава Элизиумцев «Чистая Кровь»
fsi654-job-elysium-leader-desc = Лидер политической ячейки Элизиума в ФСИ № 654. Имеет тату-машинку для вербовки.

fsi654-job-syndicate-name = Член Синдиката
fsi654-job-syndicate-desc = Профессиональный диверсант, отбывающий срок в ФСИ № 654.

fsi654-job-syndicate-leader-name = Глава Синдиката
fsi654-job-syndicate-leader-desc = Лидер тюремной ячейки Синдиката в ФСИ № 654. Имеет тату-машинку для вербовки.

fsi654-job-logists-name = Картель «Логисты»
fsi654-job-logists-desc = Контрабандист и подпольный делец картеля «Логисты».

fsi654-job-logists-leader-name = Глава картеля «Логисты»
fsi654-job-logists-leader-desc = Лидер контрабандистского картеля «Логисты» в ФСИ № 654. Имеет тату-машинку для вербовки.

# --- Терминал приговоров (C#) ---
fsi654-verdict-empty-db = База статей терминала пуста.
fsi654-verdict-already-issued = На вас уже вынесен приговор.
fsi654-verdict-printed = Распечатан приговор №{$caseNum}.
fsi654-verdict-paper-name = приговор БКМ ({$caseNum}) — {$charName}
fsi654-verdict-paper-desc = Официальный приговор Трибунала ТСФ по делу №{$caseNum}.
fsi654-verdict-header = [head=2]ПРИГОВОР ВЕРХОВНОГО ТРИБУНАЛА ТСФ[/head]
fsi654-verdict-case = [bold]Дело №{$caseNum} · Бюро Колониальных Маршалов[/bold]
fsi654-verdict-convict = [bold]Осуждённый:[/bold] {$charName}
fsi654-verdict-article = [bold]Статья обвинения:[/bold] {$article}
fsi654-verdict-punishment = [bold]Мера наказания:[/bold] {$punishment}
fsi654-verdict-sign = [bold]Подпись / Печать БКМ:[/bold] ___________________
fsi654-verdict-stamp-name = БЮРО КОЛОНИАЛЬНЫХ МАРШАЛОВ · ТСФ

# --- Тату-машинки (C#) ---
fsi654-whitelist-denied = Роль «{$job}» доступна только по вайтлисту ФСИ № 654 (ваш ckey не найден в списке).
fsi654-tattoo-default-desc = На предплечье видна свежая тюремная татуировка.
fsi654-tattoo-default-briefing = Вы теперь состоите в тюремной группировке. Держитесь своих.
fsi654-tattoo-not-in-gang = Вы не состоите в «{$gang}».
fsi654-tattoo-bad-state = Цель не в том состоянии для нанесения татуировки.
fsi654-tattoo-already-has = У цели уже есть татуировка ({$gang}).
fsi654-tattoo-no-charges = В тату-машинке закончились чернила.
fsi654-tattoo-start-user = Вы начинаете набивать татуировку «{$gang}»...
fsi654-tattoo-start-target = Вам начинают набивать тюремную татуировку...
fsi654-tattoo-done-user = Татуировка «{$gang}» нанесена. Осталось зарядов: {$charges}.
fsi654-tattoo-done-target = Татуировка завершена. Теперь вы в «{$gang}».

# --- Админ-команды ---
fsi654-cmd-wl-desc = Управление вайтлистом ролей ФСИ № 654 (снять/вернуть ВЛ с любой роли).
fsi654-cmd-wl-help = fsi654_wl <list | unlock <jobId> | lock <jobId> | unlockall | lockall>
fsi654-cmd-wl-header = Статус ВЛ ролей ФСИ № 654:
fsi654-cmd-wl-status-locked = LOCKED (только ВЛ)
fsi654-cmd-wl-status-open = OPEN (для всех)
fsi654-cmd-wl-unlocked-all = ВЛ снят со всех ролей ФСИ № 654.
fsi654-cmd-wl-locked-all = ВЛ включён обратно на все 10 ролей ФСИ № 654.
fsi654-cmd-wl-missing-job = Укажите ID роли. Пример: fsi654_wl {$action} FSI654SeniorGuardJob
fsi654-cmd-wl-unknown-job = Неизвестная WL-роль: {$job}. Используйте fsi654_wl list.
fsi654-cmd-wl-locked = ВЛ включён для роли {$job}.
fsi654-cmd-wl-unlocked = ВЛ снят с роли {$job} — теперь доступна всем.
fsi654-cmd-wl-hint-action = действие
fsi654-cmd-wl-hint-job = ID роли

fsi654-cmd-verdict-desc = Сбросить выданный приговор на всех терминалах БКМ (чтобы игрок мог распечатать заново).
fsi654-cmd-verdict-help = fsi654_verdict_reset <all | ckey>
fsi654-cmd-verdict-reset-all = Сброшены все выданные приговоры на {$terminals} терминал(ах).
fsi654-cmd-verdict-not-found = Игрок с ckey '{$target}' не найден онлайн.
fsi654-cmd-verdict-reset-user = Сброшен приговор для {$player}: удалено из {$removed}/{$terminals} терминал(ов).
fsi654-cmd-verdict-hint = all или ckey игрока онлайн

# --- Сущности: форма (RMC14) ---
ent-ClothingUniformFSI654PrisonerMedSec = роба заключённого общего режима (ФСИ № 654)
    .desc = Оранжевый тюремный комбинезон федерального следственного изолятора № 654.
ent-ClothingUniformFSI654PrisonerMaxSec = роба спецконтингента особого режима (ФСИ № 654)
    .desc = Тюремный комбинезон особого режима с усиленной маркировкой для фигурантов тяжких статей.
ent-ClothingShoesFSI654PrisonerOrange = тюремные кеды (ФСИ № 654)
    .desc = Простые оранжевые кеды, выдаваемые заключённым на этапе.
ent-ClothingUniformFSI654Engineer = комбинезон инженера (ФСИ № 654)
    .desc = Полевой комбинезон технического специалиста колониальной службы (RMC).
ent-ClothingUniformFSI654MedicScrubs = медицинский костюм (ФСИ № 654)
    .desc = Синий медицинский костюм санчасти изолятора № 654 (RMC).
ent-ClothingUniformFSI654Chef = форма повара (ФСИ № 654)
    .desc = Повседневная форма работника пищеблока ФСИ № 654 (RMC).
ent-ClothingOuterCoatFSI654Chef = китель повара (ФСИ № 654)
    .desc = Белый двубортный китель повара столовой изолятора № 654 (RMC).

# --- Сущности: тату-машинки и терминал ---
ent-FSI654TattooGunElysium = тату-машинка («Чистая Кровь»)
    .desc = Самодельная тюремная машинка с синими чернилами. Наносит знак Элизиумцев «Чистая Кровь» и принимает заключённого в ячейку.
ent-FSI654TattooGunSyndicate = тату-машинка (Синдикат)
    .desc = Подпольная тату-машинка с тёмно-алыми чернилами. Ставит клеймо ячейки Синдиката в ФСИ № 654.
ent-FSI654TattooGunLogists = тату-машинка (Картель «Логисты»)
    .desc = Кустарная тату-машинка с охристыми чернилами. Ставит торговую печать картеля «Логисты».
ent-CMBVerdictTerminal = терминал приговоров БКМ
    .desc = Федеральный терминал Бюро Колониальных Маршалов. Выдаёт по одному официальному приговору на каждого заключённого.

# --- Сущности: маркеры спавна ---
ent-SpawnPointFSI654WardenChief = спавн начальника тюрьмы (ФСИ № 654)
ent-SpawnPointFSI654DeputyChief = спавн зам. нач. тюрьмы (ФСИ № 654)
ent-SpawnPointFSI654Investigator = спавн следователя БКМ (ФСИ № 654)
ent-SpawnPointFSI654SeniorGuard = спавн старшего надзирателя (ФСИ № 654)
ent-SpawnPointFSI654Guard = спавн конвоира (ФСИ № 654)
ent-SpawnPointFSI654Engineer = спавн инженера (ФСИ № 654)
ent-SpawnPointFSI654Medic = спавн медика (ФСИ № 654)
ent-SpawnPointFSI654Chef = спавн повара (ФСИ № 654)
ent-SpawnPointFSI654Prisoner = спавн заключённого (ФСИ № 654)
ent-SpawnPointFSI654Elysium = спавн Элизиумца «Чистая Кровь» (ФСИ № 654)
ent-SpawnPointFSI654ElysiumLeader = спавн главы Элизиумцев «Чистая Кровь» (ФСИ № 654)
ent-SpawnPointFSI654Syndicate = спавн Синдикат (ФСИ № 654)
ent-SpawnPointFSI654SyndicateLeader = спавн главы Синдиката (ФСИ № 654)
ent-SpawnPointFSI654Logists = спавн Картель «Логисты» (ФСИ № 654)
ent-SpawnPointFSI654LogistsLeader = спавн главы Картеля «Логисты» (ФСИ № 654)
