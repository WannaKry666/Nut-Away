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
    /// Thắng thì mở khoá level kế tiếp (LevelProgress.Complete).
    ///
    /// Singleton "nhẹ": <c>GameManager.Instance</c> để script khác (ví dụ ScrewInput) hỏi trạng thái.
    /// Mỗi scene chỉ có một GameManager, và nó không tồn tại xuyên qua các scene.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>Đang mở popup Cài đặt: thời gian dừng, không nhận thao tác xoay/chạm.</summary>
        public static bool Paused { get; private set; }

        [SerializeField] private LevelDatabase database;
        [SerializeField] private LevelLoader loader;
        [SerializeField] private ShopCatalog catalog;

        [Tooltip("Vật thể 3D của level đang chơi (LevelLoader dựng các mảnh vào đây).")]
        [SerializeField] private PuzzleObject puzzle;

        [SerializeField] private BoxQueue boxes;
        [SerializeField] private ScrewRouter router;
        [SerializeField] private BoosterController boosters;
        [SerializeField] private GameUI ui;
        [SerializeField] private ObjectRotator rotator;

        [Tooltip("Tên scene màn Home (phải có trong Build Settings).")]
        [SerializeField] private string homeScene = "Home";

        public GameState State { get; private set; } = GameState.Playing;
        private bool _revived;   // đã hồi sinh trong màn này chưa (ảnh hưởng số sao)

        /// <summary>Phát ra mỗi khi trạng thái thay đổi.</summary>
        public event Action<GameState> StateChanged;

        /// <summary>Level đang chơi.</summary>
        public LevelData CurrentLevel { get; private set; }

        /// <summary>Số thứ tự (từ 0) của level đang chơi trong LevelDatabase; -1 khi đang Test Play.</summary>
        public int CurrentIndex { get; private set; } = -1;

        /// <summary>Đang chơi lại một level đã thắng từ trước (chọn lại ở màn Home). Khi đó không giới thiệu hay hướng dẫn gì.</summary>
        public bool IsReplay => CurrentIndex >= 0 && CurrentIndex < LevelProgress.CurrentIndex;

        private void Awake()
        {
            Instance = this;
            LevelProgress.SetLevelCount(database.levels.Count);

            // Dựng level ngay trong Awake để các script khác (ObjectRotator căn camera, BoosterController...)
            // thấy vật thể đã có sẵn khi tới lượt Start của chúng.
            if (LevelProgress.TestLevel != null) CurrentLevel = LevelProgress.TestLevel;
            else { CurrentIndex = LevelProgress.PlayingIndex; CurrentLevel = database.Get(CurrentIndex); }
            loader.Build(CurrentLevel, puzzle);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Paused) SetPaused(false);   // rời scene khi đang dừng thì trả lại thời gian bình thường
        }

        private void Start()
        {
            Music.Ensure();

            if (!CurrentLevel.Validate(out var msg))
                Debug.LogWarning($"Level {CurrentLevel.name} chưa hợp lệ:\n{msg}");

            ApplySkins();
            boxes.Begin(puzzle.BoxOrder);

            // Ô đếm "đã tháo / tổng số ốc" ở mép trái, ngay dưới khay chờ.
            ScrewCounterUI.Attach(ui, puzzle.transform, router.Tray != null ? router.Tray.transform : null);
            if (LevelProgress.TestLevel != null) ui.SetTitle($"Test: {CurrentLevel.name}");
            else ui.SetLevel(CurrentIndex + 1);

            // Chơi lại level đã qua: người chơi đã biết cách chơi rồi, bỏ hết giới thiệu và hướng dẫn.
            if (!IsReplay)
            {
                // Tới đúng level mở khoá một booster: popup giới thiệu + tặng 1 lượt (chỉ lần đầu).
                BoosterIntro.TryStart(boosters, CurrentIndex);

                // Hướng dẫn cách chơi (chạm ốc ở Level 1, khay chờ, ốc bị chặn, nhìn xuyên) và gợi ý "kéo để xoay".
                TutorialManager.Attach(this, router, rotator, boxes, ui, CurrentIndex);
            }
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
                if (CurrentIndex >= 0) LevelProgress.Complete(CurrentIndex);   // mở khoá level sau
                // Sao (chỉ để hiển thị, chưa lưu): thắng gọn 3 sao, phải hồi sinh mới qua thì 2 sao.
                int stars = _revived ? 2 : 3;
                // Xu và mở khoá level được tính ngay (thoát giữa chừng cũng không mất), còn popup thắng
                // chỉ hiện sau màn ăn mừng 3D: lắp lại mô hình, xoay khoe, vỡ tung (chạm để bỏ qua).
                CoinCounterUI.Hold(600f);         // ô xu đứng yên suốt màn ăn mừng; ShowWin đặt lại thời điểm chạy số
                Economy.AddCoins(reward);
                WinSequence.Play(this, loader, puzzle, rotator, ApplySkins, () =>
                {
                    ui.ShowWin(reward, stars);   // ô xu chạy số khi đồng xu đầu tiên bay tới
                    Sfx.Play(SfxType.Win);
                    Effects.Burst(puzzle.transform.position, Color.white, 80, 1.6f, multicolor: true);   // pháo giấy
                });
            }
            else if (s == GameState.Lost)
            {
                ui.ShowLose(ReviveText());
                Sfx.Play(SfxType.Lose);
                Effects.Shake(0.25f, 0.4f);
                Haptics.Vibrate();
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
            SetPaused(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void NextLevel()
        {
            // Level mới đã được mở khoá lúc thắng (LevelProgress.Complete), ở đây chỉ chọn chơi level kế tiếp.
            // Vừa thắng level cuối thì không còn level sau: về Home (bản đồ hiện mọi level đã xong).
            if (LevelProgress.TestLevel == null && LevelProgress.IsLast(CurrentIndex)) { GoHome(); return; }
            if (LevelProgress.TestLevel == null) LevelProgress.PlayIndex = CurrentIndex + 1;
            Restart();
        }

        /// <summary>Về màn Home.</summary>
        public void GoHome()
        {
            SetPaused(false);
            LevelProgress.TestLevel = null;
            SceneManager.LoadScene(homeScene);
        }

        /// <summary>Tạm dừng / chơi tiếp (popup Cài đặt gọi).</summary>
        public static void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Paused = false;

        /// <summary>Nút hồi sinh trên panel thua: dùng booster "Thêm ô khay" rồi chơi tiếp.</summary>
        public void Revive()
        {
            if (State != GameState.Lost) return;
            string error = boosters.TryUse(BoosterType.ExtraSlot);
            if (error != null) { ui.ShowToast(error); return; }
            ui.HideLose();
            _revived = true;
            SetState(GameState.Playing);
        }
    }
}
