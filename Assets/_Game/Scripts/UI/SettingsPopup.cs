using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Popup Cài đặt dùng chung cho màn Home và màn chơi.
    /// Ba nút tròn có icon trên cùng một hàng: Âm thanh (gồm cả hiệu ứng hình ảnh VFX), Nhạc nền, Rung.
    /// Đọc/ghi qua <see cref="Settings"/>.
    /// Khi <see cref="inGame"/> = true (màn chơi): mở popup thì game tạm dừng, và có thêm nút Chơi lại / Về Menu.
    ///
    /// Script này nằm trên một object LUÔN bật; phần hiển thị là <see cref="panel"/> (bật/tắt khi mở/đóng).
    /// Nhờ vậy Awake chạy ngay khi vào scene và các nút được nối sẵn bằng code.
    /// </summary>
    public class SettingsPopup : MonoBehaviour
    {
        [Tooltip("Nền tối + thẻ popup. Tắt khi đóng.")]
        [SerializeField] private GameObject panel;
        [Tooltip("Bật ở màn chơi: tạm dừng khi mở, hiện nút Chơi lại / Về Menu.")]
        [SerializeField] private bool inGame;

        [Header("Nút tròn bật/tắt (con: Icon, Slash)")]
        [SerializeField] private Button soundToggle;      // âm thanh + VFX
        [SerializeField] private Button musicToggle;
        [SerializeField] private Button vibrationToggle;

        [Header("Nút khác")]
        [SerializeField] private Button openButton;     // nút bánh răng trên HUD
        [SerializeField] private Button closeButton;
        [SerializeField] private Button dimButton;      // bấm ra ngoài thẻ cũng đóng
        [SerializeField] private GameObject inGameRow;  // hàng chứa 2 nút dưới
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;


        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            panel.SetActive(false);
            if (inGameRow != null) inGameRow.SetActive(inGame);

            // Mỗi nút đảo giá trị tương ứng rồi vẽ lại.
            soundToggle.onClick.AddListener(() => { Settings.SetSoundAndVfx(!Settings.Sound); Refresh(); });
            musicToggle.onClick.AddListener(() => { Settings.Music = !Settings.Music; Refresh(); });
            vibrationToggle.onClick.AddListener(() =>
            {
                Settings.Vibration = !Settings.Vibration;
                Refresh();
                Haptics.Vibrate();   // vừa bật thì rung thử một cái
            });

            if (openButton != null) openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            if (dimButton != null) dimButton.onClick.AddListener(Close);

            if (inGame)
            {
                restartButton.onClick.AddListener(() => GameManager.Instance.Restart());
                homeButton.onClick.AddListener(() => GameManager.Instance.GoHome());
            }
        }

        public void Open()
        {
            Refresh();
            PopupAnimator.Show(panel);
            if (inGame) GameManager.SetPaused(true);
        }

        public void Close()
        {
            PopupAnimator.Hide(panel);
            if (inGame) GameManager.SetPaused(false);
        }

        private void Refresh()
        {
            Paint(soundToggle, Settings.Sound);
            Paint(musicToggle, Settings.Music);
            Paint(vibrationToggle, Settings.Vibration);
        }

        /// <summary>Bật: nền xanh, icon rõ. Tắt: nền xám, icon mờ, hiện gạch chéo.</summary>
        private static void Paint(Button toggle, bool on)
        {
            toggle.image.color = on ? UITheme.Current.success : UITheme.Current.neutral;

            var icon = toggle.transform.Find("Icon");
            if (icon != null) icon.GetComponent<Image>().color = new Color(1f, 1f, 1f, on ? 1f : 0.55f);

            var slash = toggle.transform.Find("Slash");
            if (slash != null) slash.gameObject.SetActive(!on);
        }
    }
}
