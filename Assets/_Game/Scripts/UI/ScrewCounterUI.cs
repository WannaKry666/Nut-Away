using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Ô đếm ốc ở mép trái màn hình, ngay dưới khay chờ: "đã tháo / tổng số ốc" của level (vd "12/108").
    ///
    /// Tạo bằng code lúc chạy (<see cref="Attach"/>, GameManager gọi trong Start), không cần dựng sẵn trong scene.
    /// Gồm: viên thuốc nền tối + con ốc vàng đứng nghiêng (UITheme.screwIcon) chồm ra bên trái + chữ trắng có viền.
    /// Số ốc lấy bằng cách đếm thẳng các Screw của vật thể mỗi frame (vài trăm con, rất rẻ) nên không bỏ sót
    /// cách tháo nào (chạm, Nam châm, Búa...).
    /// </summary>
    public class ScrewCounterUI : MonoBehaviour
    {
        private const float Margin = 24f;          // cách mép trái màn hình (đơn vị canvas)
        private static readonly Vector2 PillSize = new Vector2(190f, 60f);
        private const float IconSize = 74f;
        private const float BelowTray = 100f;     // nằm thấp hơn tâm hàng khay bấy nhiêu (khay rộng gần hết màn hình nên không đặt ngang được)

        private Screw[] _screws;
        private Transform _tray;
        private RectTransform _canvasRect;
        private RectTransform _rect;
        private TMP_Text _text;
        private int _shown = -1;
        private float _punch;   // 1 → 0: nảy nhẹ khi số tăng

        /// <summary>Tạo ô đếm trên Canvas của <paramref name="ui"/>, đếm các ốc con của <paramref name="puzzle"/>.</summary>
        public static ScrewCounterUI Attach(GameUI ui, Transform puzzle, Transform tray)
        {
            if (ui == null || puzzle == null) return null;
            var canvas = ui.GetComponentInParent<Canvas>().rootCanvas;
            var theme = UITheme.Current;

            // Viên thuốc: neo vào mép trái giữa màn hình, độ cao chỉnh theo khay ở LateUpdate.
            var pill = UIBuild.Image(canvas.transform, "ScrewCounter", theme.round, theme.pill, PillSize);
            var rt = pill.rectTransform;
            rt.SetAsFirstSibling();   // nằm dưới popup / hướng dẫn
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);

            // Con ốc đứng nghiêng (thấy cả thân) chồm ra khỏi mép trái viên thuốc.
            if (theme.screwIcon != null)
            {
                var icon = UIBuild.Image(rt, "Icon", theme.screwIcon, Color.white, Vector2.one * IconSize * 1.15f);
                icon.preserveAspect = true;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(IconSize * 0.3f, 2f);
                var shadow = icon.gameObject.AddComponent<Shadow>();
                shadow.effectColor = theme.shadow;
                shadow.effectDistance = new Vector2(0f, -4f);
            }
            else
            {
                // Chưa có icon: đầu ốc vàng vẽ bằng hình tròn + dấu "+".
                var head = UIBuild.Image(rt, "Icon", theme.circle, theme.coin, Vector2.one * IconSize);
                head.rectTransform.anchorMin = head.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                head.rectTransform.anchoredPosition = new Vector2(IconSize * 0.3f, 0f);
                var shadow = head.gameObject.AddComponent<Shadow>();
                shadow.effectColor = theme.shadow;
                shadow.effectDistance = new Vector2(0f, -4f);
                var cross = UIBuild.Text(head.rectTransform, "Cross", "+", IconSize * 0.9f, false, Vector2.one * IconSize);
                cross.fontStyle = FontStyles.Bold;
                cross.color = new Color(0.75f, 0.52f, 0.05f);   // vàng đậm như rãnh vít
                cross.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            }

            // Chữ số nằm phần còn lại bên phải đầu ốc.
            float textLeft = IconSize * 0.3f + IconSize * 0.5f;
            var text = UIBuild.Text(rt, "Text", "", 36f, true, new Vector2(PillSize.x - textLeft - 8f, PillSize.y));
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            text.rectTransform.anchoredPosition = new Vector2(textLeft, 2f);

            var counter = pill.gameObject.AddComponent<ScrewCounterUI>();
            counter._screws = puzzle.GetComponentsInChildren<Screw>(true);
            counter._tray = tray;
            counter._canvasRect = (RectTransform)canvas.transform;
            counter._rect = rt;
            counter._text = text;
            counter.Refresh();
            counter.Place();
            return counter;
        }

        private void LateUpdate()
        {
            Refresh();
            Place();

            _punch = Mathf.MoveTowards(_punch, 0f, Time.deltaTime / 0.25f);
            _rect.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(_punch * Mathf.PI));
        }

        private void Refresh()
        {
            int removed = 0;
            foreach (var s in _screws)
                if (s == null || s.IsRemoved) removed++;   // ốc đã bị huỷ cũng tính là đã tháo
            if (removed == _shown) return;
            if (_shown >= 0 && removed > _shown) _punch = 1f;
            _shown = removed;
            _text.text = $"{removed}/{_screws.Length}";
        }

        /// <summary>Đặt ngay dưới khay chờ (đổi kích thước màn hình hay camera lùi xa vẫn bám theo).</summary>
        private void Place()
        {
            float y = 0f;
            var cam = Camera.main;
            if (_tray != null && cam != null)
            {
                Vector3 screen = cam.WorldToScreenPoint(_tray.position);
                if (screen.z > 0f &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local))
                    y = local.y - BelowTray;   // canvas có tâm ở giữa, neo của ô cũng ở giữa theo chiều dọc
            }
            _rect.anchoredPosition = new Vector2(Margin, y);
        }
    }
}
