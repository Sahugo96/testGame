# Откуда взята модель тела

Тело персонажа собрано из свободных материалов проекта MakeHuman. Все они выпущены авторами как **CC0 1.0** (передача в
общественное достояние): их можно использовать, менять и распространять без ограничений и без указания авторства.
Тексты лицензий лежат рядом: `source/LICENSE.ASSETS.md` (CC0), `source/LICENSE.MakeHuman.md`, `source/LICENSE.MPFB.md`
(в двух последних раздел C говорит, что базовая модель, цели формы, скелет и веса — CC0; раздел D — что результат работы
с ними принадлежит тому, кто его сделал).

| Файл в `source/` | Что это | Откуда |
|---|---|---|
| `base.obj` | базовая модель человека | github.com/makehumancommunity/makehuman, `makehuman/data/3dobjs/base.obj` |
| `default.mhskel`, `default_weights.mhw` | скелет и привязка вершин к костям | там же, `makehuman/data/rigs/` |
| `*-male-young.target.gz`, `universal-male-young-maxmuscle-averageweight.target.gz` | «цели формы»: мужчина, молодой, мускулатура | github.com/makehumancommunity/mpfb2, `src/mpfb/data/targets/macrodetails/` |

Программный код MakeHuman и MPFB (он под AGPL/GPL) в проект **не** взят: `build.py` написан для этой игры.

Что делает `build.py`: придаёт базовой модели форму, упрощает её примерно с 27 до 7 тысяч треугольников, переносит
привязку на 16 суставов игры, размечает зоны окраски и строит детали поверх тела (волосы, капюшон, оболочки брони,
шлемы, обувь, юбка мантии). Результат — `My project/Assets/_Project/Resources/Models/human.bytes`.
