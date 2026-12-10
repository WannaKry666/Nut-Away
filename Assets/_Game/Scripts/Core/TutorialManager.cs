using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hướng dẫn cách chơi cho người mới. Mỗi mục chỉ hiện một lần (lưu bằng <see cref="Tutorials"/>):
    ///   tap_screw   (Level 1): bàn tay chỉ vào con ốc nên tháo, "Chạm vào ốc để tháo". Xong sau 2 ốc,
    ///                          rồi hiện gợi ý "kéo để xoay".
    ///   tray        (lần đầu có ốc vào khay): nền tối nhạt, chỉ vào con ốc trong khay, giải thích khay đầy là thua.
    ///                          Chạm để chơi tiếp.
    ///   blocked     (lần đầu chạm ốc bị che): bong bóng "tháo mảnh che trước".
    ///   see_through (ngay sau blocked): chỉ vào mảnh đang che, "nhấn giữ để nhìn xuyên". Xong khi người chơi
    ///                          giữ tay làm mảnh mờ đi, hoặc sau 8 giây.
    ///
    /// Không dựng sẵn trong scene: GameManager gắn component này lúc bắt đầu level (<see cref="Attach"/>).
    /// Lớp hiển thị dùng chung: <see cref="TutorialOverlay"/> (bong bóng chữ) và <see cref="WorldPointer"/> (bàn tay chỉ vật 3D).
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        public const string TapId = "tap_screw", TrayId = "tray", BlockedId = "blocked", SeeId = "see_through";

        private const float BottomBubbleY = -560f;   // bong bóng ngay trên thanh booster
        private const float TapTarget = 2;            // số ốc phải tháo để xong hướng dẫn chạm ốc

        private GameManager _gm;
        private ScrewRouter _router;
        private ScrewInput _input;
        private ObjectRotator _rotator;
        private BoxQueue _boxes;
        private HoldingTray _tray;
        private GameUI _ui;

        private bool _tapActive, _trayActive, _blockedActive, _ghostShown;
        private int _tapCount;

        private static TutorialOverlay Overlay => TutorialOverlay.For();
        private static WorldPointer Pointer => WorldPointer.For();

        /// <summary>GameManager gọi trong Start. levelIndex &lt; 0 (Test Play) thì không hướng dẫn gì.</summary>
        public static void Attach(GameManager gm, ScrewRouter router, ObjectRotator rotator, BoxQueue boxes, GameUI ui, int levelIndex)
        {
            if (levelIndex < 0) return;
            var m = gm.gameObject.AddComponent<TutorialManager>();
            m._gm = gm;
            m._router = router;
            m._rotator = rotator;
            m._boxes = boxes;
            m._ui = ui;
            m._input = FindAnyObjectByType<ScrewInput>();
            m._tray = FindAnyObjectByType<HoldingTray>();
            m.Begin(levelIndex);
        }

        private void Begin(int levelIndex)
        {
            _router.Unscrewed += OnUnscrewed;
            _router.ScrewToTray += OnScrewToTray;
            _router.BlockedTap += OnBlockedTap;
            if (_input != null) _input.GhostShown += OnGhostShown;
            _gm.StateChanged += OnStateChanged;

            if (levelIndex == 0)
            {
                if (!Tutorials.IsDone(TapId)) StartCoroutine(TapIntro());
                else ShowDragHint();
            }
        }

        private void OnDestroy()
        {
            if (_router != null)
            {
                _router.Unscrewed -= OnUnscrewed;
                _router.ScrewToTray -= OnScrewToTray;
                _router.BlockedTap -= OnBlockedTap;
            }
            if (_input != null) _input.GhostShown -= OnGhostShown;
            if (_gm != null) _gm.StateChanged -= OnStateChanged;
            if (_rotator != null) _rotator.DragStarted -= HideDragHint;
        }

        /// <summary>Thắng/thua thì dẹp mọi hướng dẫn đang hiện.</summary>
        private void OnStateChanged(GameState s)
        {
            if (s == GameState.Playing) return;
            StopAllCoroutines();
            Overlay?.Hide();
            Pointer?.Hide();
            _tapActive = false;
            if (_rotator != null) _rotator.DragStarted -= HideDragHint;
            _ui.ShowDragHint(false);
        }

        // ------------------------------------------------------------------
        // Chạm ốc (Level 1)
        // ------------------------------------------------------------------
        private IEnumerator TapIntro()
        {
            _tapActive = true;
            yield return new WaitForSecondsRealtime(1.0f);   // cho vật thể quay chào xong
            PointNextScrew("Chạm vào ốc để tháo.\nỐc sẽ bay vào hộp cùng màu!");
        }

        /// <summary>Xoay tới con ốc nên tháo (HintPicker), bàn tay chỉ vào nó, kèm bong bóng chữ.</summary>
        private void PointNextScrew(string text)
        {
            var s = HintPicker.Pick(_gm.CurrentLevel, _boxes, _tray);
            if (s == null) { FinishTap(); return; }
            _rotator.FaceDirection(s.Outward, 0.4f);
            StartCoroutine(ShowAfterFacing(text, s));

        }

        /// <summary>Đợi vật thể xoay xong (ốc đã đứng yên trên màn hình) rồi mới đặt bong bóng né khỏi ốc.</summary>
        private IEnumerator ShowAfterFacing(string text, Screw s)
        {
            float until = Time.unscaledTime + 0.6f;
            while (_rotator.IsFacing && Time.unscaledTime < until) yield return null;
            if (!_tapActive || s.IsRemoved) yield break;
            Overlay.Show(text, bubbleY: Overlay.BubbleYAvoiding(s.transform.position, BottomBubbleY));
            Pointer.Point(s, 60f);
        }

        private void OnUnscrewed(Screw s)
        {
            if (!_tapActive) return;
            _tapCount++;
            if (_tapCount >= TapTarget) FinishTap();
            else StartCoroutine(NextTap());
        }

        private IEnumerator NextTap()
        {
            Pointer.Hide();
            yield return new WaitForSecondsRealtime(0.35f);   // để ốc vừa tháo bay đi đã
            if (_tapActive) PointNextScrew("Tốt lắm! Tháo thêm một ốc nữa nào.");
        }

        private void FinishTap()
        {
            _tapActive = false;
            Tutorials.MarkDone(TapId);
            Overlay.Hide();
            Pointer.Hide();
            ShowDragHint();
        }

        private void ShowDragHint()
        {
            _ui.ShowDragHint(true);
            _rotator.DragStarted += HideDragHint;
        }

        private void HideDragHint()
        {
            _rotator.DragStarted -= HideDragHint;
            _ui.ShowDragHint(false);
        }

        // ------------------------------------------------------------------
        // Khay chờ
        // ------------------------------------------------------------------
        private void OnScrewToTray(Screw s)
        {
            if (_trayActive || Tutorials.IsDone(TrayId)) return;
            _trayActive = true;
            StartCoroutine(TrayTip(s));
        }

        private IEnumerator TrayTip(Screw s)
        {
            // Chờ ốc bay tới khay, và chờ hướng dẫn khác (nếu đang hiện) tắt đi.
            float giveUp = Time.unscaledTime + 10f;
            while ((s.IsMoving || Overlay.IsShowing) && Time.unscaledTime < giveUp) yield return null;
            if (_gm.State != GameState.Playing) yield break;

            Tutorials.MarkDone(TrayId);
            var overlay = Overlay;
            overlay.Show("Ốc chưa có hộp cùng màu sẽ nằm chờ ở khay.\nKhay đầy là thua đó!\n<size=80%>(Chạm để chơi tiếp)</size>",
                         block: true, bubbleY: -40f);
            Pointer.PointAt(s.transform, 60f);

            bool tapped = false;
            void OnTap() => tapped = true;
            overlay.Tapped += OnTap;
            while (!tapped && _gm.State == GameState.Playing) yield return null;
            overlay.Tapped -= OnTap;
            overlay.Hide();
            Pointer.Hide();
        }

        // ------------------------------------------------------------------
        // Ốc bị chặn → nhìn xuyên
        // ------------------------------------------------------------------
        private void OnBlockedTap(Screw s)
        {
            if (_blockedActive || _tapActive || Overlay.IsShowing) return;
            bool blockedDone = Tutorials.IsDone(BlockedId), seeDone = Tutorials.IsDone(SeeId);
            if (blockedDone && seeDone) return;
            _blockedActive = true;
            StartCoroutine(BlockedTip(s, blockedDone, seeDone));
        }

        private IEnumerator BlockedTip(Screw s, bool blockedDone, bool seeDone)
        {
            if (!blockedDone)
            {
                Tutorials.MarkDone(BlockedId);
                Overlay.Show("Ốc này đang bị mảnh khác chắn.\nTháo mảnh che trước nhé!", bubbleY: BottomBubbleY, seconds: 3f);
                yield return new WaitForSecondsRealtime(3f);
            }

            if (!seeDone && _gm.State == GameState.Playing && !s.IsRemoved)
            {
                var blockers = new List<Piece>();
                s.GetBlockers(blockers);
                var piece = blockers.Find(p => p != null && !p.HasFallen);
                if (piece != null)
                {
                    Tutorials.MarkDone(SeeId);
                    _ghostShown = false;
                    var center = piece.GetComponentInChildren<Renderer>().bounds.center;
                    Overlay.Show("Nhấn giữ ngón tay lên mảnh này\nđể nhìn xuyên qua nó.", bubbleY: Overlay.BubbleYAvoiding(center, BottomBubbleY));
                    Pointer.PointAt(piece.transform, 8f);
                    float until = Time.unscaledTime + 8f;
                    while (!_ghostShown && Time.unscaledTime < until && _gm.State == GameState.Playing) yield return null;
                    if (_ghostShown) yield return new WaitForSecondsRealtime(0.8f);   // cho thấy mảnh mờ đi đã
                    Overlay.Hide();
                    Pointer.Hide();
                }
            }
            _blockedActive = false;
        }

        private void OnGhostShown(Piece p) => _ghostShown = true;
    }
}
