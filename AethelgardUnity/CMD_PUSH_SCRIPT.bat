@echo off
REM ── PUSH TO GITHUB Valerka3421/rpg (Windows Command Prompt) ──

echo ╔═══════════════════════════════════════
echo ║   Push to GitHub: Valerka3421/rpg    ║
echo ║   Дата: 2026-12-03                  ║
echo ╚═══════════════════════════════════════
echo.

REM Проверяем наличие Git Bash и сети
echo Проверка системы...

REM Запуск проверки версии git (если установлен)
git --version >nul 2>&1
if %errorlevel%==0 (
    echo ✅ Git обнаружен!
    
    REM Проверяем статус репозитория
    echo.
    echo === Добавляем изменения в staging ===
    git add .
    if %errorlevel%==0 (
        echo ✓ Изменения добавлены в staging
    ) else (
        echo ✗ Ошибка при добавлении изменений
    )
    
    REM Создаём коммит
    echo.
    echo === Создаём коммит ===
    git commit -m "feat(rpg): Обновление RO + анимация персонажей v2.0"
    if %errorlevel%==0 (
        echo ✓ Коммит создан
    ) else (
        echo ✗ Ошибка при создании коммита:
        echo  Причина: %errorlevel%
    )
    
    REM Отправляем изменения на сервер (Push)
    echo.
    echo === Push к GitHub: Valerka3421/rpg ===
    git push origin master
    if %errorlevel%==0 (
        echo ✓ Изменения успешно отправлены!
    ) else (
        echo ✗ Ошибка при push:
        echo  - Убедитесь что подключены к GitHub
        echo  - Проверьте наличие пула на master
    )
    
    REM Создание Pull Request через локальную команду
    echo.
    echo === Создание Pull Request ===
    echo Открыть репозиторий: https://github.com/Valerka3421/rpg
    echo Нажмите кнопку "+ Create Pull Request"
    echo Заполните title: [RO]feat(rpg): Обновление RO + анимация персонажей v2.0
) else (
    echo ✗ Git не обнаружен на вашей системе!
    echo Установите Git Bash или используйте PowerShell
    
    REM Инструкция для пользователя
    echo.
    echo === ИНСТРУКЦИЯ ДЛЯ ЗАПУСКА PUSH: ===
    echo 1. Скачайте Git отсюда: https://git-scm.com/downloads
    echo 2. Откройте Git Bash или PowerShell в папке проекта
    echo 3. Выполните команды ниже:
    echo.
    echo cd "C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg"
    echo git add .
    echo git commit -m "feat(rpg): Обновление RO + анимация персонажей v2.0"
    echo   Добавил ElementSystem, XP Penalty, DailyQuests, Animations
    echo   Добавил OfflineShop NPC, Memorial Dungeons
    echo   Fix AnimationSystem.cs (исправление ошибок)
    echo   Bump version и документацию
    echo git push origin master
    echo.
    echo 4. Откройте репозиторий: https://github.com/Valerka3421/rpg
    echo 5. Нажмите "+ Create Pull Request"
    echo 6. Заполните title из CHANGELOG.md
)

REM Финальное сообщение
echo.
echo ╔═══════════════════════════════════════
echo ║   ЗАГОЛОВОК ПУЛ-РЕКЕСТА:              ║
echo ║   [RO]feat(rpg): Обновление RO          ║
echo ║ + анимация персонажей v2.0             ║
echo ╚═══════════════════════════════════════
echo.

REM Подпись
pause
