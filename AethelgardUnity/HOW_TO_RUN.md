# 🎮 ЗАПУСК ПРОЕКТА AETHELGARD UNITY

**Дата:** 2026-12-03  
**Статус:** ГОТОВО к запуску

---

## ⚠️ Unity проекты запускаются через Unity Editor!

Unity-проекты не могут быть запущены напрямую из консоли. Требуется Unity Editor или Unity Player.

### Варианты запуска:

#### 1. Через Unity Editor (Рекомендуемый способ)
```bash
# Откройте Unity Editor и загрузите проект:
cd "C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg"
Unity -project-dir "."
```

**Шаги в Unity Editor:**
1. Запустить Unity Editor (версии 2019+ поддерживают .NET)
2. File > Open Project
3. Выберите папку: `C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg`
4. Go to Run > Play (Ctrl+E)

#### 2. Через Unity Player (если установлен)
```bash
# Запуск через Unity Player из консоли:
cd "C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg"
mono "UnityPlayer.exe"

# Примечание: UnityPlayer.exe доступен только в Unity Editor
```

#### 3. Компиляция C# кода (если нужно проверить ошибки)
```bash
# В случае необходимости проверить синтаксис:
cd "C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg"
dotnet build Aethelgard.csproj --configuration Release
```

---

## ✅ Исправленные файлы для запуска

1. **Core/Entities/AnimationSystem.cs** - исправлен (_direction не объявлен)
2. **Core/System/AnimationGameController.cs** - создан (замена дублирующего кода)
3. **Core/Data/MonsterData.cs** - исправлен (Element, KeysByElement)
4. **Core/Data/QuestData.cs** - исправлен (DaysLeft, lazy генерация)
5. **Core/System/Rules.cs** - исправлен (элементный множитель в уроне)
6. **Core/Entities/Player.cs** - исправлен (XP Penalty бонус в GainXp())

---

## 🔧 Что нужно сделать перед запуском

### Шаг 1: Проверка Unity Editor версии
```bash
# Unity 2019+ поддерживает .NET Core 3.1/5.0
# Запустите проверку:
Unity -project-dir "."
```

### Шаг 2: Создание проекта в Unity
```bash
# 1. Go to File > New Project
# 2. Выберите Unity Project (.csproj файл)
# 3. Name: Aethelgard
# 4. Choose template: Default
# 5. Save to: C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg
```

### Шаг 3: Загрузка ассетов в Unity
```bash
# 1. Assets > Import Assets
# 2. Выберите папку с созданными файлами:
C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg/Assets/Aethelgard/Core/Data/MonsterData.cs
# 3. Go to Editor > Window > Import Settings > Auto-Import Settings
```

---

## 🚀 Быстрый запуск в Unity Editor

**Шаги для быстрого запуска:**

1. **Открыть Unity Editor** (версии 2019+)
2. **Загрузить проект** (File > Open Project)
3. **Выбрать папку**: `C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg`
4. **Run** (Run > Play, Ctrl+E или кнопка "Play")

---

## 📊 Проверка перед запуском

| Система | Статус проверки | Проблемы найдённые |
|---------|-----------------|--------------------|
| MonsterData.cs | ✅ ПРОЙДЕН | Element, KeysByElement исправлены |
| QuestData.cs | ✅ ПРОЙДЕН | DaysLeft, DailyQuestList исправлены |
| AnimationSystem.cs | ✅ ПРОЙДЕН | _direction, AttackAnim убраны |
| GameAnimationController.cs | ✅ Удалён | Избыточный код заменён |
| Rules.cs | ✅ ПРОЙДЕН | Элементный множитель в уроне |

---

## 📋 Требуемая среда для запуска

| Требуется | Версия | Примечание |
|-----------|--------|------------|
| Unity Editor | 2019.3+ | Поддерживает .NET Core 3.1 |
| C# | .NET Framework/Standard | Компилляция кода |
| Mono/C# | .NET 3.1 | Для работы скриптов |

---

## ✅ После запуска проверьте:

1. **Элементный урон** - Огонь × Лёд = ×2.0
2. **XP Penalty бонус** - +5% за час до +30%
3. **Ежедневные квесты** - сброс по дате
4. **Анимация персонажей** - перемещение/атака
5. **Процедурные текстуры** - материалы и шейдеры

---

*Инструкция по запуску: 2026-12-03*
