// UI-состояние GameController: журнал с вкладками, стек модальных экранов,
// ввод текста, интерполяция MP и посещённые локации. Ядро хранит только
// состояние и операции над ним; отрисовка живёт в Unity-слое (Game/UI).

using System.Collections.Generic;
using Aethelgard.Net;
using Aethelgard.World;
using Screens = Aethelgard.Systems.ScreenMode;

namespace Aethelgard.Systems
{

    public partial class GameController
    {
        // ── Журнал с вкладками (Бой/Предметы/Общение/Опыт/Всё) ──
        public GameChat Chat => GameChat.Instance;
        public int ChatViewTab = 0;     // 0 Всё · 1 Бой · 2 Предметы · 3 Общение · 4 Опыт
        public int ChatScroll = 0;      // 0 — самый низ журнала
        public bool ChatInputOpen = false;
        public string ChatLogInput = "";
        private readonly HashSet<string> _seenMpEvents = new();
        private readonly HashSet<string> _seenMpChat = new();

        // Интерполяция движения: позиции игроков из предыдущего снапшота +
        // время с последнего снапшота. Рендер лерпит между ними.
        public readonly Dictionary<int, (int X, int Y)> MpPrevPlayerPos = new();
        public float MpSinceSnapshot = 0f;
        private Snapshot? _lastMpSnapshotForRender;

        /// <summary>Символы из UnityEngine.Input.inputString (учитывают
        /// раскладку рус/англ); разбираются вводом чата. SP и MP.</summary>
        public readonly Queue<char> TextInput = new();

        // ── Стек модальных экранов SP: открытие — Push, закрытие — Pop,
        // ── ESC — всегда «шаг вверх» через HandleEscape().
        public readonly ModalStack Modals = new();

        /// <summary>Открыть модальный экран (положить на стек и переключить режим).</summary>
        public void OpenModal(string mode)
        {
            Modals.Push(mode);
            ScreenMode = mode;
        }

        /// <summary>Закрыть модальный экран со стека и вернуться к предыдущему.</summary>
        public void CloseModal()
        {
            Modals.Pop();
            ScreenMode = Modals.Current ?? Screens.Game;
        }

        /// <summary>
        /// Единая обработка ESC для SP (вызывается из Unity-слоя): модал —
        /// шаг вверх; в игре — открыть паузу. Возвращает true, если ESC был
        /// обработан здесь.
        /// </summary>
        public bool HandleEscape()
        {
            if (Modals.IsOpen) { CloseModal(); return true; }
            if (ScreenMode == Screens.Pause) { CloseModal(); return true; }
            if (ScreenMode == Screens.Game) { OpenModal(Screens.Pause); return true; }
            return false;
        }

        // ── MP попап «Обмен / Дуэль» по клику на другом игроке ──
        public int? MpPopupPid;
        public string MpPopupName = "";

        // ── Посещённые локации и быстрый переход с большой карты ──
        public HashSet<string> VisitedLocations { get; } = new() { "village" };
        public void MarkVisited(string key) => VisitedLocations.Add(key);

        /// <summary>
        /// Быстрый переход с большой карты — только в посещённые локации.
        /// </summary>
        public bool FastTravel(string key)
        {
            if (!Locations.All.ContainsKey(key) || !VisitedLocations.Contains(key)) return false;
            if (key == "village")
            {
                Projectiles.Clear();
                _worldMode = "overworld";
                _currentLocation = null;
                Player.X = Aethelgard.World.Overworld.VillageCenter.Item1;
                Player.Y = Aethelgard.World.Overworld.VillageCenter.Item2;
                Overworld.RevealAround(Player.X, Player.Y, Config.RevealRadius);
                ShowMessage("Вы вернулись в Город Этельгард.");
                return true;
            }
            return GotoLocation(key);
        }
    }
}
