using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hàng hộp ốc: một hàng ngang <c>anchors.Length</c> ô (mặc định 4), xếp từ trái sang phải.
    ///   - <see cref="unlockedSlots"/> ô đầu (mặc định 2) mở sẵn khi vào level.
    ///   - Các ô còn lại hiện hộp xám có ổ khoá. Người chơi chạm vào hộp khoá để mở ô đó (tốn 1 lượt Hộp phụ hoặc xu);
    ///     hộp đầu tiên vào ô vừa mở là màu đang cần nhất, sau đó ô hoạt động như ô thường tới hết level.
    /// Hộp nào đầy thì bay lên khỏi màn hình, rồi hộp kế tiếp trong hàng đợi trượt xuống thế chỗ.
    /// </summary>
    public class BoxQueue : MonoBehaviour
    {
        [Tooltip("Prefab hộp.")]
        [SerializeField] private ScrewBox boxPrefab;

        [Tooltip("Vị trí các ô hộp, từ trái sang phải. Scale của anchor là scale của hộp.")]
        [SerializeField] private Transform[] anchors = new Transform[4];

        [Tooltip("Số ô mở sẵn khi vào level (tính từ trái). Các ô sau bị khoá, mở bằng booster Hộp phụ.")]
        [SerializeField, Min(1)] private int unlockedSlots = 2;

        [Tooltip("Hộp bay vào/ra từ độ cao này (tính từ anchor).")]
        [SerializeField] private float offscreenOffset = 4f;

        [SerializeField] private float moveTime = 0.35f;

        // Thứ tự màu của các hộp, lấy từ PuzzleObject qua Begin().
        private List<ScrewColor> queue = new List<ScrewColor>();

        private ScrewBox[] _activeArr;       // hộp đang ở mỗi ô (null nếu trống hoặc ô đang khoá)
        private ScrewBox[] _lockedArr;       // hộp khoá đang hiện ở mỗi ô khoá (null nếu ô đã mở)

        // Tạo mảng ở lần dùng đầu tiên ("lazy init"). Không tạo trong Awake vì script khác (ví dụ UI)
        // có thể hỏi BoxQueue trong OnEnable của chúng, mà Unity không đảm bảo Awake của BoxQueue chạy trước.
        private ScrewBox[] _active => _activeArr ??= new ScrewBox[anchors.Length];
        private ScrewBox[] _locked => _lockedArr ??= new ScrewBox[anchors.Length];
        private int _nextIndex;              // vị trí tiếp theo trong queue
        private int _inTransit;              // số hộp đang bay vào/ra

        /// <summary>Có hộp đang bay vào hoặc bay ra. Khi đó chưa thể kết luận thua.</summary>
        public bool IsBusy => _inTransit > 0;

        /// <summary>Một hộp vừa vào đúng chỗ và sẵn sàng nhận ốc.</summary>
        public event Action<ScrewBox> BoxOpened;

        /// <summary>Tất cả hộp đã đầy và không còn hộp nào trong hàng đợi.</summary>
        public event Action AllBoxesDone;

        /// <summary>Số hộp còn lại, gồm hộp đang ở trên màn hình và hộp trong hàng đợi (không tính hộp khoá).</summary>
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
            int unlocked = Mathf.Clamp(unlockedSlots, 1, anchors.Length);
            for (int i = 0; i < anchors.Length; i++)
            {
                if (i < unlocked) SpawnNext(i);
                else SpawnLocked(i);
            }
        }

        /// <summary>Tìm hộp đang mở cùng màu và còn chỗ trống. Không có thì trả về null.</summary>
        public ScrewBox FindOpenBox(ScrewColor c)
        {
            foreach (var b in _active)
                if (b != null && b.CanAccept(c))
                    return b;
            return null;
        }

        /// <summary>
        /// Hộp đang mở, còn chỗ trống, nằm bên trái nhất trên màn hình (booster Nam châm). Null nếu không có.
        /// </summary>
        public ScrewBox LeftmostOpenBox()
        {
            var cam = Camera.main;
            ScrewBox best = null;
            float bestX = float.MaxValue;
            foreach (var b in _active)
            {
                if (b == null || !b.CanAccept(b.Color)) continue;
                float x = cam != null ? cam.WorldToScreenPoint(b.transform.position).x : b.transform.position.x;
                if (x < bestX) { best = b; bestX = x; }
            }
            return best;
        }

        /// <summary>Màu này còn hộp chưa xuất hiện trong hàng đợi không?</summary>
        public bool HasQueued(ScrewColor c) => queue.IndexOf(c, _nextIndex) >= 0;

        /// <summary>Hộp màu này còn bao nhiêu hộp nữa mới tới lượt (0 = hộp kế tiếp); -1 nếu không còn hộp màu này.</summary>
        public int QueueDistance(ScrewColor c)
        {
            int j = queue.IndexOf(c, _nextIndex);
            return j < 0 ? -1 : j - _nextIndex;
        }

        /// <summary>Còn ô khoá để mở và hàng đợi vẫn còn hộp (booster Hộp phụ dùng được).</summary>
        public bool CanAddExtraBox => FirstLockedSlot() >= 0 && _nextIndex < queue.Count;

        /// <summary>Người chơi chạm vào hộp khoá ở ô này. BoosterController lắng nghe để mở ô.</summary>
        public event Action<int> LockedBoxTapped;

        /// <summary>Có hộp khoá xuất hiện hoặc biến mất (để cập nhật chữ trên các hộp khoá).</summary>
        public event Action LockedChanged;

        /// <summary>Các hộp khoá đang hiện trên màn hình.</summary>
        public IEnumerable<ScrewBox> LockedBoxes
        {
            get { foreach (var b in _locked) if (b != null) yield return b; }
        }

        /// <summary>Ô khoá đầu tiên từ trái sang, -1 nếu không còn ô nào khoá.</summary>
        private int FirstLockedSlot() => Array.FindIndex(_locked, b => b != null);

        /// <summary>
        /// ScrewInput gọi khi người chơi chạm màn hình. Chạm trúng một hộp khoá thì phát <see cref="LockedBoxTapped"/>
        /// và trả về true (cú chạm đã được dùng, không tháo ốc nữa).
        /// Hộp không có collider nên dò theo khung hình của hộp trên màn hình, nới rộng một chút cho dễ chạm.
        /// </summary>
        public bool TryTapLocked(Camera cam, Vector2 screenPos)
        {
            for (int i = 0; i < _locked.Length; i++)
            {
                var box = _locked[i];
                if (box == null || !ScreenRect(cam, box).Contains(screenPos)) continue;
                LockedBoxTapped?.Invoke(i);
                return true;
            }
            return false;
        }

        /// <summary>Khung chữ nhật trên màn hình bao trọn các renderer của hộp (chiếu 8 góc bounds).</summary>
        private static Rect ScreenRect(Camera cam, ScrewBox box)
        {
            var renderers = box.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return Rect.zero;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                Vector2 p = cam.WorldToScreenPoint(corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            float pad = Screen.height * 0.01f;
            return Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad);
        }

        /// <summary>
        /// Booster "Hộp phụ": mở khoá ô <paramref name="slot"/> (-1 = ô khoá đầu tiên từ trái) và đưa vào đó một hộp màu <paramref name="c"/>.
        /// Hộp đó được lấy lên đầu hàng đợi (không thêm hộp mới) nên tổng số hộp vẫn khớp số ốc.
        /// Từ đó ô này hoạt động như ô thường: hộp đầy thì hộp kế tiếp trong hàng đợi vào thế chỗ.
        /// </summary>
        public bool TryAddExtraBox(ScrewColor c, int slot = -1)
        {
            if (slot < 0) slot = FirstLockedSlot();
            if (!CanAddExtraBox || !HasQueued(c) || slot < 0 || slot >= _locked.Length || _locked[slot] == null) return false;
            StartCoroutine(UnlockSlot(slot, c));
            return true;
        }

        /// <summary>Hộp khoá bay lên trước, rồi hộp màu <paramref name="c"/> mới rơi xuống ô vừa mở.</summary>
        private IEnumerator UnlockSlot(int slot, ScrewColor c)
        {
            _inTransit++;
            var lockedBox = _locked[slot];
            _locked[slot] = null;
            LockedChanged?.Invoke();
            if (lockedBox != null)
            {
                yield return Move(lockedBox.transform, lockedBox.transform.localPosition + Vector3.up * offscreenOffset);
                Destroy(lockedBox.gameObject);
            }

            // Đưa hộp màu c lên đầu hàng đợi (tìm lại vì trong lúc chờ có thể hộp khác đã lấy hàng đợi),
            // giữ nguyên thứ tự các hộp còn lại.
            int j = queue.IndexOf(c, _nextIndex);
            if (j > _nextIndex)
            {
                queue.RemoveAt(j);
                queue.Insert(_nextIndex, c);
            }
            SpawnNext(slot);
            _inTransit--;
        }

        private void SpawnNext(int anchorIndex)
        {
            if (_nextIndex >= queue.Count) return;
            var c = queue[_nextIndex];
            var box = SpawnBox(anchors[anchorIndex], $"Box_{_nextIndex}_{c}");
            box.Setup(c);
            box.Full += OnBoxFull;
            _active[anchorIndex] = box;
            _nextIndex++;
            StartCoroutine(MoveIn(box, true));
        }

        /// <summary>Hộp xám có ổ khoá ở ô chưa mở. Chỉ để nhìn, không nhận ốc.</summary>
        private void SpawnLocked(int anchorIndex)
        {
            var box = SpawnBox(anchors[anchorIndex], $"Box_Locked_{anchorIndex}");
            box.SetupLocked();
            _locked[anchorIndex] = box;
            LockedChanged?.Invoke();
            StartCoroutine(MoveIn(box, false));
        }

        private ScrewBox SpawnBox(Transform anchor, string name)
        {
            // Tính theo toạ độ local của BoxQueue: BoxQueue gắn vào camera nên vị trí thế giới thay đổi khi zoom.
            Vector3 target = transform.InverseTransformPoint(anchor.position);
            var box = Instantiate(boxPrefab, transform);
            box.transform.localPosition = target + Vector3.up * offscreenOffset;
            box.transform.rotation = anchor.rotation;
            box.transform.localScale = anchor.localScale;
            box.name = name;
            return box;
        }

        private IEnumerator MoveIn(ScrewBox box, bool open)
        {
            _inTransit++;
            yield return Move(box.transform, box.transform.localPosition - Vector3.up * offscreenOffset);
            _inTransit--;
            if (!open || box == null) yield break;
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

            SpawnNext(index);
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
                if (t == null) yield break;
                float k = time / moveTime;
                k = 1f - (1f - k) * (1f - k);
                t.localPosition = Vector3.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (t != null) t.localPosition = to;
        }
    }
}
