using System;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Một hộp màu có 3 chỗ để ốc. Đủ 3 ốc thì hộp báo "đầy" để BoxQueue đưa nó ra ngoài.
    ///
    /// Có hai bộ đếm vì ốc mất một khoảng thời gian để bay tới hộp:
    ///   _reserved: số chỗ đã được hứa cho ốc (kể cả ốc còn đang bay).
    ///   _arrived : số ốc đã thật sự nằm trong hộp.
    /// Chỉ đếm _arrived thì hai ốc bấm liên tiếp có thể cùng nhắm vào một chỗ trống.
    /// Chỉ đếm _reserved thì hộp có thể rời đi trong lúc ốc cuối cùng vẫn đang bay.
    ///
    /// Cấu trúc prefab:
    ///   ScrewBox (script này)
    ///     └ Body   (hộp bo góc, tô đúng màu ốc)
    ///     └ Base   (đế bo góc bên dưới, cùng màu nhưng tối hơn)
    ///     └ Slot0, Slot1, Slot2 (điểm đặt ốc, xếp tam giác 1 trên 2 dưới, mỗi điểm có một lỗ tròn có gờ)
    /// </summary>
    public class ScrewBox : MonoBehaviour
    {
        [SerializeField] private ScrewColor color = ScrewColor.Red;
        [SerializeField] private Renderer bodyRenderer;
        [Tooltip("Đế hộp, tô cùng màu nhưng tối hơn (có thể để trống).")]
        [SerializeField] private Renderer baseRenderer;
        [SerializeField] private Transform[] slots = new Transform[3];

        private int _reserved;
        private int _arrived;

        /// <summary>Hộp đã nhận đủ ốc. BoxQueue lắng nghe sự kiện này.</summary>
        public event Action<ScrewBox> Full;

        public ScrewColor Color => color;
        public int Capacity => slots.Length;

        /// <summary>Hộp đang mở: đã vào đúng chỗ và chưa rời đi. BoxQueue bật/tắt cờ này.</summary>
        public bool IsOpen { get; set; }

        public bool CanAccept(ScrewColor c) => IsOpen && c == color && _reserved < Capacity;

        /// <summary>Gọi ngay sau khi Instantiate để gán màu cho hộp.</summary>
        public void Setup(ScrewColor c)
        {
            color = c;
            _reserved = 0;
            _arrived = 0;
            ApplyColor();
        }

        /// <summary>Giữ trước một chỗ trống và trả về điểm để ốc bay tới.</summary>
        public Transform Reserve()
        {
            if (_reserved >= Capacity) return null;
            return slots[_reserved++];
        }

        /// <summary>Ốc gọi khi đã bay tới nơi.</summary>
        public void NotifyArrived()
        {
            _arrived++;
            Sfx.Play(SfxType.Drop, 1f + 0.12f * (_arrived - 1));   // mỗi ốc sau kêu cao hơn một chút
            if (_arrived >= Capacity)
            {
                IsOpen = false;
                Sfx.Play(SfxType.BoxDone);
                Effects.Burst(transform.position, color.ToColor(), 16, transform.lossyScale.x);
                Full?.Invoke(this);
            }
        }

        private void Awake() => ApplyColor();
        private void OnValidate() => ApplyColor();

        private void ApplyColor()
        {
            // Thân hộp đúng màu ốc (kiểu đồ chơi: màu đậm, tươi). Ốc vẫn nổi vì nằm trong lỗ có gờ trắng.
            Tint(bodyRenderer, color.ToColor());
            Tint(baseRenderer, UnityEngine.Color.Lerp(color.ToColor(), UnityEngine.Color.black, 0.3f));
        }

        private static void Tint(Renderer r, UnityEngine.Color c)
        {
            if (r == null) return;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }
}
