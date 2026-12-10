using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Ăn mừng khi thắng: 3 ngôi sao bật lần lượt trên đầu thẻ, xu bay từ dòng "+20 xu" về ô xu trên HUD,
    /// và giấy màu (confetti) rơi khắp màn hình.
    ///
    /// Mọi thứ được tạo bằng code lúc chạy (Image mới, sprite lấy từ UITheme), nên không cần dựng sẵn trong scene.
    /// Confetti và xu bay tắt theo cài đặt "Hiệu ứng (VFX)"; sao vẫn hiện vì đó là thông tin cho người chơi.
    ///
    /// Lưu ý: particle 3D (Effects.Burst) bị Canvas "Screen Space - Overlay" vẽ đè lên, nên confetti ở đây
    /// là các Image UI để nằm TRÊN popup.
    /// </summary>
    public class WinCelebration : MonoBehaviour
    {
        // Mốc thời gian (giây, thời gian thực) tính từ lúc popup thắng mở ra.
        private const float StarStart = 0.3f, StarGap = 0.18f;
        private const float CoinStart = 0.9f, CoinGap = 0.06f, CoinBurst = 0.2f, CoinFly = 0.45f;
        private const int CoinCount = 8;

        /// <summary>Thời điểm đồng xu đầu tiên tới ô xu: CoinCounterUI nên chờ tới lúc này mới chạy số.</summary>
        public static float FirstCoinArrival => CoinStart + CoinBurst + CoinFly;

        private readonly Image[] _stars = new Image[3];
        private Canvas _canvas;

        public static void Play(GameObject winPanel, int stars, RectTransform coinSource)
        {
            var c = winPanel.GetComponent<WinCelebration>();
            if (c == null) c = winPanel.AddComponent<WinCelebration>();
            c.Begin(stars, coinSource);
        }

        private void Begin(int stars, RectTransform coinSource)
        {
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            BuildStars();
            StopAllCoroutines();
            StartCoroutine(StarsRoutine(stars));
            if (Settings.Vfx)
            {
                StartCoroutine(CoinsRoutine(coinSource));
                StartCoroutine(ConfettiRoutine());
            }
        }

        // ------------------------------------------------------------------
        // Sao
        // ------------------------------------------------------------------
        private void BuildStars()
        {
            if (_stars[0] != null) return;
            var card = transform.Find("Card");
            var row = new GameObject("Stars", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(card, false);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);   // giữa mép trên của thẻ
            row.anchoredPosition = new Vector2(0f, 10f);
            row.sizeDelta = Vector2.zero;
            row.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            // Sao giữa to và cao hơn, hai sao bên nghiêng ra ngoài: kiểu quen thuộc của game giải đố.
            float[] x = { -150f, 0f, 150f }, y = { -10f, 25f, -10f }, size = { 140f, 180f, 140f }, tilt = { 14f, 0f, -14f };
            for (int i = 0; i < 3; i++)
            {
                var img = new GameObject("Star" + (i + 1), typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rt = img.rectTransform;
                rt.SetParent(row, false);
                rt.anchoredPosition = new Vector2(x[i], y[i]);
                rt.sizeDelta = Vector2.one * size[i];
                rt.localRotation = Quaternion.Euler(0f, 0f, tilt[i]);
                img.sprite = UITheme.Current.star;
                img.raycastTarget = false;
                _stars[i] = img;
            }
        }

        private IEnumerator StarsRoutine(int earned)
        {
            var dim = new Color(0.45f, 0.48f, 0.60f, 1f);   // sao chưa đạt: xám
            for (int i = 0; i < 3; i++)
            {
                _stars[i].color = i < earned ? Color.white : dim;
                _stars[i].transform.localScale = Vector3.zero;
            }
            yield return Wait(StarStart);
            for (int i = 0; i < 3; i++)
            {
                if (i < earned)
                {
                    // Sao đạt được: bật từ 0 lên to hơn rồi về 1, kèm tiếng "ting".
                    UITween.Scale(_stars[i].transform, Vector3.one, 0.4f, Ease.OutElastic);
                    Sfx.Play(SfxType.BoxDone);
                }
                else
                {
                    UITween.Scale(_stars[i].transform, Vector3.one, 0.2f, Ease.OutQuad);
                }
                yield return Wait(StarGap);
            }
        }

        // ------------------------------------------------------------------
        // Xu bay
        // ------------------------------------------------------------------
        private IEnumerator CoinsRoutine(RectTransform source)
        {
            // Ô xu đang hiện trên HUD (ô xu trong Shop đang tắt nên không bị tìm thấy).
            var counter = FindFirstObjectByType<CoinCounterUI>();
            if (counter == null || UITheme.Current.coinIcon == null) yield break;
            var icon = counter.transform.Find("CoinIcon");
            Transform target = icon != null ? icon : counter.transform;

            yield return Wait(CoinStart);
            for (int i = 0; i < CoinCount; i++)
            {
                StartCoroutine(FlyOne(source.position, target));
                yield return Wait(CoinGap);
            }
        }

        private IEnumerator FlyOne(Vector3 start, Transform target)
        {
            // Với Canvas Overlay, toạ độ world của UI = toạ độ điểm ảnh trên màn hình.
            // scaleFactor đổi "đơn vị thiết kế 1080x1920" sang điểm ảnh thật.
            float s = _canvas.scaleFactor;
            var coin = new GameObject("FlyCoin", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            coin.sprite = UITheme.Current.coinIcon;
            coin.raycastTarget = false;
            coin.rectTransform.SetParent(_canvas.transform, false);
            coin.rectTransform.sizeDelta = Vector2.one * 80f;
            coin.transform.position = start;

            // Pha 1: văng ra ngẫu nhiên quanh dòng "+20 xu".
            Vector3 spread = start + (Vector3)(Random.insideUnitCircle * 140f * s);
            for (float t = 0f; t < CoinBurst; t += Time.unscaledDeltaTime)
            {
                coin.transform.position = Vector3.LerpUnclamped(start, spread, UITween.Evaluate(Ease.OutQuad, t / CoinBurst));
                yield return null;
            }
            // Pha 2: lao nhanh dần về ô xu, nhỏ dần lại.
            for (float t = 0f; t < CoinFly; t += Time.unscaledDeltaTime)
            {
                if (target == null) break;
                float k = UITween.Evaluate(Ease.InQuad, t / CoinFly);
                coin.transform.position = Vector3.LerpUnclamped(spread, target.position, k);
                coin.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, k);
                yield return null;
            }
            Destroy(coin.gameObject);
            if (target != null) UITween.Punch(target, 0.25f, 0.2f);
        }

        // ------------------------------------------------------------------
        // Confetti
        // ------------------------------------------------------------------
        private struct Piece
        {
            public RectTransform rt;
            public Image img;
            public Vector2 velocity;
            public float spin, swayPhase, swaySpeed;
        }

        private IEnumerator ConfettiRoutine()
        {
            const int count = 50;
            const float life = 2.8f;
            float s = _canvas.scaleFactor;
            var palette = (ScrewColor[])System.Enum.GetValues(typeof(ScrewColor));
            var pieces = new List<Piece>(count);

            for (int i = 0; i < count; i++)
            {
                var img = new GameObject("Confetti", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.sprite = UITheme.Current.round;
                img.raycastTarget = false;
                img.color = palette[Random.Range(0, palette.Length)].ToColor();
                var rt = img.rectTransform;
                rt.SetParent(transform, false);   // con của WinPanel: tự biến mất cùng popup
                rt.sizeDelta = new Vector2(Random.Range(18f, 30f), Random.Range(10f, 16f));
                // Bắt đầu phía trên mép màn hình, rải đều theo chiều ngang, so le theo chiều cao để rơi lần lượt.
                rt.position = new Vector3(Random.Range(0f, Screen.width), Screen.height + Random.Range(20f, 600f) * s, 0f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                pieces.Add(new Piece
                {
                    rt = rt,
                    img = img,
                    velocity = new Vector2(Random.Range(-60f, 60f), -Random.Range(500f, 850f)) * s,
                    spin = Random.Range(-360f, 360f),
                    swayPhase = Random.Range(0f, Mathf.PI * 2f),
                    swaySpeed = Random.Range(3f, 6f),
                });
            }

            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float dt = Time.unscaledDeltaTime;
                float alpha = Mathf.Clamp01((life - t) / 0.5f);   // nửa giây cuối mờ dần
                foreach (var p in pieces)
                {
                    if (p.rt == null) continue;
                    // Rơi thẳng + lắc qua lại như mảnh giấy, vừa rơi vừa xoay.
                    float sway = Mathf.Sin(t * p.swaySpeed + p.swayPhase) * 120f * s;
                    p.rt.position += (Vector3)((p.velocity + new Vector2(sway, 0f)) * dt);
                    p.rt.Rotate(0f, 0f, p.spin * dt);
                    var c = p.img.color;
                    c.a = alpha;
                    p.img.color = c;
                }
                yield return null;
            }
            foreach (var p in pieces)
                if (p.rt != null) Destroy(p.rt.gameObject);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
