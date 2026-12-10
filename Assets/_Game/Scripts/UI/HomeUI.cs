using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutAway
{
    /// <summary>
    /// Màn Home (Menu): nút Chơi (level mới nhất) và bản đồ lộ trình 3D (<see cref="LevelMap3D"/>, chạm nút level qua <see cref="MapCamera"/>).
    /// Cài đặt nằm trong <see cref="SettingsPopup"/> (nút bánh răng).
    /// Chọn level nào thì ghi vào LevelProgress.PlayIndex rồi nạp scene Game;
    /// GameManager bên scene Game đọc lại giá trị đó (biến static sống qua việc đổi scene).
    /// </summary>
    public class HomeUI : MonoBehaviour
    {
        [SerializeField] private string gameScene = "Game";
        [SerializeField] private TMP_Text playLabel;

        private void Start()
        {
            // LevelMap3D (Awake, chạy trước Start này) đã báo số level cho LevelProgress.
            playLabel.text = LevelProgress.AllCompleted
                ? $"Chơi lại  Level {LevelProgress.LevelCount}"
                : $"Chơi  Level {LevelProgress.CurrentIndex + 1}";
            Music.Ensure();

            // Nút Chơi "thở" nhẹ để gây chú ý (thêm bằng code nên không phải sửa scene).
            var playButton = playLabel.GetComponentInParent<UnityEngine.UI.Button>();
            if (playButton != null && playButton.GetComponent<Breathe>() == null)
                playButton.gameObject.AddComponent<Breathe>();
        }

        // ------- Nút Chơi gọi Play (nối trong Inspector), bản đồ gọi PlayLevel -------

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
    }
}
