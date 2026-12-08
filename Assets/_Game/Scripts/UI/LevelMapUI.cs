using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Bản đồ lộ trình ở màn Home: các nút level nối nhau bằng chấm tròn, uốn zigzag, cuộn dọc.
    /// Level 1 ở dưới cùng, càng lên trên càng xa. Level hiện tại có màu cam, to hơn, nhịp đập
    /// và có ghim "Bạn ở đây"; khi vào màn Home bản đồ tự cuộn tới level đó.
    ///
    /// Cách đặt vị trí: <see cref="content"/> neo ở đáy (pivot y = 0), mỗi node neo ở giữa-đáy của content,
    /// nên anchoredPosition.y của node chính là khoảng cách từ đáy bản đồ lên.
    /// </summary>
    public class LevelMapUI : MonoBehaviour
    {
        [SerializeField] private LevelDatabase database;
        [SerializeField] private HomeUI home;

        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [Tooltip("Prefab nút level (Button + chữ số con).")]
        [SerializeField] private Button nodePrefab;
        [Tooltip("Prefab chấm tròn nhỏ của đường nối.")]
        [SerializeField] private Image dotPrefab;
        [Tooltip("Ghim đặt phía trên level hiện tại.")]
        [SerializeField] private RectTransform pin;

        [Header("Bố cục")]
        [SerializeField] private float spacing = 210f;      // khoảng cách dọc giữa 2 level
        [SerializeField] private float amplitude = 230f;    // độ lệch trái/phải của zigzag
        [SerializeField] private float frequency = 0.9f;    // zigzag uốn nhanh hay chậm
        [SerializeField] private float padding = 180f;      // lề trên/dưới của bản đồ
        [SerializeField] private int dotsPerLink = 4;
        [SerializeField] private float nodeRadius = 80f;    // bán kính nút (để chấm không nằm dưới nút)
        [SerializeField] private int lockedAhead = 3;       // vẽ thêm vài level khoá phía trước cho có "đường đi tiếp"
        [Tooltip("Level hiện tại nằm ở đâu trong khung nhìn khi mới vào (0 = đáy, 1 = đỉnh).")]
        [SerializeField, Range(0f, 1f)] private float focus = 0.4f;

        [Header("Màu")]
        [SerializeField] private Color doneColor = new Color(0.36f, 0.75f, 0.45f);
        [SerializeField] private Color currentColor = new Color(0.98f, 0.58f, 0.2f);
        [SerializeField] private Color lockedColor = new Color(0.7f, 0.72f, 0.78f);
        [SerializeField] private Color doneDot = new Color(0.36f, 0.75f, 0.45f);
        [SerializeField] private Color lockedDot = new Color(1f, 1f, 1f, 0.45f);

        private RectTransform _currentNode;

        private void Start()
        {
            Build();
            ScrollToCurrent();
        }

        private void Update()
        {
            if (_currentNode == null) return;
            // Nhịp "thở" nhẹ cho level hiện tại; dùng unscaledTime để vẫn chạy nếu timeScale = 0.
            float s = 1.15f + Mathf.Sin(Time.unscaledTime * 4f) * 0.05f;
            _currentNode.localScale = new Vector3(s, s, 1f);
            pin.anchoredPosition = _currentNode.anchoredPosition + Vector2.up * (95f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 12f);
        }

        private Vector2 PositionOf(int i) => new Vector2(Mathf.Sin(i * frequency) * amplitude, padding + i * spacing);

        private void Build()
        {
            int current = LevelProgress.CurrentIndex;
            int count = Mathf.Max(database.levels.Count, current + 1) + lockedAhead;
            content.sizeDelta = new Vector2(content.sizeDelta.x, padding * 2f + (count - 1) * spacing);

            // Vẽ chấm trước để chúng nằm DƯỚI các nút (UI vẽ theo thứ tự con trong Hierarchy).
            for (int i = 0; i < count - 1; i++)
            {
                Vector2 a = PositionOf(i), b = PositionOf(i + 1);
                // Chỉ rải chấm ở khoảng trống giữa hai mép nút, không chui vào dưới nút.
                Vector2 dir = (b - a).normalized;
                a += dir * nodeRadius;
                b -= dir * nodeRadius;
                Color c = i < current ? doneDot : lockedDot;   // đoạn đã đi qua tô màu xanh
                for (int d = 1; d <= dotsPerLink; d++)
                {
                    var dot = Instantiate(dotPrefab, content);
                    dot.rectTransform.anchoredPosition = Vector2.Lerp(a, b, d / (dotsPerLink + 1f));
                    dot.color = c;
                }
            }

            for (int i = 0; i < count; i++)
            {
                int index = i;   // biến riêng cho lambda
                var node = Instantiate(nodePrefab, content);
                node.name = $"Level_{i + 1}";
                var rt = (RectTransform)node.transform;
                rt.anchoredPosition = PositionOf(i);

                var label = node.GetComponentInChildren<TMP_Text>();
                label.text = (i + 1).ToString();

                bool unlocked = LevelProgress.IsUnlocked(i);
                node.interactable = unlocked;
                node.image.color = !unlocked ? lockedColor : i == current ? currentColor : doneColor;
                if (!unlocked) label.alpha = 0.55f;
                else node.onClick.AddListener(() => home.PlayLevel(index));

                if (i == current) _currentNode = rt;
            }

            // Ghim và level hiện tại nằm trên cùng.
            if (_currentNode != null) _currentNode.SetAsLastSibling();
            pin.SetAsLastSibling();
            pin.gameObject.SetActive(_currentNode != null);
        }

        private void ScrollToCurrent()
        {
            if (_currentNode == null) return;
            Canvas.ForceUpdateCanvases();   // để kích thước khung nhìn đã được tính xong
            float viewH = scroll.viewport.rect.height;
            float contentH = content.rect.height;
            if (contentH <= viewH) { scroll.verticalNormalizedPosition = 0f; return; }
            // verticalNormalizedPosition: 0 = thấy đáy, 1 = thấy đỉnh.
            float bottomOfView = _currentNode.anchoredPosition.y - viewH * focus;
            scroll.verticalNormalizedPosition = Mathf.Clamp01(bottomOfView / (contentH - viewH));
        }
    }
}
