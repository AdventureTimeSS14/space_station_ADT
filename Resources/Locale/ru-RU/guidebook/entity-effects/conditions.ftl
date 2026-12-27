entity-condition-guidebook-total-damage =
    { $max ->
        [2147483648] общий урон от { NATURALFIXED($min, 2) }
       *[other]
            { $min ->
                [0] общий урон до { NATURALFIXED($max, 2) }
               *[other] общий урон от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) }
            }
    }
entity-condition-guidebook-type-damage =
    { $max ->
        [2147483648] урон типа { $type } от { NATURALFIXED($min, 2) }
       *[other]
            { $min ->
                [0] урон типа { $type } до { NATURALFIXED($max, 2) }
               *[other] урон типа { $type } от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) }
            }
    }
entity-condition-guidebook-group-damage =
    { $max ->
        [2147483648] урон группы { $type } от { NATURALFIXED($min, 2) }
       *[other]
            { $min ->
                [0] урон группы { $type } до { NATURALFIXED($max, 2) }
               *[other] урон группы { $type } от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) }
            }
    }
entity-condition-guidebook-total-hunger =
    { $max ->
        [2147483648] сытость от { NATURALFIXED($min, 2) }
       *[other]
            { $min ->
                [0] сытость до { NATURALFIXED($max, 2) }
               *[other] сытость от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) }
            }
    }
entity-condition-guidebook-reagent-threshold =
    { $max ->
        [2147483648] { $reagent } в организме от { NATURALFIXED($min, 2) } ед.
       *[other]
            { $min ->
                [0] { $reagent } в организме до { NATURALFIXED($max, 2) } ед.
               *[other] { $reagent } в организме от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) } ед.
            }
    }
entity-condition-guidebook-mob-state-condition = пациент { $state }
entity-condition-guidebook-mob-state-alive = жив
entity-condition-guidebook-mob-state-softcritical = в софт-крите
entity-condition-guidebook-mob-state-critical = в крите
entity-condition-guidebook-mob-state-dead = мёртв
entity-condition-guidebook-job-condition = должность цели { $job }
entity-condition-guidebook-solution-temperature =
    { $max ->
        [2147483648] температура раствора от { NATURALFIXED($min, 2) } K
       *[other]
            { $min ->
                [0] температура раствора до { NATURALFIXED($max, 2) } K
               *[other] температура раствора от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) } K
            }
    }
entity-condition-guidebook-body-temperature =
    { $max ->
        [2147483648] температура тела от { NATURALFIXED($min, 2) } K
       *[other]
            { $min ->
                [0] температура тела до { NATURALFIXED($max, 2) } K
               *[other] температура тела от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) } K
            }
    }
entity-condition-guidebook-organ-type =
    тип метаболизма { $shouldhave ->
        [true] { $name }
       *[false] не { $name }
    }
entity-condition-guidebook-has-tag =
    цель { $invert ->
        [true] не имеет
       *[false] имеет
    } метку { $tag }
entity-condition-guidebook-this-reagent = этот реагент
entity-condition-guidebook-breathing =
    цель { $isBreathing ->
        [true] дышит нормально
       *[false] задыхается
    }
entity-effect-condition-guidebook-internals =
    цель { $usingInternals ->
        [true] использует дыхательную маску
       *[false] дышит атмосферным газом
    }
entity-condition-guidebook-total-satiation =
    { $max ->
        [2147483648] показатель «{ $type }» от { NATURALFIXED($min, 2) }
       *[other]
            { $min ->
                [0] показатель «{ $type }» до { NATURALFIXED($max, 2) }
               *[other] показатель «{ $type }» от { NATURALFIXED($min, 2) } до { NATURALFIXED($max, 2) }
            }
    }
entity-condition-guidebook-internals =
    цель { $usingInternals ->
        [true] использует дыхательную систему
       *[false] дышит воздухом из атмосферы
    }

entity-condition-guidebook-mouth-uncovered-condition =
    у существа не закрыт рот
