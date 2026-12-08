using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Popup Cài đặt dùng chung cho màn Home và màn chơi.
    /// Bốn nút gạt: Nhạc nền, Âm thanh (SFX), Rung, VFX — đọc/ghi qua <see cref="Settings"/>.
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

        [Header("Nút gạt (chữ con hiện BẬT/TẮT)")]
        [SerializeField] private Button musicToggle;
        [SerializeField] private Button soundToggle;
        [SerializeField] private Button vibrationToggle;
        [SerializeField] private Button vfxToggle;

        [Header("Nút khác")]
        [SerializeField] private Button openButton;     // nút bánh răng trên HUD
        [SerializeField] private Button closeButton;
        [SerializeField] private Button dimButton;      // bấm ra ngoài thẻ cũng đóng
        [SerializeField] private GameObject inGameRow;  // hàng chứa 2 nút dưới
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;

        [SerializeField] private Color onColor = new Color(0.36f, 0.75f, 0.45f);
        [SerializeField] private Color offColor = new Color(0.62f, 0.64f, 0.7f);

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            panel.SetActive(false);
            if (inGameRow != null) inGameRow.SetActive(inGame);

            // Mỗi nút gạt đảo giá trị tương ứng rồi vẽ lại.
            musicToggle.onClick.AddListener(() => { Settings.Music = !Settings.Music; Refresh(); });
            soundToggle.onClick.AddListener(() => { Settings.Sound = !Settings.Sound; Refresh(); });
            vibrationToggle.onClick.AddListener(() =>
            {
                Settings.Vibration = !Settings.Vibration;
                Refresh();
                Haptics.Vibrate();   // vừa bật thì rung thử một cái
            });
            vfxToggle.onClick.AddListener(() => { Settings.Vfx = !Settings.Vfx; Refresh(); });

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
            panel.SetActive(true);
            if (inGame) GameManager.SetPaused(true);
        }

        public void Close()
        {
            panel.SetActive(false);
            if (inGame) GameManager.SetPaused(false);
        }

        private void Refresh()
        {
            Paint(musicToggle, Settings.Music);
            Paint(soundToggle, Settings.Sound);
            Paint(vibrationToggle, Settings.Vibration);
            Paint(vfxToggle, Settings.Vfx);
        }

        private void Paint(Button toggle, bool on)
        {
            toggle.image.color = on ? onColor : offColor;
            toggle.GetComponentInChildren<TMP_Text>().text = on ? "BẬT" : "TẮT";
        }
    }
}
