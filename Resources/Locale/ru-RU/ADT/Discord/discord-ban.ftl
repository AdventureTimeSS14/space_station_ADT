# Общие ресурсы банов для всех типов бана (Бан, Роль-Бан, Департмент-Бан)
discord-ban-target = **Нарушитель:** *{ $target }*
discord-ban-target-unknown = **Нарушитель:** *аккаунт не указан*
discord-ban-reason = **Причина:** { $reason }
discord-ban-severity = **Тяжесть:** { $severity ->
        [None] нет
        [Minor] низкая
        [Medium] средняя
        [High] высокая
       *[other] { $severity }
    }
discord-ban-duration = **Длительность:** { $days } д. { $hours } ч. { $minutes } м.
discord-ban-permanent = **Длительность:** ***Навсегда***
discord-ban-date = **Дата выдачи наказания:** { $date }
discord-ban-unban-date = **Дата снятия наказания:** { $expires }
discord-ban-submitted-by = **Наказание выдал(-а):** { $name }
discord-ban-submitted-by-system = **Наказание выдал(-а):** ***СИСТЕМА***
discord-ban-departments =
    { $count ->
        [1] **Бан департамента:** { $list }
       *[other] **Бан департаментов:** { $list }
    }
discord-ban-jobs =
    { $count ->
        [1] **Бан роли:** { $list }
       *[other] **Бан ролей:** { $list }
    }
discord-ban-antags = **Бан антагонистов:** { $list }
discord-ban-antags-all = **Бан антагонистов:** все антагонисты
discord-ban-round-lobby-restart = лобби после перезапуска сервера
discord-ban-round-lobby = лобби перед раундом { $round }
discord-ban-round-in-round = раунд { $round }
discord-ban-round-post-round = конец раунда { $round }
# Ресурсы обычного бана
discord-ban-server-ban-username = Бан
discord-ban-server-ban-header = ### **Бан | ID { $banId }**
# Бан POST запросом
discord-ban-server-ban-username-post = Бан (Из Дискорда)
discord-ban-server-post-ban-header = ### **Discord-Бан | ID { $banId }**
# Ресурсы роль-бана
discord-ban-role-ban-username = Роль-бан
discord-ban-role-ban-header = ### **Роль-бан | ID { $banId }**
# Ресурсы департмент-бана
discord-ban-department-ban-username = Департмент-бан
discord-ban-department-ban-header = ### **Департмент-Бан | ID { $banId }**
# Ресурсы бана с панели
discord-ban-panel-ban-username = Бан (С панели)
discord-ban-panel-ban-header = ### **UI-Бан | ID { $banId }**
discord-ban-panel-role-ban-username = Роль-бан (С панели)
discord-ban-panel-role-ban-header = ### **UI-Роль-бан | ID { $banId }**
