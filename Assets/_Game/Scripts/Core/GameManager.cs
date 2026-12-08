using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutAway
{
    public enum GameState
    {
        Playing,
        Won,
        Lost,
    }

    /// <summary>
    /// Quản lý trạng thái ván chơi (state machine đơn giản):
    ///   Playing → Won
    ///   Playing → Lost → (hồi sinh bằng booster Thêm ô khay) → Playing
    /// Muốn chơi lại từ đầu thì tải lại scene.
    ///
    /// Singleton "nhẹ": <c>GameManager.Instance</c> để script khác (ví dụ ScrewInput) hỏi trạng thái.
    /// Mỗi scene chỉ có một GameManager, và nó không tồn tại xuyên qua các scene.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private LevelDatabase database;
        [SerializeField] private LevelLoader loader;
        [SerializeField] private ShopCatalog catalog;

        [Tooltip("Vật thể 3D của level đang chơi (LevelLoader dựng các mảnh vào đây).")]
        [SerializeField] private PuzzleObject puzzle;

        [SerializeField] private BoxQueue boxes;
        [SerializeField] private ScrewRouter router;
        [SerializeField] private BoosterController boosters;
        [SerializeField] private GameUI ui;

        public GameState State { get; private set; } = GameState.Playing;

        /// <summary>Phát ra mỗi khi trạng thái thay đổi.</summary>
        public event Action<GameState> StateChanged;

        /// <summary>Level đang chơi.</summary>
        public LevelData CurrentLevel { get; private set; }

        private void Awake()
        {
            Instance = this;

            // Dựng level ngay trong Awake để các script khác (ObjectRotator căn camera, BoosterController...)
            // thấy vật thể đã có sẵn khi tới lượt Start của chúng.
            CurrentLevel = LevelProgress.TestLevel != null ? LevelProgress.TestLevel : database.Get(LevelProgress.CurrentIndex);
            loader.Build(CurrentLevel, puzzle);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (!CurrentLevel.Validate(out var msg))
                Debug.LogWarning($"Level {CurrentLevel.name} chưa hợp lệ:\n{msg}");

            ApplySkins();
            boxes.Begin(puzzle.BoxOrder);
            if (LevelProgress.TestLevel != null) ui.SetTitle($"Test: {CurrentLevel.name}");
            else ui.SetLevel(LevelProgress.CurrentIndex + 1);
        }

        private void OnEnable()
        {
            boxes.AllBoxesDone += OnAllBoxesDone;
            Economy.ItemsChanged += ApplySkins;   // đổi skin trong Shop thì thấy ngay
        }

        private void OnDisable()
        {
            boxes.AllBoxesDone -= OnAllBoxesDone;
            Economy.ItemsChanged -= ApplySkins;
        }

        private void ApplySkins()
        {
            var screwSkin = catalog.EquippedSkin(SkinTarget.Screw);
            var pieceSkin = catalog.EquippedSkin(SkinTarget.Piece);
            PuzzleObject.ApplySkins(screwSkin != null ? screwSkin.material : null,
                                    pieceSkin != null ? pieceSkin.material : null);
        }

        // Kiểm tra thua ở cuối mỗi frame, sau khi mọi Update và coroutine đã chạy xong.
        // Kiểm tra liên tục như vậy đơn giản hơn so với phải tìm đúng mọi thời điểm có thể bị kẹt.
        private void LateUpdate()
        {
            if (State == GameState.Playing && router.IsStuck)
                SetState(GameState.Lost);
        }

        private void OnAllBoxesDone()
        {
            if (State == GameState.Playing)
                SetState(GameState.Won);
        }

        private void SetState(GameState s)
        {
            State = s;
            Debug.Log($"[GameManager] {s}");
            StateChanged?.Invoke(s);

            if (s == GameState.Won)
            {
                int reward = catalog.winReward + (router.MaxTrayUsed == 0 ? catalog.noTrayBonus : 0);
                Economy.AddCoins(reward);
                ui.ShowWin(reward);
            }
            else if (s == GameState.Lost)
            {
                ui.ShowLose(ReviveText());
            }
        }

        /// <summary>Chữ trên nút hồi sinh, hoặc null nếu không hồi sinh được (đã dùng ô phụ).</summary>
        private string ReviveText()
        {
            if (!boosters.CanUse(BoosterType.ExtraSlot)) return null;
            int have = Economy.GetBoosters(BoosterType.ExtraSlot);
            return have > 0 ? $"+1 ô khay (còn {have})" : $"+1 ô khay ({boosters.UnitPrice(BoosterType.ExtraSlot)} xu)";
        }

        // ------- Các nút UI gọi những hàm public dưới đây -------

        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void NextLevel()
        {
            if (LevelProgress.TestLevel == null)
                LevelProgress.CurrentIndex++;   // lưu lại, tắt game mở lại vẫn ở level mới
            Restart();
        }

        /// <summary>Nút hồi sinh trên panel thua: dùng booster "Thêm ô khay" rồi chơi tiếp.</summary>
        public void Revive()
        {
            if (State != GameState.Lost) return;
            string error = boosters.TryUse(BoosterType.ExtraSlot);
            if (error != null) { ui.ShowToast(error); return; }
            ui.HideLose();
            SetState(GameState.Playing);
        }
    }
}
