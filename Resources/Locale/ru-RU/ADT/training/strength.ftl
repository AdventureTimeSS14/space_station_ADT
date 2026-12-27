strength-level-up = Вы чувствуете себя сильнее, чем прежде.
strength-level-down = Вы чувствуете, что ваши мышцы ослабли.
strength-too-tired = Вы слишком устали, чтобы продолжать тренировку.
strength-too-hungry = Вы слишком голодны, чтобы тренироваться.
alerts-adt-training-boost-name = Вы в тонусе
alerts-adt-training-boost-desc = Тренировки будут намного продуктивнее.

strength-examine-weak = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-BASIC($target, "выглядят", "выглядит") } { GENDER($target) ->
        [male] слабым
        [female] слабой
        [epicene] слабыми
       *[neuter] слабым
    }.
strength-examine-strong = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-BASIC($target, "выглядят", "выглядит") } { GENDER($target) ->
        [male] сильным
        [female] сильной
        [epicene] сильными
       *[neuter] сильным
    }.
strength-examine-ideal = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-BASIC($target, "выглядят", "выглядит") } очень { GENDER($target) ->
        [male] сильным
        [female] сильной
        [epicene] сильными
       *[neuter] сильным
    }.
strength-examine-superhuman = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-BASIC($target, "выглядят", "выглядит") } необыкновенно { GENDER($target) ->
        [male] сильным
        [female] сильной
        [epicene] сильными
       *[neuter] сильным
    }.
