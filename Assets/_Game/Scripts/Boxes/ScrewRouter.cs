using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// "Người điều phối": quyết định con ốc vừa tháo sẽ bay vào hộp hay vào khay.
    ///
    /// Các hệ thống được tách riêng:
    ///   Screw       → chỉ biết tự di chuyển tới một điểm (Transform) rồi báo "đã tới".
    ///   ScrewBox    → chỉ biết đếm chỗ trống.
    ///   HoldingTray → chỉ biết ô nào đang có ốc nào.
    ///   ScrewRouter → nối các hệ thống trên lại với nhau.
    ///   GameManager → hỏi ScrewRouter "có bị kẹt chưa?" để quyết định thua.
    /// </summary>
    public class ScrewRouter : MonoBehaviour
    {
        [SerializeField] private BoxQueue boxes;
        [SerializeField] private HoldingTray tray;

        private int _flying;   // số ốc đang bay (tới hộp hoặc tới khay)

        /// <summary>Booster Búa đang bật: lần chạm tiếp theo tháo được cả ốc bị che.</summary>
        public bool HammerArmed { get; set; }

        /// <summary>Phát ra khi Búa vừa được dùng để tháo một ốc bị che.</summary>
        public event System.Action HammerUsed;

        /// <summary>Một con ốc vừa được tháo khỏi vật thể (vào hộp hoặc khay).</summary>
        public event System.Action<Screw> Unscrewed;

        /// <summary>Một con ốc vừa được đưa vào khay chờ (hướng dẫn "khay chờ").</summary>
        public event System.Action<Screw> ScrewToTray;

        /// <summary>Người chơi chạm vào ốc đang bị che (không có Búa) → ốc rung.</summary>
        public event System.Action<Screw> BlockedTap;

        /// <summary>Số ốc nhiều nhất từng nằm trong khay cùng lúc (dùng để tính thưởng).</summary>
        public int MaxTrayUsed { get; private set; }

        private void OnEnable()  => boxes.BoxOpened += OnBoxOpened;
        private void OnDisable() => boxes.BoxOpened -= OnBoxOpened;

        /// <summary>
        /// Kẹt = thua: khay đầy, không có ốc nào đang bay, không có hộp nào đang vào/ra,
        /// và không ốc nào trong khay chuyển sang hộp được.
        /// Phải chờ mọi thứ đứng yên, vì có thể sắp có hộp mới mở ra và cứu được khay.
        /// </summary>
        public bool IsStuck
        {
            get
            {
                if (!tray.IsFull || _flying > 0 || boxes.IsBusy) return false;
                foreach (var s in tray.GetScrews())
                    if (boxes.FindOpenBox(s.Color) != null) return false;
                return true;
            }
        }

        /// <summary>ScrewInput gọi hàm này khi người chơi chạm vào một con ốc.</summary>
        public void HandleTap(Screw screw)
        {
            if (screw.IsRemoved || screw.IsMoving) return;

            bool usingHammer = false;
            if (screw.IsBlocked())
            {
                if (!HammerArmed)
                {
                    screw.Shake();
                    BlockedTap?.Invoke(screw);
                    return;
                }
                usingHammer = true;
            }

            // Ưu tiên 1: có hộp cùng màu đang mở thì bay thẳng vào hộp.
            var box = boxes.FindOpenBox(screw.Color);
            if (box != null)
            {
                _flying++;
                screw.Unscrew(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
                if (usingHammer) ConsumeHammer();
                Unscrewed?.Invoke(screw);
                return;
            }

            // Ưu tiên 2: còn ô trống thì vào khay chờ.
            var slot = tray.Reserve(screw);
            if (slot != null)
            {
                MaxTrayUsed = Mathf.Max(MaxTrayUsed, tray.Count);
                _flying++;
                screw.Unscrew(slot, () => { _flying--; Sfx.Play(SfxType.Tray); FlushTray(); });
                if (usingHammer) ConsumeHammer();
                Unscrewed?.Invoke(screw);
                ScrewToTray?.Invoke(screw);
                return;
            }

            // Khay đầy: không tháo được.
            screw.Shake();
        }

        private void ConsumeHammer()
        {
            HammerArmed = false;
            Sfx.Play(SfxType.Hammer);
            Effects.Shake(0.12f, 0.2f);
            Haptics.Vibrate();
            HammerUsed?.Invoke();
        }

        private void OnBoxOpened(ScrewBox box) => FlushTray();

        /// <summary>Chuyển những ốc trong khay có hộp cùng màu đang mở sang hộp đó.</summary>
        private void FlushTray()
        {
            foreach (var screw in tray.GetScrews())
            {
                if (screw.IsMoving) continue;   // ốc còn đang bay tới khay

                var box = boxes.FindOpenBox(screw.Color);
                if (box == null) continue;

                tray.Release(screw);
                _flying++;
                screw.MoveTo(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
            }
        }
    }
}
