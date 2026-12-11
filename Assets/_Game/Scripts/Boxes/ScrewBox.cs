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
    ///     └ Body   (khối vuông bo tròn, tô đúng màu ốc)
    ///     └ Base   (khối tối màu lệch xuống phía sau, làm cạnh dưới dày)
    ///     └ Panel  (ô vuông sáng màu ở mặt trước)
    ///     └ Slot0, Slot1, Slot2 (điểm đặt ốc, xếp tam giác 1 trên 2 dưới, mỗi điểm có một lỗ tròn có gờ)
    /// </summary>
    public class ScrewBox : MonoBehaviour
    {
        [SerializeField] private ScrewColor color = ScrewColor.Red;
        [SerializeField] private Renderer bodyRenderer;
        [Tooltip("Đế hộp, tô cùng màu nhưng tối hơn (có thể để trống).")]
        [SerializeField] private Renderer baseRenderer;
        [Tooltip("Ô vuông sáng màu ở mặt trước, chứa 3 lỗ ốc (có thể để trống).")]
        [SerializeField] private Renderer panelRenderer;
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

        /// <summary>Hộp đang khoá (ô chưa mở): thân xám, không có lỗ ốc, ổ khoá ở mặt trước. Không nhận ốc.</summary>
        public void SetupLocked()
        {
            _locked = true;
            IsOpen = false;
            _reserved = Capacity;   // chắc chắn không nhận ốc
            Tint(bodyRenderer, new UnityEngine.Color(0.72f, 0.75f, 0.82f));
            Tint(baseRenderer, new UnityEngine.Color(0.5f, 0.53f, 0.6f));
            Tint(panelRenderer, new UnityEngine.Color(0.86f, 0.88f, 0.92f));
            foreach (var s in slots) if (s != null) s.gameObject.SetActive(false);

            var theme = UITheme.Current;
            var sprite = theme != null ? theme.lockIcon : null;
            if (sprite != null)
            {
                var icon = new GameObject("LockIcon", typeof(SpriteRenderer));
                icon.transform.SetParent(transform, false);
                // Ô sáng là đáy hốc lõm ở z ≈ -0.18 (tâm hốc ở y = 0.11); đặt nhích ra trước một chút để không bị lẫn vào mặt hộp.
                // Ổ khoá nằm nửa trên, nửa dưới dành cho dòng chữ (giá / số lượt / "Lv X").
                icon.transform.localPosition = new Vector3(0f, 0.22f, -0.2f);
                float size = 0.36f / Mathf.Max(sprite.bounds.size.y, 0.01f);
                icon.transform.localScale = Vector3.one * size;
                icon.GetComponent<SpriteRenderer>().sprite = sprite;
            }

            // Dòng chữ dưới ổ khoá. TextMeshPro (bản 3D, không phải bản UI) để nằm ngay trên mặt hộp.
            var label = new GameObject("LockLabel", typeof(RectTransform), typeof(TMPro.TextMeshPro));
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, -0.12f, -0.21f);
            _lockLabel = label.GetComponent<TMPro.TextMeshPro>();
            _lockLabel.rectTransform.sizeDelta = new Vector2(0.62f, 0.24f);
            _lockLabel.alignment = TMPro.TextAlignmentOptions.Center;
            _lockLabel.enableAutoSizing = true;
            _lockLabel.fontSizeMin = 0.5f;
            _lockLabel.fontSizeMax = 6f;
            _lockLabel.fontStyle = TMPro.FontStyles.Bold;
            _lockLabel.color = new UnityEngine.Color(0.28f, 0.31f, 0.4f);
            if (theme != null && theme.font != null) _lockLabel.font = theme.font;
            _lockLabel.text = "";
        }

        private TMPro.TextMeshPro _lockLabel;

        /// <summary>Hộp đang khoá (chưa mở bằng Hộp phụ).</summary>
        public bool IsLocked => _locked;

        /// <summary>Chữ dưới ổ khoá: số lượt Hộp phụ còn, giá xu, hoặc "Lv X" khi chưa tới level mở khoá.</summary>
        public void SetLockLabel(string text)
        {
            if (_lockLabel != null && _lockLabel.text != text) _lockLabel.text = text;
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

        private bool _locked;

        private void ApplyColor()
        {
            if (_locked) return;
            // Thân hộp đúng màu ốc (kiểu đồ chơi: màu đậm, tươi). Ốc vẫn nổi vì nằm trong lỗ có gờ trắng.
            Tint(bodyRenderer, color.ToColor());
            Tint(baseRenderer, UnityEngine.Color.Lerp(color.ToColor(), UnityEngine.Color.black, 0.3f));
            // Mặt trước trắng hơi xám, chỉ ánh chút màu thân; lỗ ốc là chấm tròn xám phẳng.
            Tint(panelRenderer, UnityEngine.Color.Lerp(color.ToColor(), PanelColor, 0.95f));
            foreach (var s in slots)
            {
                var well = s != null ? s.Find("Well") : null;
                if (well != null) Tint(well.GetComponent<Renderer>(), HoleColor);
            }
        }

        private static readonly UnityEngine.Color HoleColor = new UnityEngine.Color(0.44f, 0.46f, 0.49f);
        private static readonly UnityEngine.Color PanelColor = new UnityEngine.Color(0.92f, 0.93f, 0.94f);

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
