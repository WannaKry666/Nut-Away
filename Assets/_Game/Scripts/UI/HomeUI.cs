using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Màn Home: nút Chơi (level mới nhất), bảng chọn level đã mở khoá, bật/tắt âm thanh.
    /// Chọn level nào thì ghi vào LevelProgress.PlayIndex rồi nạp scene Game;
    /// GameManager bên scene Game đọc lại giá trị đó (biến static sống qua việc đổi scene).
    /// </summary>
    public class HomeUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase database;
        [SerializeField] private string gameScene = "Game";

        [SerializeField] private TMP_Text playLabel;
        [SerializeField] private GameObject levelPanel;
        [SerializeField] private Transform levelGrid;
        [Tooltip("Nút mẫu (đang tắt) để nhân bản thành các nút level.")]
        [SerializeField] private Button levelButtonTemplate;
        [SerializeField] private TMP_Text soundLabel;

        [SerializeField] private Color doneColor = new Color(0.45f, 0.75f, 0.5f);
        [SerializeField] private Color currentColor = new Color(0.95f, 0.55f, 0.2f);
        [SerializeField] private Color lockedColor = new Color(0.55f, 0.58f, 0.65f, 0.6f);

        private void Start()
        {
            playLabel.text = $"Chơi  Level {LevelProgress.CurrentIndex + 1}";
            levelPanel.SetActive(false);
            levelButtonTemplate.gameObject.SetActive(false);
            BuildLevelGrid();
            RefreshSound();
        }

        private void BuildLevelGrid()
        {
            // Hiện mọi level trong database, và thêm các level "vòng lại" nếu người chơi đã đi quá số level có sẵn.
            int count = Mathf.Max(database.levels.Count, LevelProgress.CurrentIndex + 1);
            for (int i = 0; i < count; i++)
            {
                int index = i;   // biến riêng cho mỗi vòng lặp để lambda bên dưới không dùng chung một biến
                var button = Instantiate(levelButtonTemplate, levelGrid);
                button.gameObject.SetActive(true);
                button.name = $"Level_{i + 1}";
                button.GetComponentInChildren<TMP_Text>().text = (i + 1).ToString();

                bool unlocked = LevelProgress.IsUnlocked(i);
                button.interactable = unlocked;
                button.image.color = !unlocked ? lockedColor : i == LevelProgress.CurrentIndex ? currentColor : doneColor;
                if (unlocked) button.onClick.AddListener(() => PlayLevel(index));
            }
        }

        // ------- Các nút gọi những hàm dưới đây (nối trong Inspector) -------

        public void Play()
        {
            LevelProgress.PlayIndex = -1;   // level mới nhất
            SceneManager.LoadScene(gameScene);
        }

        public void PlayLevel(int index)
        {
            LevelProgress.PlayIndex = index;
            SceneManager.LoadScene(gameScene);
        }

        public void OpenLevels() => levelPanel.SetActive(true);
        public void CloseLevels() => levelPanel.SetActive(false);

        public void ToggleSound()
        {
            Sfx.Enabled = !Sfx.Enabled;
            RefreshSound();
            Sfx.Play(SfxType.Click);   // vừa bật lại thì nghe được ngay
        }

        private void RefreshSound() => soundLabel.text = Sfx.Enabled ? "Âm thanh: Bật" : "Âm thanh: Tắt";
    }
}
