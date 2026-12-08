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

        public int UnitPrice(BoosterType t) => catalog.boosterUnitPrice[(int)t];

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
            }
            RaiseChanged();
            return null;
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
