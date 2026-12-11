// Журнал событий с вкладками (Бой/Предметы/Общение/Опыт/Всё) —
// аналог GameChat из desktop-слоя, единый для Core-контроллера.

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Журнал с вкладками: одно событие может попадать в несколько вкладок
    /// (например, лут — в «Бой» и «Предметы») плюс всегда в «Всё».
    /// Лимит 200 сообщений на вкладку. Синглтон: контроллер и рендеры
    /// обращаются к GameChat.Instance.
    /// </summary>
    public class GameChat
    {
        public enum Tab
        {
            Combat = 1,   // «Бой»
            Items = 2,    // «Предметы»
            Social = 3,   // «Общение»
            Xp = 4,       // «Опыт»
        }

        public const int MaxPerTab = 200;

        public class Entry
        {
            public string Text = "";
            public Color Color = new(228, 220, 200);

            public Entry() { }

            public Entry(string text, Color color)
            {
                Text = text;
                Color = color;
            }
        }

        private static readonly GameChat _instance = new();
        public static GameChat Instance => _instance;

        private readonly Dictionary<int, List<Entry>> _tabs = new()
        {
            [(int)Tab.Combat] = new List<Entry>(),
            [(int)Tab.Items] = new List<Entry>(),
            [(int)Tab.Social] = new List<Entry>(),
            [(int)Tab.Xp] = new List<Entry>(),
            [0] = new List<Entry>(),   // «Всё»
        };

        // ── Категории событий ──

        public void Combat(string text) => Add(Tab.Combat, text);
        public void Item(string text) => Add(Tab.Items, text);
        public void Social(string text) => Add(Tab.Social, text);
        public void Xp(string text) => Add(Tab.Xp, text);
        public void Level(string text) => Add(Tab.Xp, text);

        /// <summary>Цвет сообщения по умолчанию для вкладки: бой — тёплый
        /// красный, предметы — золото, опыт — зелёный, общение — светлый.</summary>
        public static Color DefaultColor(Tab tab) => tab switch
        {
            Tab.Combat => new Color(226, 142, 124),
            Tab.Items => new Color(206, 166, 82),
            Tab.Xp => new Color(142, 204, 138),
            _ => new Color(228, 220, 200),
        };

        /// <summary>Лут: «Бой» + «Предметы». В «Всё» — одна запись
        /// (раньше каждое Add дописывало в «Всё» своё — событие-мультиплекс
        /// задваивалось, см. ChatTests.Event_Multiplexes).</summary>
        public void Loot(string text)
            => Add(new[] { Tab.Combat, Tab.Items }, text, DefaultColor(Tab.Items));

        /// <summary>Добавить в одну вкладку (+ всегда «Всё»).</summary>
        public void Add(Tab tab, string text, Color? color = null)
            => Add(new[] { tab }, text, color);

        /// <summary>Добавить в произвольный набор вкладок; в «Всё» запись
        /// попадает ровно один раз, независимо от числа вкладок.</summary>
        private void Add(Tab[] tabs, string text, Color? color = null)
        {
            var entry = new Entry(text, color ?? DefaultColor(tabs[0]));
            foreach (var tab in tabs)
                Push(_tabs[(int)tab], entry);
            Push(_tabs[0], entry);
        }

        // ── Чтение ──

        /// <summary>Сообщения вкладки (старые → новые).</summary>
        public IReadOnlyList<Entry> For(Tab tab) => _tabs[(int)tab];

        /// <summary>Сообщения вкладки «Всё».</summary>
        public IReadOnlyList<Entry> All => _tabs[0];

        /// <summary>Очистить журнал при старте нового забега.</summary>
        public void Reset()
        {
            foreach (var list in _tabs.Values) list.Clear();
        }

        /// <summary>Копия вкладки для рендера (без гонок с добавлением).</summary>
        public List<Entry> TabSafe(Tab tab) => new(_tabs[(int)tab]);

        /// <summary>Копия «Всё» для рендера.</summary>
        public List<Entry> AllSafe => new(_tabs[0]);

        public void Clear()
        {
            foreach (var list in _tabs.Values)
                list.Clear();
        }

        private static void Push(List<Entry> list, Entry entry)
        {
            list.Add(entry);
            if (list.Count > MaxPerTab)
                list.RemoveRange(0, list.Count - MaxPerTab);
        }
    }

    /// <summary>
    /// Стек модальных экранов: открытие — Push, закрытие — Pop,
    /// ESC — всегда «шаг вверх» по стеку.
    /// </summary>
    public class ModalStack
    {
        private readonly List<string> _stack = new();

        public bool IsOpen => _stack.Count > 0;
        public string? Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        public void Push(string mode) => _stack.Add(mode);

        public void Pop()
        {
            if (_stack.Count > 0)
                _stack.RemoveAt(_stack.Count - 1);
        }

        public void Clear() => _stack.Clear();
    }
}
