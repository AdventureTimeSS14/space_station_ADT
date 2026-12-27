# SPDX-License-Identifier: MIT
# Copyright (c) 2026 Adventure Space
# Copyright (c) 2026 AdventureTimeSS14

artillery-console-title = Наведение блюспейс артиллерии
artillery-console-fire = ОГОНЬ
artillery-console-fire-controls = Управление огнём
artillery-console-ready = Орудие готово к стрельбе
artillery-console-cooldown = Перезарядка: { $time }
artillery-console-no-cannon = Орудие не найдено
artillery-console-warning = Не стойте напротив ствола во время выстрела.
artillery-console-toggle-on = ОРУДИЕ ВКЛЮЧЕНО
artillery-console-toggle-off = ВКЛЮЧИТЬ ОРУДИЕ

adt-artillery-target-heading = Целевые координаты
adt-artillery-coordinate-x = X
adt-artillery-coordinate-y = Y
adt-artillery-coordinate-placeholder = 0.0
adt-artillery-no-target = Точка не выбрана
adt-artillery-target-selected = Точка выбрана
adt-artillery-invalid-coordinates = Неверные координаты
adt-artillery-center-target = К цели
adt-artillery-clear-target = Сбросить
adt-artillery-system-heading = Состояние орудия
adt-artillery-disabled = Орудие отключено
adt-artillery-charging = Подготовка выстрела
adt-artillery-insufficient-power = Недостаточно мощности
adt-artillery-power = Питание: { $received } / { $required } кВт
adt-artillery-map-heading = Карта
adt-artillery-map-name = Карта { $id }
adt-artillery-no-map = Карта недоступна
adt-artillery-no-map-data = План станции недоступен

artillery-fire-announcement = ВНИМАНИЕ, ОБНАРУЖЕН ВЫСТРЕЛ БЛЮСПЕЙС АРТИЛЛЕРИИ! ПРИГОТОВЬТЕСЬ К УДАРУ!
artillery-announcement-sender = Центральное Командование
# Этапы строительства
ent-BluespaceArtilleryFrame = каркас артиллерии
ent-BluespaceArtilleryFrameFlipped = { ent-BluespaceArtilleryFrame }
ent-ArtilleryConsoleFrame = каркас консоли артиллерии

# Рецепты
construction-recipe-bluespace-artillery = блюспейс артиллерия
construction-recipe-bluespace-artillery-west = блюспейс артиллерия (зеркало)
construction-recipe-bluespace-artillery-desc = Высокотехнологичная артиллерия что использует новые технологии Блюспейс. Грозное оружие.
construction-recipe-bluespace-artillery-west-desc = Высокотехнологичная артиллерия что использует новые технологии Блюспейс. Грозное оружие, направленное на запад.
construction-recipe-bluespace-artillery-console = консоль блюспейс артиллерии
construction-recipe-bluespace-artillery-console-desc = Консоль для управления огнем из Блюспейс артиллерии.

# Плата
ent-ArtilleryComputerCircuitboard = консоль артиллерии (консольная плата)
    .desc = Консольная плата для навигационной системой Блюспейс артиллерии.
construction-graph-component-artillery-console-circuit-board = плату консоли артиллерии

# Артиллерия
ent-BluespaceArtillery = блюспейс артиллерия
    .desc = Высокотехнологичная артиллерия что использует новые технологии Блюспейс! НЕ ТРОГАЙТЕ ИЛИ ВЫ БУДЕТЕ РАСЩЕПЛЕНЫ.
ent-BluespaceArtilleryMirror = { ent-BluespaceArtillery }
    .desc = { ent-BluespaceArtillery.desc }
ent-BluespaceArtilleryDebug = { ent-BluespaceArtillery }
    .desc = { ent-BluespaceArtillery.desc }
ent-BluespaceArtilleryMirrorDebug = { ent-BluespaceArtillery }
    .desc = { ent-BluespaceArtillery.desc }

# Консоль
ent-ArtilleryConsole = консоль управления артиллерией
    .desc = Консоль управления огнем артиллерийским орудием.

# Взрыв
ent-BSAExplosion = прилет от Блюспейс артиллерии

bluespace-artillery-permission-denied = Нет доступа.
