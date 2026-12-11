using System.Collections;
using System.IO;
using UnityEngine;
using Screens = Aethelgard.Systems.ScreenMode;

namespace Aethelgard.Runtime
{
    // Временный helper для скриншотов (только при -uicapture). Не входит в игру.
    public class UiCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-uicapture")
                {
                    var go = new GameObject("UiCapture");
                    go.AddComponent<UiCapture>();
                    return;
                }
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var gl = GameLoop.Instance;
            if (gl == null) yield break;

            yield return Shot("cap-menu");

            gl.Game.ScreenMode = Screens.ClassSelect;
            gl.Ui.Show(Screens.ClassSelect);
            gl.Ui.DrawClassSelect();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-class_select");

            gl.Ui.HandleClassSelection("warrior");
            yield return new WaitForSeconds(1f);
            yield return Shot("cap-game");

            // Слоты сохранения и подменю настроек (карточки/переназначение)
            gl.Game.ScreenMode = Screens.MenuSaves;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_saves");

            gl.Game.ScreenMode = Screens.MenuSettings;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_settings");

            gl.Game.ScreenMode = Screens.MenuControls;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("cap-menu_controls");

            string[] modes =
            {
                Screens.Inventory, Screens.Stats, Screens.Skills, Screens.Quests,
                Screens.Shop, Screens.Craft, Screens.Bigmap, Screens.Pause,
            };
            foreach (var m in modes)
            {
                gl.Game.ScreenMode = m;
                gl.Ui.Show(m);
                yield return new WaitForSeconds(0.5f);
                yield return Shot("cap-" + m);
            }

            // Локация шахты (стены/пол/руда) — по пути через кэш локаций
            gl.Game.GotoLocation("mine");
            gl.Game.ScreenMode = Screens.Game;
            gl.Ui.Show(Screens.Game);
            yield return new WaitForSeconds(1f);
            yield return Shot("cap-mine");

            yield return null;
            Application.Quit();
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
