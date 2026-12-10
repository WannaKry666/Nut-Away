using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Nhận thao tác chạm và gửi con ốc bị chạm cho ScrewRouter.
    /// ObjectRotator mới phân biệt được "chạm" và "kéo để xoay", nên ScrewInput chỉ nghe sự kiện Tapped của nó.
    /// </summary>
    public class ScrewInput : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        [Tooltip("Nơi quyết định ốc bay vào hộp hay vào khay.")]
        [SerializeField] private ScrewRouter router;

        [Tooltip("Bộ xoay vật thể, nó báo khi nào là một lần chạm.")]
        [SerializeField] private ObjectRotator rotator;

        private readonly RaycastHit[] _hits = new RaycastHit[32];

        /// <summary>Người chơi giữ tay lên một mảnh làm nó mờ đi (hướng dẫn "nhìn xuyên").</summary>
        public event System.Action<Piece> GhostShown;

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        // Mảnh đang được giữ tay để nhìn xuyên (null = không có).
        private Piece _ghost;

        private void OnEnable()
        {
            rotator.Tapped += HandleTap;
            rotator.Pressed += HandlePress;
            rotator.Released += HandleRelease;
        }

        private void OnDisable()
        {
            rotator.Tapped -= HandleTap;
            rotator.Pressed -= HandlePress;
            rotator.Released -= HandleRelease;
            HandleRelease();
        }

        /// <summary>
        /// Nhấn giữ lên một mảnh (không trúng ốc) → mảnh đó mờ đi để thấy các ốc bị che phía sau.
        /// Chỉ để nhìn: ốc phía sau vẫn không chạm được (PickScrew không đổi).
        /// </summary>
        private void HandlePress(Vector2 screenPos)
        {
            HandleRelease();
            if (GameManager.Paused) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            var ray = cam.ScreenPointToRay(screenPos);
            if (PickScrew(ray) != null) return;   // nhấn trúng ốc thì là tháo ốc, không làm mờ

            _ghost = PickPiece(ray);
            if (_ghost != null) { _ghost.SetSeeThrough(true); GhostShown?.Invoke(_ghost); }
        }

        private void HandleRelease()
        {
            if (_ghost != null) _ghost.SetSeeThrough(false);
            _ghost = null;
        }

        /// <summary>Mảnh gần camera nhất mà tia chạm (bỏ qua collider trigger của ốc và mảnh đã rơi).</summary>
        private Piece PickPiece(Ray ray)
        {
            int count = Physics.RaycastNonAlloc(ray, _hits, 200f, ~0, QueryTriggerInteraction.Ignore);
            Piece best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].distance >= bestDist) continue;
                var piece = _hits[i].collider.GetComponentInParent<Piece>();
                if (piece == null || piece.HasFallen) continue;
                best = piece;
                bestDist = _hits[i].distance;
            }
            return best;
        }

        private void HandleTap(Vector2 screenPos)
        {
            // Chỉ nhận thao tác khi đang chơi (đã thắng/thua thì thôi).
            if (GameManager.Paused) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            // Hộp nằm trước vật thể (gắn vào camera) nên xét trước: chạm trúng hộp khoá là mở hộp, không tháo ốc.
            if (router.Boxes != null && router.Boxes.TryTapLocked(cam, screenPos)) return;

            var ray = cam.ScreenPointToRay(screenPos);

            // Búa đang bật: chạm vào khối nào (kể cả chạm trúng đầu ốc nằm trên khối) là phá khối đó.
            if (router.HammerArmed)
            {
                var piece = PickPiece(ray);
                if (piece == null) return;   // chạm ra ngoài: Búa vẫn bật, chờ chạm lại
                string error = router.HammerPiece(piece);
                if (error != null)
                {
                    var ui = FindAnyObjectByType<GameUI>();
                    if (ui != null) ui.ShowToast(error);
                }
                return;
            }

            var screw = PickScrew(ray);
            if (screw != null) router.HandleTap(screw);
        }

        /// <summary>
        /// Con ốc gần camera nhất mà tia đi qua, nhưng chỉ khi nó không nằm sau một mảnh
        /// (ốc ở mặt sau của vật thể thì không chạm được, phải xoay ra trước).
        /// </summary>
        private Screw PickScrew(Ray ray)
        {
            // QueryTriggerInteraction.Collide: tia trúng được cả collider trigger (collider của ốc là trigger).
            int count = Physics.RaycastNonAlloc(ray, _hits, 200f, ~0, QueryTriggerInteraction.Collide);

            // Mặt mảnh gần nhất mà tia chạm. Bỏ qua mảnh đang lủng lẳng: nó không chặn đường rút ốc
            // (xem Screw.ScanPath), nên cũng không được che ốc khi chạm, nếu không ốc sẽ "rút được mà không chạm được".
            float nearestSolid = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider.isTrigger) continue;
                var piece = _hits[i].collider.GetComponentInParent<Piece>();
                if (piece != null && (piece.IsHanging || piece.HasFallen)) continue;   // mảnh đang rơi cũng không che
                nearestSolid = Mathf.Min(nearestSolid, _hits[i].distance);
            }

            Screw best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var screw = _hits[i].collider.GetComponent<Screw>();
                if (screw == null || _hits[i].distance >= bestDist) continue;
                // Cho phép lệch một chút vì đầu ốc nằm sát mặt mảnh.
                if (_hits[i].distance > nearestSolid + 0.15f) continue;
                best = screw;
                bestDist = _hits[i].distance;
            }
            return best;
        }
    }
}
