adt-held-shoot-block = { CAPITALIZE($item) } не даёт вам стрелять!
adt-god-eater-katana-examine = Наносит урон фауне [color=#A895D0]вдвое сильнее[/color].

stack-adt-whale-scale =
    { $amount ->
        [1] чешуйка кита
        [few] чешуйки кита
       *[other] чешуек кита
    }

stack-adt-whale-hide =
    { $amount ->
        [1] шкура кита
        [few] шкуры кита
       *[other] шкур кита
    }

ent-ADTWhaleScale = чешуя космического кита
    .desc = За неё хорошо платят.
ent-ADTWhaleScale1 = { ent-ADTWhaleScale }
    .desc = { ent-ADTWhaleScale.desc }

ent-ADTWhaleHide1 = шкура космического кита
    .desc = { "" }

ent-ADTFoodMeatWhale = мясо космического кита
    .desc = { "" }
ent-ADTFoodMeatWhaleCooked = стейк из космического кита
    .desc = Совсем не безвкусная похлёбка.

ent-ADTWhaleFang = клык левиафана
    .desc = На Мировой Кузне из него выйдет клинок.
ent-ADTWhalePlate = пластина левиафана
    .desc = На Мировой Кузне из неё выйдет щит.
ent-ADTWhaleHeartScale = сердечная чешуя левиафана
    .desc = Всё ещё бьётся.

ent-ADTGodEaterKatana = катана пожирателя богов
    .desc = Выглядит остро.
ent-ActionADTGodEaterDash = Выпад катаной
    .desc = { "" }
ent-ADTGodEaterShield = щит пожирателя богов
    .desc = Слишком тяжёлый, чтобы бегать.

ent-ADTClothingNeckCloakWhaler = плащ китобоя
    .desc = Его носят только настоящие утилизаторы.

ent-ADTClothingModsuitBackLeviathan = МОД "Убийца левиафанов"
    .desc = Прочный, но не герметичный.
ent-ADTClothingHeadHelmetModsuitLeviathan = шлем МОДа "Убийца левиафанов"
    .desc = { "" }
ent-ADTClothingOuterModsuitBodyLeviathan = оболочка МОДа "Убийца левиафанов"
    .desc = { "" }
ent-ADTClothingHandsModsuitLeviathan = перчатки МОДа "Убийца левиафанов"
    .desc = { "" }
ent-ADTClothingModsuitShoesLeviathan = ботинки МОДа "Убийца левиафанов"
    .desc = { "" }
