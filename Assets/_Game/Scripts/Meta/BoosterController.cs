using System;
using System.Linq;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Dùng booster trong màn chơi. Hết booster thì tự mua 1 cái bằng xu (giá trong ShopCatalog).
    ///
    ///   ExtraSlot : thêm 1 ô khay, mỗi level dùng 1 lần. Cũng dùng để "hồi sinh" khi thua.
    ///   Hammer    : bật/tắt Búa. Booster chỉ bị trừ khi Búa thật sự phá vỡ một khối.
    ///   ExtraBox  : chạm vào hộp khoá trên hàng hộp để mở ô đó; hộp đầu tiên vào ô là màu đang cần nhất.
    ///   Magnet    : hút ốc cùng màu (cả ốc bị che, cả ốc trong khay) vào hộp đang mở bên trái cho tới khi đầy.
    ///   Broom     : quét hết ốc trong khay vào Hộp đồ nghề ở góc phải (7 ô, tự đổ ốc vào hộp cùng màu khi hộp mở).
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
            boxes.LockedBoxTapped += OnLockedBoxTapped;
            boxes.LockedChanged += RefreshLockLabels;
            RefreshLockLabels();
        }

        private void OnDisable()
        {
            router.HammerUsed -= OnHammerUsed;
            Economy.BoostersChanged -= RaiseChanged;
            boxes.LockedBoxTapped -= OnLockedBoxTapped;
            boxes.LockedChanged -= RefreshLockLabels;
        }

        private void RaiseChanged()
        {
            RefreshLockLabels();
            Changed?.Invoke();
        }

        // ------- Hộp phụ: chạm vào hộp khoá trên hàng hộp để mở (không còn nút ở thanh booster) -------

        /// <summary>Chữ trên hộp khoá: "Lv X" khi chưa mở khoá booster, số lượt còn, hoặc giá xu khi đã hết lượt.</summary>
        private void RefreshLockLabels()
        {
            const BoosterType t = BoosterType.ExtraBox;
            int have = Economy.GetBoosters(t);
            string text = !catalog.IsUnlocked(t) ? $"Lv {catalog.UnlockLevel(t)}"
                        : have > 0 ? $"x{have}"
                        : $"{UnitPrice(t)} xu";
            foreach (var box in boxes.LockedBoxes) box.SetLockLabel(text);
        }

        /// <summary>Người chơi chạm vào hộp khoá ở ô <paramref name="slot"/>.</summary>
        private void OnLockedBoxTapped(int slot)
        {
            if (GameManager.Paused) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            string error = !catalog.IsUnlocked(BoosterType.ExtraBox)
                ? $"Mở ở Level {catalog.UnlockLevel(BoosterType.ExtraBox)}"
                : TryUse(BoosterType.ExtraBox, slot);
            if (error == null) return;

            var ui = FindAnyObjectByType<GameUI>();
            if (ui != null) ui.ShowToast(error);
            Sfx.Play(SfxType.Tray, 0.7f);
            foreach (var box in boxes.LockedBoxes)
                UITween.Punch(box.transform, 0.08f, 0.25f, box.transform.localScale);
        }

        /// <summary>Booster này có dùng được lúc này không (chưa tính chuyện đủ xu).</summary>
        public bool CanUse(BoosterType t)
        {
            switch (t)
            {
                case BoosterType.ExtraSlot: return tray.CanAddSlot;
                case BoosterType.Hammer:    return true;
                case BoosterType.ExtraBox:  return boxes.CanAddExtraBox && PickExtraBoxColor().HasValue;
                case BoosterType.Magnet:
                    var box = boxes.LeftmostOpenBox();
                    return box != null && router.HasMagnetTarget(box);
                case BoosterType.Broom:     return router.CanSweep;
                default: return false;
            }
        }

        /// <summary>
        /// Người chơi bấm nút booster. Trả về thông báo lỗi để UI hiện lên, hoặc null nếu thành công.
        /// <paramref name="boxSlot"/>: chỉ dùng cho Hộp phụ, ô khoá được chạm (-1 = ô khoá đầu tiên từ trái).
        /// </summary>
        public string TryUse(BoosterType t, int boxSlot = -1)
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
                    router.HammerArmed = true;   // trừ booster khi Búa thật sự phá một khối (OnHammerUsed)
                    break;

                case BoosterType.ExtraBox:
                    var color = PickExtraBoxColor().Value;
                    if (!boxes.TryAddExtraBox(color, boxSlot)) return "Không dùng được lúc này";
                    Economy.TryConsumeBooster(t);
                    break;

                case BoosterType.Magnet:
                    var target = boxes.LeftmostOpenBox();
                    if (router.Magnet(target) == 0) return "Không dùng được lúc này";
                    Economy.TryConsumeBooster(t);
                    Sfx.Play(SfxType.Hammer, 1.5f);
                    Effects.Burst(target.transform.position, target.Color.ToColor(), 24, target.transform.lossyScale.x);
                    Haptics.Vibrate();
                    break;

                case BoosterType.Broom:
                    if (router.Sweep() == 0) return "Không dùng được lúc này";
                    Economy.TryConsumeBooster(t);
                    Sfx.Play(SfxType.Tray, 0.8f);
                    Haptics.Vibrate();
                    break;
            }
            RaiseChanged();
            Used?.Invoke(t);
            return null;
        }

        private void OnHammerUsed()
        {
            Economy.TryConsumeBooster(BoosterType.Hammer);
            RaiseChanged();
        }

        /// <summary>
        /// Chọn màu cho hộp phụ:
        ///   1. Màu có nhiều ốc nhất trong khay và giỏ (giúp dọn khay ngay).
        ///   2. Nếu khay trống: màu có nhiều ốc đang tháo được trên bàn mà chưa có hộp mở.
        /// Màu được chọn phải còn hộp chưa xuất hiện trong hàng đợi.
        /// </summary>
        private ScrewColor? PickExtraBoxColor()
        {
            var fromTray = router.HeldScrews()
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
