using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using Aethelgard.Data;
using Aethelgard.UI;
using Aethelgard.Entities;
using Aethelgard.Systems;
using Screens = Aethelgard.Systems.ScreenMode;
using XnaKeys = Microsoft.Xna.Framework.Input.Keys;

namespace Aethelgard.Runtime
{
    // Служебный helper автопроверки (только по аргументу запуска). В игру не входит:
    //   -uicapture — снять экраны и сценарии с вводом (hover, чат, бой, клавиши);
    //   -uperf    — 60 секунд игры с движением, затем средний FPS в лог и выход.
    public class UiCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-uicapture") < 0 &&
                System.Array.IndexOf(args, "-uperf") < 0) return;
            new GameObject("UiCapture").AddComponent<UiCapture>();
        }

        private bool _perf => System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(), "-uperf") >= 0;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var gl = GameLoop.Instance;
            if (gl == null) yield break;

            if (_perf) { yield return Perf(gl); yield break; }
            yield return Shots(gl);
        }

        // ── Нагрузка: ходьба по городу 60 секунд, среднее число кадров ──
        private IEnumerator Perf(GameLoop gl)
        {
            var game = gl.Game;
            gl.Ui.HandleClassSelection("warrior");
            yield return new WaitForSeconds(2f);                 // прогрузка
            int frames = 0;
            float time = 0f, maxFrame = 0f, slow50 = 0f;
            var none = new Microsoft.Xna.Framework.Input.KeyboardState(
                new XnaKeys[0]);
            var walk = new[] { XnaKeys.D, XnaKeys.S, XnaKeys.A, XnaKeys.W };
            for (int i = 0; i < 1200; i++)                      // 1200 кадров ≈ 20 с при 60 FPS
            {
                var key = walk[(i / 40) % walk.Length];
                game.HandleInput(new Microsoft.Xna.Framework.Input.KeyboardState(new[] { key }),
                    none, Time.deltaTime);
                yield return null;
                float dt = Time.unscaledDeltaTime;
                frames++;
                time += dt;
                if (dt > maxFrame) maxFrame = dt;
                if (dt > 0.05f) slow50 += dt;                   // «фризы» длиннее 50 мс
            }
            Debug.Log($"[PERF] frames={frames} avgFPS={frames / Mathf.Max(0.001f, time):F1} " +
                      $"maxFrameMs={maxFrame * 1000f:F1} slowFrameTimeMs={slow50 * 1000f:F0} " +
                      $"quality={QualitySettings.GetQualityLevel()} vSync={QualitySettings.vSyncCount} " +
                      $"target={Application.targetFrameRate} screen={Screen.width}x{Screen.height}");
            yield return Shot("perf-last");
            Application.Quit();
        }

        // ── Сценарии с вводом + снимки экранов ──
        private IEnumerator Shots(GameLoop gl)
        {
            var game = gl.Game;
            var ui = gl.Ui;
            yield return Shot("cap-menu");

            game.ScreenMode = Screens.ClassSelect;
            ui.Show(Screens.ClassSelect);
            ui.DrawClassSelect();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-class_select");

            ui.HandleClassSelection("warrior");
            yield return new WaitForSeconds(1f);

            // ── Инвентарь с предметами + панель предметов ──
            var pl = game.Player;
            foreach (var (key, n) in new[] { ("potion_s", 5), ("wood", 12), ("ore", 7),
                         ("sword", 1), ("book_str", 2), ("berry", 9), ("stone", 30) })
                pl.AddItem(key, n);
            pl.AssignQuickbar(0, "potion_s");
            pl.AssignQuickbar(1, "wood");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("cap-game");
            // Пара кадров с интервалом: неподвижные предметы (доска заданий)
            // должны совпасть пиксель в пиксель
            yield return new WaitForSeconds(0.3f);
            yield return Shot("cap-game_b");
            // ── Смена разрешения в живой игре: игра, HUD, меню ──
            foreach (var (w, h) in new[] { (1280, 720), (2560, 1440), (1280, 1024), (1920, 1080) })
            {
                ui.OnResolution(w, h);
                yield return new WaitForSeconds(1.5f);
                Debug.Log($"[RES] set {w}x{h} got {Screen.width}x{Screen.height}");
                yield return Shot($"cap-res_game_{w}x{h}");
                game.ScreenMode = Screens.Menu;
                yield return new WaitForSeconds(0.5f);
                yield return Shot($"cap-res_menu_{w}x{h}");
                game.ScreenMode = Screens.Game;
            }


            // ── Бой: крыса рядом, атака пробелом (как с клавиатуры) ──
            var rat = MonsterData.CreateEntity("rat", 1);
            rat.X = pl.X + 1; rat.Y = pl.Y;
            game.CurrentMap.Monsters.Add(rat);
            var none = new Microsoft.Xna.Framework.Input.KeyboardState(new XnaKeys[0]);
            for (int i = 0; i < 6; i++)
                game.HandleInput(new Microsoft.Xna.Framework.Input.KeyboardState(
                    new[] { XnaKeys.Space }), none, 0.016f);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("cap-combat");

            // ── Чат: строка ввода (Y), затем отправка во вкладку «Общение» ──
            game.OpenChatInput();
            game.ChatLogInput = "Привет, Этельгард!";
            yield return new WaitForSeconds(0.3f);
            yield return Shot("cap-chat_input");
            game.Chat.Social("[Воин] Привет, Этельгард!");
            game.CloseChatInput();
            game.SetChatTab(3);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("cap-chat");
            game.SetChatTab(0);

            // ── Инвентарь: стаки + тултип (наведение на первый слот) ──
            game.ScreenMode = Screens.Inventory;
            yield return new WaitForSeconds(0.5f);
            var slot = GameObject.Find("Slot0");
            if (slot != null)
            {
                var trigger = slot.GetComponent<EventTrigger>();
                if (trigger != null)
                    trigger.OnPointerEnter(new PointerEventData(EventSystem.current));
            }
            yield return new WaitForSeconds(0.2f);
            yield return Shot("cap-inventory_hover");
            game.ScreenMode = Screens.Game;

            // ── Переназначение: Атака = F (как после клика по клавише), затем сброс ──
            var menuField = typeof(UIManager).GetField("_menu",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var menu = menuField?.GetValue(ui);
            var bind = menu?.GetType().GetMethod("Bind",
                BindingFlags.NonPublic | BindingFlags.Instance);
            bind?.Invoke(menu, new object[] { "Attack", XnaKeys.F });
            game.ScreenMode = Screens.MenuControls;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_controls");
            bind?.Invoke(menu, new object[] { "Attack", XnaKeys.Space }); // вернуть как было
            game.ScreenMode = Screens.Game;

            game.ScreenMode = Screens.MenuSaves;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_saves");
            game.ScreenMode = Screens.MenuSettings;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_settings");

            // смена разрешения прямо на странице настроек (как игрок: ←/→)
            var menu0 = typeof(UIManager).GetField("_menu",
                BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(ui);
            var cycle = menu0?.GetType().GetMethod("CycleResolution",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (cycle != null)
                for (int i = 0; i < 3; i++)
                {
                    cycle.Invoke(menu0, new object[] { 1 });
                    yield return new WaitForSeconds(1.2f);
                    Debug.Log($"[RES] settings cycle -> {Screen.width}x{Screen.height}");
                    yield return Shot("cap-res_settings_" + i);
                }
            ui.OnResolution(1920, 1080);        // остальные снимки — в дизайн-размере
            cycle?.Invoke(menu0, new object[] { 1 });
            yield return new WaitForSeconds(1.0f);

            string[] modes =
            {
                Screens.Inventory, Screens.Stats, Screens.Skills, Screens.Quests,
                Screens.Shop, Screens.Craft, Screens.Bigmap, Screens.Pause,
            };
            foreach (var m in modes)
            {
                game.ScreenMode = m;
                if (m == Screens.Shop) game.ActiveShopNpc = "blacksmith";   // лавка с товаром
                ui.Show(m);
                yield return new WaitForSeconds(0.5f);
                if (m == Screens.Inventory)
                {
                    // меч надет (колонка экипировки), карточка — по зелью
                    pl.EquipItem("sword");
                    yield return new WaitForSeconds(0.3f);
                    ClickCenter(GameObject.Find("Slot0"));
                    yield return new WaitForSeconds(0.3f);
                }
                if (m == Screens.Craft || m == Screens.Quests || m == Screens.Shop)
                {
                    ClickCenter(GameObject.Find("Row0"));
                    yield return new WaitForSeconds(0.3f);
                }
                yield return Shot("cap-" + m);
            }

            // ── Древо навыков: события ввода uGUI как от мыши — колесо над
            //    фреймом (зум), перетаскивание (сдвиг карты), клик по карточке
            //    класса Т3 (выбор → панель справа) ──
            game.ScreenMode = Screens.Skills;
            ui.Show(Screens.Skills);
            yield return new WaitForSeconds(0.5f);
            var area = GameObject.Find("TreeArea");
            if (area != null)
            {
                var es = EventSystem.current;
                var frame = (RectTransform)area.transform;
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(
                    null, frame.TransformPoint(frame.rect.center));
                // вся карта целиком (как кнопка «ВСЯ КАРТА»), затем исходный вид
                var vp = area.GetComponent<TreeViewport>();
                if (vp != null)
                {
                    vp.FitAll();
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot("cap-skills_fit");
                    vp.SetView(0.8f, new Vector2(0f, -10000f));
                }

                var wheel = new PointerEventData(es) { position = screen, scrollDelta = Vector2.up };
                for (int i = 0; i < 3; i++)
                    ExecuteEvents.Execute(area, wheel, ExecuteEvents.scrollHandler);
                yield return new WaitForSeconds(0.3f);
                yield return Shot("cap-skills_zoom");

                Vector2 from = RectTransformUtility.WorldToScreenPoint(null,
                    frame.TransformPoint(frame.rect.min + new Vector2(40f, 40f)));
                var drag = new PointerEventData(es)
                { position = from, button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(area, drag, ExecuteEvents.beginDragHandler);
                for (int i = 1; i <= 6; i++)
                {
                    drag.position = from + new Vector2(60f * i, 45f * i);
                    drag.delta = new Vector2(60f, 45f);
                    ExecuteEvents.Execute(area, drag, ExecuteEvents.dragHandler);
                }
                ExecuteEvents.Execute(area, drag, ExecuteEvents.endDragHandler);
                yield return new WaitForSeconds(0.3f);
                yield return Shot("cap-skills_drag");

                // кнопка — на дочерней карточке (ExecuteHierarchy идёт только вверх)
                var card = GameObject.Find("Class_knight/Shape");
                if (card != null)
                {
                    var crt = (RectTransform)card.transform;
                    var click = new PointerEventData(es)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(
                            null, crt.TransformPoint(crt.rect.center)),
                        button = PointerEventData.InputButton.Left,
                    };
                    ExecuteEvents.ExecuteHierarchy(card, click, ExecuteEvents.pointerClickHandler);
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot("cap-skills_class");

                    // hover-подсказка узла навыка
                    var hovered = GameObject.Find("Node_warrior:0")?.GetComponent<HoverTip>();
                    if (hovered != null)
                    {
                        hovered.OnPointerEnter(new PointerEventData(es));
                        yield return new WaitForSeconds(0.4f);
                        Debug.Log($"[HOVER] shown={HoverTip.IsShown} title={hovered.Title} body={hovered.Body.Replace(System.Environment.NewLine, " | ")}");
                        yield return Shot("cap-skills_hover");
                        hovered.OnPointerExit(new PointerEventData(es));
                    }
                }
            }
            game.ScreenMode = Screens.Game;

            // Ветки с другим числом наследников: маг (4 сектора), ремесленник (2)
            foreach (var cls in new[] { "mage", "artisan" })
            {
                game.Player.ClassKey = cls;          // только для проверки раскладки
                game.Player.ClassTier = 1; game.SkillTab = 0;
                game.ScreenMode = Screens.Skills;
                ui.Show(Screens.Skills);
                yield return new WaitForSeconds(0.5f);
                var vp2 = GameObject.Find("TreeArea")?.GetComponent<TreeViewport>();
                vp2?.FitAll();
                yield return new WaitForSeconds(0.3f);
                yield return Shot("cap-skills_" + cls);
                game.ScreenMode = Screens.Game;
            }

            // Локация шахты (стены/пол/руда)
            game.GotoLocation("mine");
            game.ScreenMode = Screens.Game;
            ui.Show(Screens.Game);
            yield return new WaitForSeconds(1f);
            yield return Shot("cap-mine");

            // Правило «Т3 только после Т2» на живом объекте игрока
            {
                var ppv = game.Player;
                ppv.ClassKey = "warrior"; ppv.ClassTier = 1; ppv.ClassChanges = 0; ppv.Level = 60;
                Debug.Log($"[PROMOTE] T1->T3 knight={ClassData.Promote(pl, "knight")} " +
                          $"T1->T3 barbarian={ClassData.Promote(pl, "barbarian")}");
                Debug.Log($"[PROMOTE] T1->T2 squire={ClassData.Promote(pl, "squire")} " +
                          $"T2->чужой T3 merc_captain={ClassData.Promote(pl, "merc_captain")} " +
                          $"T2->свой T3 paladin={ClassData.Promote(pl, "paladin")} class={ppv.ClassKey}");
                // узел активного навыка: выбор → панель
                game.ScreenMode = Screens.Skills;
                ui.Show(Screens.Skills);
                yield return new WaitForSeconds(0.5f);
                var act = GameObject.Find("Active_paladin_0/Shape");
                if (act != null)
                {
                    var es2 = EventSystem.current;
                    var art = (RectTransform)act.transform;
                    var click2 = new PointerEventData(es2)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(null, art.TransformPoint(art.rect.center)),
                        button = PointerEventData.InputButton.Left,
                    };
                    // панель перестраивается по клику: фрейм берём заранее
                    var vp3 = act.GetComponentInParent<TreeViewport>();
                    ExecuteEvents.ExecuteHierarchy(act, click2, ExecuteEvents.pointerClickHandler);
                    yield return new WaitForSeconds(0.4f);
                    if (vp3 != null) { vp3.SetView(1f, new Vector2(0f, -10000f)); yield return new WaitForSeconds(0.3f); }
                    yield return Shot("cap-skills_active");
                }
                game.ScreenMode = Screens.Game;
            }

            // ── Правила классов на временной ветке (у Т1, обоих Т2 и Т3 —
            //    по активному навыку): Т3 владеет навыками предшественников;
            //    второй класс того же тира получить нельзя ──
            {
                ClassData.Def Make(string key, int tier, string[] next, string skill) =>
                    new ClassData.Def
                    {
                        Key = key, Name = key, Desc = "", Base = "zroot", Tier = tier, Next = next,
                        ActiveSkills = new List<ClassData.ActiveSkill>
                        {
                            new ClassData.ActiveSkill { Key = skill, Name = skill, Kind = "buff", Mana = 5, Cooldown = 3 },
                        },
                    };
                ClassData.All["zroot"] = Make("zroot", 1, new[] { "za", "zb" }, "sk1");
                ClassData.All["za"] = Make("za", 2, new[] { "za1", "za2" }, "sk2a");
                ClassData.All["zb"] = Make("zb", 2, new[] { "zb1" }, "sk2b");
                ClassData.All["za1"] = Make("za1", 3, System.Array.Empty<string>(), "sk3");
                try
                {
                    var q = new Player("zroot") { Level = 100 };
                    bool toT2 = ClassData.Promote(q, "za");
                    string atT2 = string.Join(",", q.ActiveSkills().Select(x => x.Key));
                    bool secondT2 = ClassData.Promote(q, "zb");
                    bool toT3 = ClassData.Promote(q, "za1");
                    Debug.Log($"[CLASSPATH] T1->T2={toT2} skills@T2={atT2} secondT2={secondT2} T2->T3={toT3} " +
                              $"skills@T3={string.Join(",", q.ActiveSkills().Select(x => x.Key))} " +
                              $"path={string.Join(">", q.ClassPath)} altT3={ClassData.Promote(q, "za2")} " +
                              $"anyT2={ClassData.Promote(q, "zb")} more={ClassData.AvailablePromotions(q).Length}");
                }
                finally
                {
                    foreach (var k in new[] { "zroot", "za", "zb", "za1" }) ClassData.All.Remove(k);
                }
            }

            // ── Путь классов через сохранение/загрузку (тесты на этой машине не
            //    запускаются — та же проверка, что ApplyLoad_ClassPath_...) ──
            foreach (var mode in new[] { "ok", "stale", "empty", "null", "unknown" })
            {
                var g2 = new GameController();
                g2.NewGame("paladin");
                var expected = ClassData.DefaultClassPath("paladin");
                var pd0 = new SaveSystem.PlayerData { ClassKey = "paladin", ClassTier = 3,
                    ClassPath = new List<string>(expected) };
                switch (mode)
                {
                    case "stale": pd0.ClassPath = new List<string> { "mage", "elements", "fire_mage" }; break;
                    case "empty": pd0.ClassPath = new List<string>(); break;
                    case "null": pd0.ClassPath = null!; break;
                    case "unknown":
                        pd0.ClassKey = "no_such_class"; expected = ClassData.DefaultClassPath("warrior");
                        break;
                }
                var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(new SaveSystem.SaveData
                {
                    Player = pd0,
                    World = new SaveSystem.WorldData { Mode = "overworld" },
                    Quests = new SaveSystem.QuestDataSave(),
                }));
                bool ok = loaded != null && SaveSystem.ApplyLoad(g2, loaded);
                var pp = g2.Player;
                bool pathOk = ok && pp.ClassPath.SequenceEqual(expected) && pp.ClassKey == expected[^1];
                bool skillsOk = pathOk && pp.ActiveSkills().Select(x => x.Key).SequenceEqual(
                    expected.SelectMany(k => ClassData.Get(k).ActiveSkills).Select(x => x.Key));
                Debug.Log($"[SAVEPATH] {mode}: path={pathOk} skills={skillsOk} " +
                          $"got={string.Join(">", pp.ClassPath)} key={pp.ClassKey}");
            }

            // закрытые аналоги: после Паладина (Т3) соседние Т2/Т3 — «выбор сделан»
            game.ScreenMode = Screens.Skills;
            ui.Show(Screens.Skills);
            yield return new WaitForSeconds(0.5f);
            var ruled = GameObject.Find("Class_mercenary/Shape");
            if (ruled != null)
            {
                var es3 = EventSystem.current;
                var rrt = (RectTransform)ruled.transform;
                var click3 = new PointerEventData(es3)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null, rrt.TransformPoint(rrt.rect.center)),
                    button = PointerEventData.InputButton.Left,
                };
                ExecuteEvents.ExecuteHierarchy(ruled, click3, ExecuteEvents.pointerClickHandler);
                yield return new WaitForSeconds(0.4f);
                yield return Shot("cap-skills_ruledout");
            }
            game.ScreenMode = Screens.Game;

            yield return null;
            Application.Quit();
        }

        /// <summary>Клик ЛКМ по центру объекта (иерархия uGUI).</summary>
        private static void ClickCenter(GameObject? go)
        {
            if (go == null) return;
            var rt = (RectTransform)go.transform;
            var e = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)),
                button = PointerEventData.InputButton.Left,
            };
            ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerClickHandler);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            var path = Path.Combine(Application.persistentDataPath, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[UICAPTURE] " + path);
        }
    }
}
