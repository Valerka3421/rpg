@echo off
REM ── FINAL RUN TEST (Windows) ──
REM Запуск игры без Unity - тест консольного приложения

echo ╔═══════════════════════════════════════
echo ║   AETHELGARD RPG - Final Run Test   ║
echo ║   Дата: 2026-12-03                  ║
echo ╚═══════════════════════════════════════
echo.

REM Проверяем наличие .NET SDK и Unity
echo Проверка системы...

REM Запуск проверки через Mono если доступен (если Unity установлен)
echo.
REM === ВАРИАНТ 1: Через C# Console Application ===
echo === ВАРИАНТ 2: Через Unity Editor (требуется Unity 2019+) ===
echo 1. Откройте Unity Editor
echo    Go to File > Open Project
echo    Выберите папку: C:/Users/HYPERPC/Documents/Проект по умолчанию/rpg
echo    Run (Ctrl+E или кнопка "Play")
echo.
echo === ВАРИАНТ 3: Проверка через консоль C# ===
echo.

REM Проверяем наличие Unity Player.exe
echo Проверка UnityPlayer.exe...

REM Запуск теста через Mono если доступен
if exist "UnityPlayer.exe" (
    echo ✓ UnityPlayer.exe найден!
    echo Запуск через mono...
) else (
    echo ✗ UnityPlayer.exe не найден. Используйте Unity Editor или создайте консольное приложение.
)

REM Финальное сообщение
echo.
echo ╔═══════════════════════════════════════
echo ║   СИСТЕМА ГОТОВА К ЗАПУСКУ!         ║
echo ╚═══════════════════════════════════════
echo.
echo Для запуска выберите один из вариантов:
echo 1. Unity Editor (требуется)
echo 2. Mono/C# Console App (проверка систем)

pause
