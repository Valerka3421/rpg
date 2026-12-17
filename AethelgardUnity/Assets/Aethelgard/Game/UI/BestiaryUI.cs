using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Render;
using Aethelgard.Systems;
using Aethelgard.World;
using UnityEngine;
using UnityEngine.UI;
using Screens = Aethelgard.Systems.ScreenMode;

namespace Aethelgard.UI
{
    /// <summary>
    /// Бестиарий (клавиша J): все виды из MonsterData. Вид открыт, если
    /// его особь была убита хотя бы раз (Player.BestiaryKills) — закрытые
    /// виды показываются как «???» без статов и дропа.
    ///
    /// Карточка справа — это справочник, а не только таблица цифр: раса и
    /// размер (BestiaryData), ареал (биомы поверхности + этажи подземелья),
    /// описание, стихийные уязвимости/сопротивления, статы на текущей
    /// глубине и добыча с шансами. Список фильтруется по поверхность /
    /// подземелье / боссы.
    /// </summary>
    public class BestiaryUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private string _sel = "";
        private int _page;
        private int _filter;
        private bool _close;

        /// <summary>Строк в списке на страницу.</summary>
        private const int RowsPerPage = 12;

        private static readonly string[] FilterNames = { "Все", "Поверх.", "Подзем.", "Боссы" };

        public BestiaryUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Bestiary", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        /// <summary>Сортировка бестиария: обычные виды по минимальной
        /// глубине, боссы в конце по этажу.</summary>
        private List<MonsterData.Def> Sorted()
        {
            return MonsterData.All.Values
                .OrderBy(d => d.Boss ? 1 : 0)
                .ThenBy(d => d.Boss ? d.BossDepth : d.MinDepth)
                .ThenBy(d => d.Name, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Ареал: есть ли вид в пулах поверхности.</summary>
        private static bool IsSurface(MonsterData.Def def) =>
            Locations.BiomePools.Values.Any(pool => pool.Contains(def.Key));

        private bool Matches(MonsterData.Def def) => _filter switch
        {
            1 => IsSurface(def),
            2 => !def.Boss && !def.OverworldOnly,
            3 => def.Boss,
            _ => true,
        };

        public void Draw()
        {
            var list = Sorted().Where(Matches).ToList();
            int kills = _game.Player?.BestiaryKills.Count ?? 0;
            string sig = $"{list.Count}|{kills}|{_sel}|{_page}|{_filter}" +
                string.Join(",", list.Select(d =>
                    _game.Player?.BestiaryKills.GetValueOrDefault(d.Key) ?? 0));
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(list);
            }
            if (_close) { _close = false; _game.ScreenMode = Screens.Game; _sig = ""; }
        }

        private bool Discovered(string key) =>
            (_game.Player?.BestiaryKills.GetValueOrDefault(key) ?? 0) > 0;

        private void Rebuild(List<MonsterData.Def> list)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "BestiaryPanel");
            var parent = _panel.transform;
            const int pw = 1440, ph = 952;
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, pw, "БЕСТИАРИЙ", _t);
            UiKit.CloseButton(parent, pw - 6, 3, () => _close = true, _t);

            int opened = list.Count(d => Discovered(d.Key));

            // ── Левая колонка: фильтры и список видов ──
            const int lw = 640;
            UiKit.Label(parent, 24, 52, 268, 24,
                $"Открыто: {opened} из {list.Count} · {FilterNames[_filter]}",
                _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "Count").raycastTarget = false;

            for (int f = 0; f < FilterNames.Length; f++)
            {
                int fx = 300 + f * 86;
                var fb = UiKit.WidgetButton(parent, fx, 50, 80, 28,
                    FilterNames[f], _t.TinySize + 1, _t);
                int nf = f;
                fb.onClick.AddListener(() =>
                {
                    _filter = nf;
                    _page = 0;
                    _sel = "";
                    _sig = "";
                });
            }

            int pages = Math.Max(1, (list.Count + RowsPerPage - 1) / RowsPerPage);
            if (_page >= pages) _page = pages - 1;
            int first = _page * RowsPerPage;

            int y = 86;
            for (int i = first; i < Math.Min(first + RowsPerPage, list.Count); i++)
            {
                var def = list[i];
                bool found = Discovered(def.Key);
                var row = UiKit.Panel(parent, 24, y, lw, 54, _t, "BestRow");
                var card = row.GetComponent<Image>();
                bool sel = _sel == def.Key;
                card.color = sel ? _t.QuestCardSelFill : _t.QuestCardFill;
                for (int c = 0; c < row.transform.childCount; c++)
                {
                    var img = row.transform.GetChild(c).GetComponent<Image>();
                    if (img != null) img.color = sel ? _t.Gold : _t.QuestCardBorder;
                }
                string name = found
                    ? (def.Boss ? "[БОСС] " : "") + def.Name : "???";
                Color nameColor = !found ? _t.TextMuted
                    : def.Boss ? _t.HpCrit : sel ? _t.Gold : _t.Text;
                UiKit.Label(row.transform, 20, 0, lw - 160, 54, name, _t.SmallSize,
                    nameColor, _t, TextAnchor.MiddleLeft, "N").raycastTarget = false;
                int cnt = _game.Player?.BestiaryKills.GetValueOrDefault(def.Key) ?? 0;
                if (cnt > 0)
                    UiKit.Label(row.transform, lw - 150, 0, 130, 54,
                        $"убито: {cnt}", _t.TinySize, _t.TextDim, _t,
                        TextAnchor.MiddleRight, "C").raycastTarget = false;
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = card;
                var key = def.Key;
                btn.onClick.AddListener(() => { _sel = key; _sig = ""; });
                y += 60;
            }

            // Страницы
            UiKit.WidgetButton(parent, 24, ph - 62, 44, 36, "‹", _t.SmallSize, _t)
                .onClick.AddListener(() => { _page = Math.Max(0, _page - 1); _sig = ""; });
            UiKit.Label(parent, 76, ph - 60, 160, 32,
                $"Стр. {_page + 1}/{pages}", _t.TinySize + 1, _t.TextDim, _t,
                TextAnchor.MiddleLeft, "Pg").raycastTarget = false;
            UiKit.WidgetButton(parent, 240, ph - 62, 44, 36, "›", _t.SmallSize, _t)
                .onClick.AddListener(() => { _page = Math.Min(pages - 1, _page + 1); _sig = ""; });

            // ── Правая карточка вида ──
            const int qx = 696, qw = 720;
            UiKit.Label(parent, qx, 52, qw, 24, "ВИД", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "KindTitle").raycastTarget = false;
            var card2 = UiKit.Panel(parent, qx, 86, qw, ph - 160, _t, "KindCard");
            var ct = card2.transform;

            var def2 = list.FirstOrDefault(d => d.Key == _sel)
                       ?? (first < list.Count ? list[first] : null);
            if (def2 == null) return;
            bool found2 = Discovered(def2.Key);
            int kills2 = _game.Player?.BestiaryKills.GetValueOrDefault(def2.Key) ?? 0;

            // Портрет: спрайт вида из SpriteStore (для открытых видов)
            var portrait = UiKit.Panel(ct, 20, 20, 140, 140, _t, "Portrait");
            portrait.GetComponent<Image>().color = UITheme.Shade(_t.PanelDark, 0.4f);
            if (found2)
            {
                var sprite = SpriteStore.Get(def2.Key, def2.Color, def2.Boss);
                if (sprite != null)
                {
                    var img = portrait.AddComponent<Image>();
                    img.sprite = sprite;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }
            }
            else
                UiKit.Label(portrait.transform, 0, 0, 140, 140, "?", _t.H1Size,
                    _t.TextMuted, _t, TextAnchor.MiddleCenter, "Q").raycastTarget = false;

            string head = found2
                ? (def2.Boss ? "[БОСС] " : "") + def2.Name : "???";
            UiKit.Label(ct, 176, 16, qw - 200, 36, head, _t.BodySize + 2,
                !found2 ? _t.TextMuted : def2.Boss ? _t.HpCrit : _t.Title, _t,
                TextAnchor.UpperLeft, "Head").raycastTarget = false;

            if (!found2)
            {
                UiKit.Label(ct, 176, 58, qw - 200, 46,
                    "Вид ещё не открыт: убейте одну особь.",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "Sub").raycastTarget = false;
                UiKit.Label(ct, 176, 110, qw - 200, 200,
                    "Сведения о виде засекречены.\n\nУбейте одну особь, чтобы открыть\nхарактеристики, повадки и добычу.",
                    _t.SmallSize, _t.TextMuted, _t, TextAnchor.UpperLeft, "Lock").raycastTarget = false;
                DrawFooter(parent, pw, ph);
                return;
            }

            // ── Раса, размер, стихия и ареал ──
            UiKit.Label(ct, 176, 54, qw - 200, 22,
                $"{Elements.RaceName(def2.Race)} · {Elements.SizeName(def2.Size)} · стихия: {Elements.Name(def2.Element)}",
                _t.TinySize + 1, _t.Text, _t, TextAnchor.UpperLeft, "Sub").raycastTarget = false;
            var habitats = BestiaryData.Habitats(def2);
            UiKit.Label(ct, 176, 78, qw - 200, 48,
                "Обитает: " + string.Join(", ", habitats),
                _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "Habitat").raycastTarget = false;
            UiKit.Label(ct, 176, 128, qw - 200, 22,
                $"Убито за всё время: {kills2}",
                _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "Kills").raycastTarget = false;

            // ── Описание ──
            UiKit.Label(ct, 20, 176, qw - 40, 22, "О ВИДЕ", _t.TinySize,
                _t.Section, _t, TextAnchor.UpperLeft, "LoreT").raycastTarget = false;
            UiKit.Label(ct, 20, 200, qw - 40, 48, def2.Desc,
                _t.TinySize + 1, _t.Text, _t, TextAnchor.UpperLeft, "Lore").raycastTarget = false;

            // ── Статы ──
            (string, string)[] stats =
            {
                ("Здоровье", def2.Hp.ToString()),
                ("Атака", def2.Atk.ToString()),
                ("Защита", def2.Df.ToString()),
                ("Опыт", def2.Xp.ToString()),
                ("Золото", def2.Gold ? "носит" : "нет"),
                ("Кристалл", def2.Boss ? "100%" : "8%"),
            };
            UiKit.Label(ct, 20, 252, qw - 40, 22, "ХАРАКТЕРИСТИКИ БАЗОВОГО ВИДА",
                _t.TinySize, _t.Section, _t, TextAnchor.UpperLeft, "StT").raycastTarget = false;
            for (int i = 0; i < stats.Length; i++)
            {
                int cx = 20 + (i % 3) * 230, cy = 278 + i / 3 * 30;
                UiKit.Label(ct, cx, cy, 120, 24, stats[i].Item1, _t.TinySize + 1,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "S" + i).raycastTarget = false;
                UiKit.Label(ct, cx + 120, cy, 100, 24, stats[i].Item2, _t.TinySize + 1,
                    _t.Text, _t, TextAnchor.UpperRight, "Sv" + i).raycastTarget = false;
            }

            // Статы на актуальной глубине: базовые цифры вида быстро
            // устаревают, а игроку нужен ориентир «что будет там, куда я иду».
            int statDepth = def2.Boss
                ? Math.Max(Math.Max(1, def2.BossDepth), _game.Depth)
                : Math.Max(1, _game.Depth);
            var scaled = BestiaryData.StatsAt(def2, statDepth);
            UiKit.Label(ct, 20, 340, qw - 40, 22,
                $"На глубине {statDepth}: HP {scaled.Hp} · ATK {scaled.Atk} · DEF {scaled.Df} · XP {BestiaryData.XpAt(def2, statDepth)}",
                _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "Scaled").raycastTarget = false;

            // ── Стихийные уязвимости ──
            var weak = BestiaryData.Weaknesses(def2.Element);
            var resist = BestiaryData.Resistances(def2.Element);
            string elementLine = weak.Count == 0 && resist.Count == 0
                ? "Нейтральная стихия: без уязвимостей и сопротивлений."
                : (weak.Count > 0
                       ? "Уязвим к: " + string.Join(", ", weak.Select(Elements.Name))
                       : "Уязвимостей нет")
                  + (resist.Count > 0
                       ? " · сопротивляется: " + string.Join(", ", resist.Select(Elements.Name))
                       : " · сопротивлений нет");
            UiKit.Label(ct, 20, 364, qw - 40, 40, elementLine,
                _t.TinySize, _t.Text, _t, TextAnchor.UpperLeft, "Elem").raycastTarget = false;

            // ── Повадки ──
            var tags = new List<string>();
            if (def2.Boss) tags.Add("босс этажа");
            if (def2.Passive) tags.Add("не нападает первым");
            if (def2.Flees) tags.Add("убегает при малом HP");
            if (!string.IsNullOrEmpty(def2.Ability)) tags.Add("особая способность");
            if (!def2.Boss) tags.Add("бывает элитой и чемпионом");
            UiKit.Label(ct, 20, 408, qw - 40, 22, "ПОВАДКИ", _t.TinySize,
                _t.Section, _t, TextAnchor.UpperLeft, "TagsT").raycastTarget = false;
            UiKit.Label(ct, 20, 432, qw - 40, 40, string.Join(" · ", tags),
                _t.TinySize + 1, _t.Text, _t, TextAnchor.UpperLeft, "Tags").raycastTarget = false;

            // ── Добыча ──
            UiKit.Label(ct, 20, 476, qw - 40, 22, "ДОБЫЧА", _t.TinySize,
                _t.Section, _t, TextAnchor.UpperLeft, "DropT").raycastTarget = false;
            int dy = 502;
            void Row(string text, Color color)
            {
                if (dy > 744) return;
                UiKit.Label(ct, 28, dy, qw - 60, 22, text, _t.TinySize + 1,
                    color, _t, TextAnchor.UpperLeft, "D" + dy).raycastTarget = false;
                dy += 24;
            }

            if (def2.Boss && MonsterData.BossDrops.TryGetValue(def2.Ch, out var bossTable))
            {
                UiKit.Label(ct, 20, dy, qw - 40, 22, "Гарантированная добыча босса:",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "BG").raycastTarget = false;
                dy += 24;
                foreach (var g in bossTable.GroupBy(k => k).OrderBy(g => g.Key))
                    Row($"{ItemData.DisplayName(g.Key)} × {g.Count()}", _t.Gold);
                Row("Ключ этажа (boss_key)", _t.Gold);
                Row("Предмет снаряжения (качество +1) — всегда", _t.TextDim);
            }
            if (MonsterData.MonsterDrops.TryGetValue(def2.Ch, out var table))
            {
                foreach (var (item, chance) in table.OrderByDescending(t => t.Chance))
                {
                    if (dy > 744) break;
                    UiKit.Label(ct, 28, dy, qw - 180, 22,
                        ItemData.DisplayName(item), _t.TinySize + 1, _t.Text, _t,
                        TextAnchor.UpperLeft, "D" + dy).raycastTarget = false;
                    UiKit.Label(ct, qw - 160, dy, 130, 22,
                        $"{Math.Round(chance * 100)}%", _t.TinySize + 1, _t.Gold, _t,
                        TextAnchor.UpperRight, "Dc" + dy).raycastTarget = false;
                    dy += 24;
                }
                if (dy <= 744)
                {
                    UiKit.Label(ct, 28, dy, qw - 60, 22,
                        "Хотя бы один трофей падает всегда; глубже 20-го этажа шансы выше.",
                        _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "DN").raycastTarget = false;
                    dy += 24;
                }
            }
            if (def2.Gold && !def2.Boss && dy <= 744)
            {
                double gear = MonsterData.GearDropChance(statDepth);
                UiKit.Label(ct, 28, dy, qw - 60, 22,
                    $"Снаряжение: {Math.Round(gear * 100)}% на глубине {statDepth} (элита ×3, чемпион ×2).",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "DG").raycastTarget = false;
                dy += 24;
            }
            if (dy <= 744)
            {
                string crystal = def2.Boss
                    ? "Кристалл маны: большой, 100%."
                    : $"Кристалл маны: 8% (элита 25%, чемпион 20%).";
                UiKit.Label(ct, 28, dy, qw - 60, 22, crystal,
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "DCr").raycastTarget = false;
            }

            DrawFooter(parent, pw, ph);
        }

        private void DrawFooter(Transform parent, int pw, int ph)
        {
            UiKit.Separator(parent, 24, ph - 46, pw - 48, _t);
            UiKit.KeyHints(parent, 24, ph - 34, 22, new[]
            {
                ("J", "закрыть"), ("ЛКМ", "выбрать вид"), ("‹ ›", "страницы"),
            }, _t);
        }
    }
}
