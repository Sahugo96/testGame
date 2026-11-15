# BodyGen — модель тела персонажа

Собирает `My project/Assets/_Project/Resources/Models/human.bytes` из свободной (CC0) модели MakeHuman — см. `SOURCE.md`.

## Запуск

Нужны Python 3 и два пакета:

```bash
pip install numpy fast-simplification
```

Из корня репозитория:

```bash
python3 tools/BodyGen/build.py
```

Скрипт печатает число вершин и треугольников тела и каждой детали и положения суставов.

## Что внутри файла модели

- **Суставы** — 16 штук, в том же порядке, что `HumanBone` в `Scripts/Client/World/HumanRig.cs`.
- **Тело** — у каждой вершины своя зона окраски (`HumanRegion` в `HumanPaint.cs`): голова, шея, грудь, живот, бёдра
  (бельё), плечо, предплечье, кисть и так далее. Одежда в обтяжку — это просто цвет зоны.
- **Детали** поверх тела, привязанные к тем же суставам: `hair`, `hood`, `cuirass`, `pauldrons`, `bracers`, `greaves`,
  `boots`, `dome`, `helm`, `skirt`. Предмет надевает их по имени (`CharacterLooks.cs`).

## Что можно менять

Все числа — в начале `build.py`: число треугольников (`BODY_TRIANGLES`), форма тела (`TARGETS`), где проходят границы
зон (длина рукава, высота сапога, линия пояса и воротника). Новая деталь — строка в списке `parts` в функции `build()`.

Формат файла читает `Scripts/Client/World/HumanModel.cs`. Если меняется порядок суставов или зон, либо сам формат —
менять нужно обе стороны и поднять `FORMAT_VERSION`.
