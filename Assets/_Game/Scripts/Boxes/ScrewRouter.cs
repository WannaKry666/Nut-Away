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

        [Tooltip("Giỏ ở góc phải (booster Chổi): một khay phụ, không tính vào điều kiện thua.")]
        [SerializeField] private HoldingTray basket;

        private int _flying;   // số ốc đang bay (tới hộp hoặc tới khay)

        /// <summary>Hàng hộp (ScrewInput dùng để biết người chơi có chạm vào hộp khoá không).</summary>
        public BoxQueue Boxes => boxes;

        /// <summary>Khay chờ (ô đếm ốc dùng để đứng ngang hàng với khay).</summary>
        public HoldingTray Tray => tray;

        /// <summary>Booster Búa đang bật: lần chạm tiếp theo vào một khối sẽ phá vỡ khối đó.</summary>
        public bool HammerArmed { get; set; }

        /// <summary>Phát ra khi Búa vừa phá vỡ một khối.</summary>
        public event System.Action HammerUsed;

        /// <summary>Một con ốc vừa được tháo khỏi vật thể (vào hộp hoặc khay).</summary>
        public event System.Action<Screw> Unscrewed;

        /// <summary>Một con ốc vừa được đưa vào khay chờ (hướng dẫn "khay chờ").</summary>
        public event System.Action<Screw> ScrewToTray;

        /// <summary>Người chơi chạm vào ốc đang bị che → ốc rung.</summary>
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

            if (screw.IsBlocked())
            {
                screw.Shake();
                BlockedTap?.Invoke(screw);
                return;
            }

            // Ưu tiên 1: có hộp cùng màu đang mở thì bay thẳng vào hộp.
            var box = boxes.FindOpenBox(screw.Color);
            if (box != null)
            {
                _flying++;
                screw.Unscrew(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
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
                Unscrewed?.Invoke(screw);
                ScrewToTray?.Invoke(screw);
                return;
            }

            // Khay đầy: không tháo được.
            screw.Shake();
        }

        /// <summary>
        /// Búa đang bật và người chơi chạm vào mảnh <paramref name="piece"/>: phá vỡ mảnh đó.
        /// Ốc trên mảnh ở lại chỗ cũ (gắn sang PuzzleObject). Trả về lỗi để hiện toast, hoặc null nếu đã phá.
        /// </summary>
        public string HammerPiece(Piece piece)
        {
            if (!HammerArmed || piece == null) return null;
            if (!piece.CanShatter) return "Không phá được khối này";

            var puzzle = FindAnyObjectByType<PuzzleObject>();
            piece.Shatter(puzzle != null ? puzzle.transform : null);
            ConsumeHammer();
            return null;
        }

        /// <summary>
        /// Booster Nam châm: hút ốc cùng màu vào <paramref name="box"/> cho tới khi hộp đầy.
        /// Lấy ốc trong khay trước (dọn khay), rồi tới ốc trên vật thể: ốc tháo được trước, ốc bị che sau
        /// (nam châm hút được cả ốc bị che). Trả về số ốc đã hút.
        /// </summary>
        public int Magnet(ScrewBox box)
        {
            int count = 0;
            foreach (var screw in MagnetCandidates(box))
            {
                if (!box.CanAccept(screw.Color)) break;
                _flying++;
                if (screw.IsRemoved)
                {
                    // Ốc đang nằm trong khay hoặc trong giỏ (Release không làm gì nếu ốc không ở đó).
                    tray.Release(screw);
                    if (basket != null) basket.Release(screw);
                    screw.MoveTo(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
                }
                else
                {
                    screw.Unscrew(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
                    Unscrewed?.Invoke(screw);
                }
                count++;
            }
            return count;
        }

        /// <summary>Còn ốc nào cùng màu hộp để hút không (kiểm tra nhanh, không dò vật lý: nút booster hỏi liên tục).</summary>
        public bool HasMagnetTarget(ScrewBox box)
        {
            if (box == null) return false;
            foreach (var s in HeldScrews()) if (s.Color == box.Color && !s.IsMoving) return true;
            foreach (var s in FindObjectsByType<Screw>(FindObjectsSortMode.None))
                if (!s.IsRemoved && !s.IsMoving && s.Color == box.Color) return true;
            return false;
        }

        /// <summary>Các ốc Nam châm sẽ hút cho hộp này, theo thứ tự ưu tiên (chưa giới hạn số lượng).</summary>
        public System.Collections.Generic.IEnumerable<Screw> MagnetCandidates(ScrewBox box)
        {
            if (box == null) yield break;
            foreach (var s in HeldScrews())
                if (s.Color == box.Color && !s.IsMoving) yield return s;

            var onBoard = new System.Collections.Generic.List<Screw>();
            foreach (var s in FindObjectsByType<Screw>(FindObjectsSortMode.None))
                if (!s.IsRemoved && !s.IsMoving && s.Color == box.Color) onBoard.Add(s);
            // Ốc tháo được trước, ốc bị che sau.
            onBoard.Sort((a, b) => a.IsBlocked().CompareTo(b.IsBlocked()));
            foreach (var s in onBoard) yield return s;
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

        /// <summary>Các ốc đang nằm chờ: trong khay trước, rồi trong giỏ (Hộp phụ dùng để chọn màu).</summary>
        public System.Collections.Generic.IEnumerable<Screw> HeldScrews()
        {
            foreach (var s in tray.GetScrews()) yield return s;
            if (basket == null) yield break;
            foreach (var s in basket.GetScrews()) yield return s;
        }

        /// <summary>Chuyển những ốc trong khay và trong giỏ có hộp cùng màu đang mở sang hộp đó.</summary>
        private void FlushTray()
        {
            Flush(tray);
            if (basket != null) Flush(basket);
        }

        private void Flush(HoldingTray holder)
        {
            foreach (var screw in holder.GetScrews())
            {
                if (screw.IsMoving) continue;   // ốc còn đang bay tới khay / giỏ

                var box = boxes.FindOpenBox(screw.Color);
                if (box == null) continue;

                holder.Release(screw);
                _flying++;
                screw.MoveTo(box.Reserve(), () => { _flying--; box.NotifyArrived(); });
            }
        }

        // ------- Booster Chổi: quét ốc trong khay vào giỏ -------

        /// <summary>Số ốc Chổi sẽ quét: ốc đã nằm yên trong khay (ốc còn đang bay tới khay thì chưa quét).</summary>
        private int SweepCount()
        {
            int n = 0;
            foreach (var s in tray.GetScrews()) if (!s.IsMoving) n++;
            return n;
        }

        /// <summary>Chổi dùng được: khay có ốc và giỏ còn đủ chỗ cho tất cả số ốc đó.</summary>
        public bool CanSweep
        {
            get
            {
                if (basket == null) return false;
                int n = SweepCount();
                return n > 0 && basket.Capacity - basket.Count >= n;
            }
        }

        /// <summary>Booster Chổi: mọi ốc nằm yên trong khay bay sang giỏ. Trả về số ốc đã quét.</summary>
        public int Sweep()
        {
            if (!CanSweep) return 0;
            int count = 0;
            foreach (var screw in tray.GetScrews())
            {
                if (screw.IsMoving) continue;
                var slot = basket.Reserve(screw);
                if (slot == null) break;
                tray.Release(screw);
                _flying++;
                // Tới giỏ rồi thì thử đổ vào hộp luôn (phòng khi vừa có hộp cùng màu mở ra trong lúc bay).
                screw.MoveTo(slot, () => { _flying--; FlushTray(); });
                count++;
            }
            return count;
        }
    }
}
