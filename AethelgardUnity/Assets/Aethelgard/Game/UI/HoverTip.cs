using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aethelgard.UI
{
    /// <summary>Подсказка при наведении (узел навыка, класс): одна на экран,
    /// живёт на панели-владельце поверх всего и следует за курсором.</summary>
    public class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Title = "";
        public string Body = "";
        public Color Accent = Color.white;

        /// <summary>Тема шрифтов/панели (ставит владелец экрана при сборке).</summary>
        public static UITheme Theme = null!;

        private const int W = 320, Pad = 12;
        private static HoverTip? _shown;
        private static RectTransform? _tip;
        private static Text _title = null!, _body = null!;

        public void OnPointerEnter(PointerEventData e) => Show(this);

        public void OnPointerExit(PointerEventData e)
        {
            if (_shown == this) Hide();
        }

        public static void Show(HoverTip tip)
        {
            _shown = tip;
        }

        public static bool IsShown => _shown != null && _tip != null;

        public static void Hide()
        {
            _shown = null;
            if (_tip != null) Object.Destroy(_tip.gameObject);
            _tip = null;
        }

        /// <summary>Панель подсказки создаётся один раз на владельца (корень экрана);
        /// при пересборке экрана владелец уничтожается — подсказка вместе с ним.</summary>
        private static RectTransform Ensure(RectTransform owner)
        {
            if (_tip != null) return _tip;
            var theme = Theme;
            var go = UiKit.Panel(owner, 0, 0, W, 80, theme, "HoverTip");
            _tip = (RectTransform)go.transform;
            _title = UiKit.Label(_tip, Pad, 8, W - Pad * 2, 24, "", theme.H2Size, Color.white, theme,
                TextAnchor.UpperLeft, "Title");
            _body = UiKit.Label(_tip, Pad, 36, W - Pad * 2, 20, "", theme.SmallSize, theme.Text, theme,
                TextAnchor.UpperLeft, "Body");
            _title.raycastTarget = false;
            _body.raycastTarget = false;
            go.GetComponent<Image>().raycastTarget = false;
            var frame = _tip.Find("Frame");
            for (int i = 0; i < frame.childCount; i++)
                frame.GetChild(i).GetComponent<Image>().raycastTarget = false;
            return _tip;
        }

        private void LateUpdate()
        {
            // узел под курсором исчез (перестройка/закрытие экрана) — убрать подсказку
            if (_shown == null)
            {
                if (_tip != null) Hide();
                return;
            }
            // компонентов столько же, сколько узлов; обновляет только показанный
            if (_shown != this) return;
            var theme = Theme;
            var owner = (RectTransform)transform;
            while (owner.parent != null && owner.parent.parent != null) owner = (RectTransform)owner.parent;
            var tip = Ensure(owner);
            tip.SetAsLastSibling();
            _title.text = _shown.Title;
            _title.color = _shown.Accent;
            _body.text = _shown.Body;

            float h = 46f + _body.preferredHeight;
            UiKit.Place(tip.gameObject, owner, 0, 0, W, Mathf.CeilToInt(h));
            UiKit.Place(_body.gameObject, tip, Pad, 36, W - Pad * 2, Mathf.CeilToInt(h) - 44);

            // курсор в координатах владельца (x вправо, y вниз от верхнего края)
            var canvas = owner.GetComponentInParent<Canvas>();
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    owner, Input.mousePosition, cam, out var local)) return;
            var (ow, oh) = UiKit.ParentSize(owner);
            float mx = local.x + ow / 2f, my = oh / 2f - local.y;
            float x = mx + 20f, y = my + 22f;
            if (x + W > ow - 8f) x = mx - W - 20f;
            if (y + h > oh - 8f) y = my - h - 22f;
            UiKit.Place(tip.gameObject, owner, Mathf.RoundToInt(Mathf.Max(4f, x)),
                Mathf.RoundToInt(Mathf.Max(4f, y)), W, Mathf.CeilToInt(h));
        }
    }
}
