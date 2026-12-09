using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Khay chờ. Ốc nào không có hộp cùng màu đang mở thì nằm tạm ở đây.
    /// Khay đầy mà không ốc nào chuyển được sang hộp là thua.
    ///
    /// Khay chỉ giữ dữ liệu "ô nào đang có ốc nào". Việc quyết định ốc bay đi đâu nằm ở ScrewRouter.
    /// </summary>
    public class HoldingTray : MonoBehaviour
    {
        [Tooltip("Các ô của khay, xếp từ trái sang phải. Các ô sau baseCapacity là ô phụ (booster), ban đầu bị khoá (hiện dấu +).")]
        [SerializeField] private Transform[] slots = new Transform[6];

        [Tooltip("Số ô dùng được lúc bắt đầu level.")]
        [SerializeField] private int baseCapacity = 5;

        private Screw[] _occupants;
        private int _capacity;

        public int Capacity => _capacity;
        public bool CanAddSlot => _capacity < slots.Length;

        public int Count
        {
            get
            {
                int n = 0;
                foreach (var s in _occupants) if (s != null) n++;
                return n;
            }
        }

        public bool IsFull => Count >= Capacity;

        private void Awake()
        {
            _occupants = new Screw[slots.Length];
            _capacity = Mathf.Min(baseCapacity, slots.Length);
            for (int i = 0; i < slots.Length; i++)
                SetLocked(i, i >= _capacity);
        }

        // Ô khoá vẫn hiện (mờ, có dấu "+") để người chơi biết có thể mở thêm bằng booster.
        // Ô cũ chưa có TraySlotView thì quay về cách cũ: ẩn hẳn.
        private void SetLocked(int i, bool locked)
        {
            var view = slots[i].GetComponent<TraySlotView>();
            if (view != null) view.SetLocked(locked);
            else slots[i].gameObject.SetActive(!locked);
        }

        /// <summary>Booster "Thêm ô khay": mở thêm một ô phụ.</summary>
        public bool AddSlot()
        {
            if (!CanAddSlot) return false;
            SetLocked(_capacity, false);
            _capacity++;
            return true;
        }

        /// <summary>Lấy ô trống đầu tiên từ trái sang. Trả về null nếu khay đã đầy.</summary>
        public Transform Reserve(Screw screw)
        {
            for (int i = 0; i < _capacity; i++)
            {
                if (_occupants[i] == null)
                {
                    _occupants[i] = screw;
                    return slots[i];
                }
            }
            return null;
        }

        /// <summary>Bỏ ốc ra khỏi khay để nó bay sang hộp.</summary>
        public void Release(Screw screw)
        {
            int i = System.Array.IndexOf(_occupants, screw);
            if (i >= 0) _occupants[i] = null;
        }

        /// <summary>Danh sách các ốc đang nằm trong khay, xếp từ trái sang phải.</summary>
        public List<Screw> GetScrews()
        {
            var list = new List<Screw>();
            foreach (var s in _occupants) if (s != null) list.Add(s);
            return list;
        }
    }
}
