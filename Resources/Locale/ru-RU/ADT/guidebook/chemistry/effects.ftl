
reagent-effect-guidebook-embalm =
    { $chance ->
        [1] Предотвращает
       *[other] предотвращают
    } гниение трупов
reagent-effect-guidebook-teleport =
    { $chance ->
        [1] Вызвать
       *[other] вызвать
    } неконтролируемое перемещение
reagent-effect-guidebook-purge-allergies =
    { $chance ->
        [1] Лечит
       *[other] лечит
    } аллергию
reagent-effect-guidebook-adjust-allergic-stack =
    { $chance ->
        [1]
            { $positive ->
                [true] Ослабляет
               *[false] Ухудшает
            }
       *[other]
            { $positive ->
                [true] ослабляет
               *[false] ухудшает
            }
    } симптомы аллергии на { $positive ->
        [true] [color=green]{ $amount }[/color]
       *[false] [color=red]{ $amount }[/color]
    } ед.
reagent-effect-guidebook-cure-clone-cellular-decay =
    { $chance ->
        [1] Останавливает
       *[other] останавливают
    } клеточный распад клонированного тела
reagent-effect-guidebook-murder-solution-burst =
    { $chance ->
        [1] Наносит
       *[other] наносят
    } разово { $amount } ед. радиационного урона, не чаще раза в { $cooldown } с
reagent-effect-guidebook-adjust-organ-damage =
    { $chance ->
        [1]
            { $positive ->
                [true] Лечит
               *[false] Повреждает
            }
       *[other]
            { $positive ->
                [true] лечит
               *[false] повреждает
            }
    } { $organ ->
        [Heart] сердце
        [Lungs] лёгкие
        [Liver] печень
        [Kidneys] почки
        [Stomach] желудок
        [Eyes] глаза
        [Ears] уши
        [Tongue] язык
        [Brain] мозг
       *[other] все органы
    } на { $positive ->
        [true] [color=green]{ $amount }[/color]
       *[false] [color=red]{ $amount }[/color]
    } ед.
reagent-effect-guidebook-suppress-heart-attack =
    { $chance ->
        [1] Сдерживает
       *[other] сдерживает
    } развитие остановки сердца
reagent-effect-guidebook-adt-cure-diseases =
    { $chance ->
        [1] Излечивает
       *[other] излечивают
    } { $viruses ->
        [true] все вирусы
       *[false] все болезни
    }
reagent-effect-guidebook-vampire-garlic =
    { $chance ->
        [1] Ослабляет
       *[other] ослабляют
    } вампиров-неклассиков: роняет с ног и вызывает дрожь
reagent-effect-guidebook-adt-cure-disease =
    { $chance ->
        [1] Излечивает
       *[other] излечивают
    } болезнь { $disease }
reagent-effect-guidebook-adt-contract-disease =
    { $chance ->
        [1] Заражает
       *[other] заражают
    } болезнью { $disease }
reagent-effect-guidebook-adt-cure-zombie =
    { $chance ->
        [1] Возвращает
       *[other] возвращают
    } обратившегося зомби в человека
reagent-effect-guidebook-adt-cure-diseases-except = { $effect } (не действует на { $diseases })
