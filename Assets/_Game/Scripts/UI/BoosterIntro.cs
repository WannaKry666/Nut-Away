using System.Collections;
using System.Linq;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Giới thiệu booster mới khi người chơi tới đúng level mở khoá nó (ShopCatalog.boosterUnlockLevel):
    ///   1. Popup "Booster mới!": icon, tên, mô tả, tặng 1 lượt miễn phí. Game tạm dừng trong lúc popup mở.
    ///   2. Bấm "Thử ngay" → bàn tay chỉ vào nút booster kèm bong bóng "Bấm để dùng thử".
    ///      Xong khi người chơi dùng booster đó, hoặc sau 10 giây.
    ///      Lúc này chưa dùng được (ví dụ Chổi cần khay có ốc) thì chỉ nhắc khi nào nên dùng rồi tự tắt.
    ///      Hộp phụ không có nút: bàn tay chỉ vào hộp khoá trên hàng hộp.
    /// Mỗi booster chỉ giới thiệu một lần (Tutorials "intro_&lt;Booster&gt;"). Người chơi đã qua level đó từ trước thì bỏ qua.
    /// </summary>
    public class BoosterIntro : MonoBehaviour
    {
        private const float StartDelay = 0.8f;    // chờ vật thể quay chào xong mới hiện
        private const float TryTimeout = 10f;

        private BoosterController _controller;
        private BoosterType _type;
        private GameObject _popup;
        private bool _used;

        /// <summary>GameManager gọi lúc bắt đầu level. Không có booster nào cần giới thiệu thì không làm gì.</summary>
        public static void TryStart(BoosterController controller, int levelIndex)
        {
            if (levelIndex < 0) return;   // Test Play
            var catalog = controller.Catalog;
            foreach (BoosterType t in System.Enum.GetValues(typeof(BoosterType)))
            {
                if (catalog.UnlockLevel(t) != levelIndex + 1 || Tutorials.IsDone(Id(t))) continue;
                var intro = controller.gameObject.AddComponent<BoosterIntro>();
                intro._controller = controller;
                intro._type = t;
                intro.StartCoroutine(intro.Run());
                return;   // mỗi level tối đa một booster mới
            }
        }

        public static string Id(BoosterType t) => "intro_" + t;

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(StartDelay);
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) yield break;

            // Đánh dấu và tặng ngay khi popup hiện, để thoát game giữa chừng cũng không được tặng lần hai.
            Tutorials.MarkDone(Id(_type));
            Economy.AddBoosters(_type, 1);
            BuildPopup();
            GameManager.SetPaused(true);
            PopupAnimator.Show(_popup);
        }

        private void BuildPopup()
        {
            var theme = UITheme.Current;
            var canvas = FindAnyObjectByType<GameUI>().GetComponentInParent<Canvas>().rootCanvas;

            var panel = UIBuild.Rect(canvas.transform, "BoosterIntro");
            UIBuild.Stretch(panel);
            panel.SetAsLastSibling();
            _popup = panel.gameObject;
            var dim = UIBuild.Image(panel, "Dim", null, theme.dim, Vector2.zero, raycast: true);
            UIBuild.Stretch(dim.rectTransform);

            // PopupAnimator tìm con tên "Card" để làm hiệu ứng bật.
            var card = UIBuild.Image(panel, "Card", theme.round, theme.card, new Vector2(860f, 860f)).rectTransform;
            UIBuild.Text(card, "Title", "Booster mới!", 76f, true, new Vector2(800f, 110f))
                .rectTransform.anchoredPosition = new Vector2(0f, 340f);

            // Icon trên nền tròn xanh, xoay nhẹ qua lại cho sinh động.
            var halo = UIBuild.Image(card, "Halo", theme.circle, theme.secondary, Vector2.one * 270f).rectTransform;
            halo.anchoredPosition = new Vector2(0f, 130f);
            var icon = UIBuild.Image(halo, "Icon", theme.BoosterIcon(_type), Color.white, Vector2.one * 210f);
            if (icon.sprite == null) icon.enabled = false;
            icon.gameObject.AddComponent<Breathe>();

            UIBuild.Text(card, "Name", ShopCatalog.BoosterName(_type), 64f, false, new Vector2(780f, 90f))
                .rectTransform.anchoredPosition = new Vector2(0f, -55f);
            UIBuild.Text(card, "Desc", ShopCatalog.BoosterDescription(_type), 42f, false, new Vector2(740f, 120f))
                .rectTransform.anchoredPosition = new Vector2(0f, -150f);
            var gift = UIBuild.Text(card, "Gift", "Tặng bạn 1 lượt miễn phí!", 40f, false, new Vector2(740f, 60f));
            gift.rectTransform.anchoredPosition = new Vector2(0f, -225f);
            gift.color = theme.success;

            UIBuild.Button(card, "TryButton", "Thử ngay", theme.primary, new Vector2(460f, 150f), OnTry)
                .GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -340f);
        }

        private void OnTry()
        {
            PopupAnimator.Hide(_popup);
            Destroy(_popup, 0.5f);
            GameManager.SetPaused(false);
            StartCoroutine(PointAtButton());
        }

        /// <summary>
        /// Hộp phụ không có nút ở thanh booster: bàn tay 3D chỉ vào hộp khoá đầu tiên trên hàng hộp.
        /// Xong khi người chơi mở hộp, hoặc sau <see cref="TryTimeout"/> giây.
        /// </summary>
        private IEnumerator PointAtLockedBox()
        {
            var boxes = FindAnyObjectByType<BoxQueue>();
            var box = boxes != null ? boxes.LockedBoxes.FirstOrDefault() : null;
            var overlay = TutorialOverlay.For();
            var pointer = WorldPointer.For();
            if (box == null || overlay == null || pointer == null) { Destroy(this); yield break; }

            const float BottomBubbleY = -560f;   // bong bóng ngay trên thanh booster, xa hàng hộp ở trên
            if (!_controller.CanUse(_type))
            {
                overlay.Show($"{ShopCatalog.BoosterDescription(_type)}", bubbleY: BottomBubbleY, seconds: 4f);
                pointer.PointAt(box.transform, 4f);
                Destroy(this, 4f);
                yield break;
            }

            overlay.Show("Chạm vào hộp có ổ khoá để mở!", bubbleY: BottomBubbleY);
            pointer.PointAt(box.transform, TryTimeout);
            _controller.Used += OnUsed;
            float until = Time.unscaledTime + TryTimeout;
            while (!_used && Time.unscaledTime < until && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                yield return null;
            _controller.Used -= OnUsed;
            overlay.Hide();
            pointer.Hide();
            Destroy(this);
        }

        private IEnumerator PointAtButton()
        {
            if (_type == BoosterType.ExtraBox) { yield return PointAtLockedBox(); yield break; }

            var button = FindObjectsByType<BoosterButtonUI>(FindObjectsSortMode.None).FirstOrDefault(b => b.Type == _type);
            var overlay = TutorialOverlay.For();
            if (button == null || overlay == null) { Destroy(this); yield break; }

            string name = ShopCatalog.BoosterName(_type);
            if (!_controller.CanUse(_type))
            {
                overlay.Show($"{ShopCatalog.BoosterDescription(_type)}\nBấm nút {name} khi cần nhé!", (RectTransform)button.transform, seconds: 4f);
                Destroy(this, 4f);
                yield break;
            }

            overlay.Show($"Bấm {name} để dùng thử!", (RectTransform)button.transform);
            _controller.Used += OnUsed;
            float until = Time.unscaledTime + TryTimeout;
            while (!_used && Time.unscaledTime < until && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                yield return null;
            _controller.Used -= OnUsed;
            overlay.Hide();
            Destroy(this);
        }

        private void OnUsed(BoosterType t)
        {
            if (t == _type) _used = true;
        }

        private void OnDestroy()
        {
            if (_controller != null) _controller.Used -= OnUsed;
        }
    }
}
