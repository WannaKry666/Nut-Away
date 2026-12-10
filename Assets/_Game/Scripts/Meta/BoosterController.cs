using System;
using System.Linq;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Dùng booster trong màn chơi. Hết booster thì tự mua 1 cái bằng xu (giá trong ShopCatalog).
    ///
    ///   ExtraSlot : thêm 1 ô khay, mỗi level dùng 1 lần. Cũng dùng để "hồi sinh" khi thua.
    ///   Hammer    : bật/tắt Búa. Booster chỉ bị trừ khi Búa thật sự tháo một ốc bị che.
    ///   ExtraBox  : mở một hộp phụ cho màu đang cần nhất.
    ///   Hint      : xoay vật thể tới ốc nên tháo tiếp (theo lời giải của Solver), ốc nhấp nháy và có bàn tay chỉ.
    /// </summary>
    public class BoosterController : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;
        [SerializeField] private HoldingTray tray;
        [SerializeField] private BoxQueue boxes;
        [SerializeField] private ScrewRouter router;

        /// <summary>Trạng thái booster thay đổi (Búa bật/tắt, đã dùng ô phụ...). UI lắng nghe để vẽ lại.</summary>
        public event Action Changed;

        public bool HammerArmed => router.HammerArmed;

        public int UnitPrice(BoosterType t) => catalog.UnitPrice(t);

        public ShopCatalog Catalog => catalog;

        /// <summary>Booster vừa được dùng thành công (popup giới thiệu booster chờ sự kiện này).</summary>
        public event Action<BoosterType> Used;

        private void OnEnable()
        {
            router.HammerUsed += OnHammerUsed;
            Economy.BoostersChanged += RaiseChanged;
        }

        private void OnDisable()
        {
            router.HammerUsed -= OnHammerUsed;
            Economy.BoostersChanged -= RaiseChanged;
        }

        private void RaiseChanged() => Changed?.Invoke();

        /// <summary>Booster này có dùng được lúc này không (chưa tính chuyện đủ xu).</summary>
        public bool CanUse(BoosterType t)
        {
            switch (t)
            {
                case BoosterType.ExtraSlot: return tray.CanAddSlot;
                case BoosterType.Hammer:    return true;
                case BoosterType.ExtraBox:  return boxes.CanAddExtraBox && PickExtraBoxColor().HasValue;
                case BoosterType.Hint:      return true;   // có ốc để gợi ý không thì TryUse mới tìm (tìm tốn vài phép dò vật lý)
                default: return false;
            }
        }

        /// <summary>
        /// Người chơi bấm nút booster. Trả về thông báo lỗi để UI hiện lên, hoặc null nếu thành công.
        /// </summary>
        public string TryUse(BoosterType t)
        {
            // Búa đang bật thì bấm lần nữa là tắt (chưa bị trừ gì).
            if (t == BoosterType.Hammer && router.HammerArmed)
            {
                router.HammerArmed = false;
                RaiseChanged();
                return null;
            }

            if (!CanUse(t)) return "Không dùng được lúc này";

            // Gợi ý: tìm ốc trước, không có nước nào thì báo luôn (không trừ booster, không mua).
            Screw hintScrew = null;
            if (t == BoosterType.Hint)
            {
                var pointer = WorldPointer.For();
                // Vẫn đang chỉ một ốc chưa tháo → chỉ xoay lại cho thấy, không tính thêm lượt.
                if (_hinted != null && !_hinted.IsRemoved && pointer != null && pointer.IsPointing(_hinted))
                {
                    ShowHint(_hinted);
                    return null;
                }
                var level = GameManager.Instance != null ? GameManager.Instance.CurrentLevel : null;
                hintScrew = HintPicker.Pick(level, boxes, tray);
                if (hintScrew == null) return "Không có gợi ý lúc này";
            }

            // Hết booster thì mua 1 cái.
            if (Economy.GetBoosters(t) <= 0)
            {
                if (!Economy.TrySpend(UnitPrice(t))) return "Không đủ xu";
                Economy.AddBoosters(t, 1);
            }

            switch (t)
            {
                case BoosterType.ExtraSlot:
                    Economy.TryConsumeBooster(t);
                    tray.AddSlot();
                    break;

                case BoosterType.Hammer:
                    router.HammerArmed = true;   // trừ booster khi Búa thật sự được dùng (OnHammerUsed)
                    break;

                case BoosterType.ExtraBox:
                    var color = PickExtraBoxColor().Value;
                    if (!boxes.TryAddExtraBox(color)) return "Không dùng được lúc này";
                    Economy.TryConsumeBooster(t);
                    break;

                case BoosterType.Hint:
                    Economy.TryConsumeBooster(t);
                    ShowHint(hintScrew);
                    break;
            }
            RaiseChanged();
            Used?.Invoke(t);
            return null;
        }

        /// <summary>Thời gian (giây) bàn tay chỉ và ốc nhấp nháy sau mỗi lần Gợi ý.</summary>
        private const float HintDuration = 6f;
        private Screw _hinted;

        /// <summary>Xoay vật thể cho ốc quay về phía camera, ốc nhấp nháy, bàn tay chỉ vào.</summary>
        private void ShowHint(Screw screw)
        {
            if (_hinted != null && _hinted != screw) _hinted.StopHighlight();
            _hinted = screw;
            if (ObjectRotator.Current != null) ObjectRotator.Current.FaceDirection(screw.Outward, 0.5f);
            screw.Highlight(HintDuration);
            WorldPointer.For()?.Point(screw, HintDuration);
        }

        private void OnHammerUsed()
        {
            Economy.TryConsumeBooster(BoosterType.Hammer);
            RaiseChanged();
        }

        /// <summary>
        /// Chọn màu cho hộp phụ:
        ///   1. Màu có nhiều ốc nhất trong khay (giúp dọn khay ngay).
        ///   2. Nếu khay trống: màu có nhiều ốc đang tháo được trên bàn mà chưa có hộp mở.
        /// Màu được chọn phải còn hộp chưa xuất hiện trong hàng đợi.
        /// </summary>
        private ScrewColor? PickExtraBoxColor()
        {
            var fromTray = tray.GetScrews()
                .Where(s => boxes.HasQueued(s.Color) && boxes.FindOpenBox(s.Color) == null)
                .GroupBy(s => s.Color)
                .OrderByDescending(g => g.Count())
                .Select(g => (ScrewColor?)g.Key)
                .FirstOrDefault();
            if (fromTray.HasValue) return fromTray;

            return FindObjectsByType<Screw>(FindObjectsSortMode.None)
                .Where(s => !s.IsRemoved && !s.IsBlocked() && boxes.HasQueued(s.Color) && boxes.FindOpenBox(s.Color) == null)
                .GroupBy(s => s.Color)
                .OrderByDescending(g => g.Count())
                .Select(g => (ScrewColor?)g.Key)
                .FirstOrDefault();
        }
    }
}
