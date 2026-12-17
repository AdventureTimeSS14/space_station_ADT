guidebook-window-title = Руководство
guidebook-placeholder-text = Выберите запись.
guidebook-placeholder-text-2 = Если вы новичок, то начните с записи "Новичок? Вам сюда!".
guidebook-filter-placeholder-text = Фильтр
guidebook-parser-error = Parser Error
guidebook-error-message = Error Message
guidebook-monkey-unspin = Отперевернуть обезьяну
guidebook-monkey-disco = Диско обезьяна
guidebook-toc-header = Содержание
guidebook-nested-effect-description =
    { $chance ->
        [1] { $effect }
       *[other] Имеет { NATURALPERCENT($chance, 2) } шанс { $effect }
    }{ $conditionCount ->
        [0] .
       *[other] , пока { $conditions }.
    }
