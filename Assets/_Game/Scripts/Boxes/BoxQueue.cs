using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hàng đợi hộp. Luôn có tối đa <c>anchors.Length</c> hộp đang mở (mặc định 2).
    /// Hộp nào đầy thì bay lên khỏi màn hình, rồi hộp kế tiếp trong hàng đợi trượt xuống thế chỗ.
    ///
    /// Ngoài ra còn một chỗ cho "hộp phụ" (booster): hộp phụ lấy trước một hộp cùng màu ở phía sau hàng đợi,
    /// nên tổng số hộp vẫn khớp với tổng số ốc.
    /// </summary>
    public class BoxQueue : MonoBehaviour
    {
        [Tooltip("Prefab hộp.")]
        [SerializeField] private ScrewBox boxPrefab;

        [Tooltip("Vị trí của các hộp đang mở.")]
        [SerializeField] private Transform[] anchors = new Transform[2];

        [Tooltip("Vị trí hộp phụ (booster).")]
        [SerializeField] private Transform extraAnchor;

        [Tooltip("Hộp bay vào/ra từ độ cao này (tính từ anchor).")]
        [SerializeField] private float offscreenOffset = 4f;

        [SerializeField] private float moveTime = 0.35f;

        // Thứ tự màu của các hộp, lấy từ PuzzleObject qua Begin().
        private List<ScrewColor> queue = new List<ScrewColor>();

        private ScrewBox[] _activeArr;       // hộp ở mỗi chỗ (null nếu trống); phần tử cuối là chỗ hộp phụ

        // Tạo mảng ở lần dùng đầu tiên ("lazy init"). Không tạo trong Awake vì script khác (ví dụ UI)
        // có thể hỏi BoxQueue trong OnEnable của chúng, mà Unity không đảm bảo Awake của BoxQueue chạy trước.
        private ScrewBox[] _active => _activeArr ??= new ScrewBox[anchors.Length + 1];
        private int _nextIndex;              // vị trí tiếp theo trong queue
        private int _inTransit;              // số hộp đang bay vào/ra

        private int ExtraIndex => anchors.Length;

        /// <summary>Có hộp đang bay vào hoặc bay ra. Khi đó chưa thể kết luận thua.</summary>
        public bool IsBusy => _inTransit > 0;

        /// <summary>Một hộp vừa vào đúng chỗ và sẵn sàng nhận ốc.</summary>
        public event Action<ScrewBox> BoxOpened;

        /// <summary>Tất cả hộp đã đầy và không còn hộp nào trong hàng đợi.</summary>
        public event Action AllBoxesDone;

        /// <summary>Số hộp còn lại, gồm hộp đang ở trên màn hình và hộp trong hàng đợi.</summary>
        public int RemainingBoxes
        {
            get
            {
                int n = queue.Count - _nextIndex;
                foreach (var b in _active) if (b != null) n++;
                return n;
            }
        }

        /// <summary>GameManager gọi khi bắt đầu level, truyền vào thứ tự hộp của level.</summary>
        public void Begin(IEnumerable<ScrewColor> order)
        {
            queue = new List<ScrewColor>(order);
            _nextIndex = 0;
            for (int i = 0; i < anchors.Length; i++)
                SpawnNext(i);
        }

        /// <summary>Tìm hộp đang mở cùng màu và còn chỗ trống. Không có thì trả về null.</summary>
        public ScrewBox FindOpenBox(ScrewColor c)
        {
            foreach (var b in _active)
                if (b != null && b.CanAccept(c))
                    return b;
            return null;
        }

        /// <summary>Màu này còn hộp chưa xuất hiện trong hàng đợi không?</summary>
        public bool HasQueued(ScrewColor c) => queue.IndexOf(c, _nextIndex) >= 0;

        /// <summary>Hộp màu này còn bao nhiêu hộp nữa mới tới lượt (0 = hộp kế tiếp); -1 nếu không còn hộp màu này.</summary>
        public int QueueDistance(ScrewColor c)
        {
            int j = queue.IndexOf(c, _nextIndex);
            return j < 0 ? -1 : j - _nextIndex;
        }

        /// <summary>Chỗ hộp phụ đang trống và hàng đợi vẫn còn hộp.</summary>
        public bool CanAddExtraBox => extraAnchor != null && _active[ExtraIndex] == null && _nextIndex < queue.Count;

        /// <summary>
        /// Booster "Hộp phụ": mở ngay một hộp màu <paramref name="c"/> ở chỗ phụ.
        /// Một hộp cùng màu trong hàng đợi bị bỏ đi để số hộp vẫn khớp số ốc.
        /// </summary>
        public bool TryAddExtraBox(ScrewColor c)
        {
            if (!CanAddExtraBox) return false;
            int j = queue.IndexOf(c, _nextIndex);
            if (j < 0) return false;
            queue.RemoveAt(j);
            SpawnBox(ExtraIndex, extraAnchor, c, "Box_Extra_" + c);
            return true;
        }

        private void SpawnNext(int anchorIndex)
        {
            if (_nextIndex >= queue.Count) return;
            var c = queue[_nextIndex];
            SpawnBox(anchorIndex, anchors[anchorIndex], c, $"Box_{_nextIndex}_{c}");
            _nextIndex++;
        }

        private void SpawnBox(int index, Transform anchor, ScrewColor c, string name)
        {
            // Tính theo toạ độ local của BoxQueue: BoxQueue gắn vào camera nên vị trí thế giới thay đổi khi zoom.
            Vector3 target = transform.InverseTransformPoint(anchor.position);
            var box = Instantiate(boxPrefab, transform);
            box.transform.localPosition = target + Vector3.up * offscreenOffset;
            box.transform.rotation = anchor.rotation;
            box.name = name;
            box.Setup(c);
            box.Full += OnBoxFull;
            _active[index] = box;
            StartCoroutine(MoveIn(box, target));
        }

        private IEnumerator MoveIn(ScrewBox box, Vector3 target)
        {
            _inTransit++;
            yield return Move(box.transform, target);
            _inTransit--;
            box.IsOpen = true;
            BoxOpened?.Invoke(box);
        }

        private void OnBoxFull(ScrewBox box)
        {
            int index = Array.IndexOf(_active, box);
            _active[index] = null;
            StartCoroutine(MoveOutThenNext(box, index));
        }

        private IEnumerator MoveOutThenNext(ScrewBox box, int index)
        {
            _inTransit++;
            // Chờ một nhịp để người chơi kịp thấy hộp đầy.
            yield return new WaitForSeconds(0.15f);
            yield return Move(box.transform, box.transform.localPosition + Vector3.up * offscreenOffset);
            Destroy(box.gameObject);   // ốc là con của hộp nên bị xoá cùng

            if (index != ExtraIndex) SpawnNext(index);   // chỗ hộp phụ không được thay hộp mới
            _inTransit--;

            if (RemainingBoxes == 0)
                AllBoxesDone?.Invoke();
        }

        // Di chuyển (toạ độ local) có "ease out": nhanh lúc đầu, chậm dần khi tới nơi.
        private IEnumerator Move(Transform t, Vector3 to)
        {
            Vector3 from = t.localPosition;
            for (float time = 0; time < moveTime; time += Time.deltaTime)
            {
                float k = time / moveTime;
                k = 1f - (1f - k) * (1f - k);
                t.localPosition = Vector3.LerpUnclamped(from, to, k);
                yield return null;
            }
            t.localPosition = to;
        }
    }
}
