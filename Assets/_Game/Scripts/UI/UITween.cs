using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>Các đường cong chuyển động. t đi từ 0 tới 1, kết quả là "đã đi được bao nhiêu phần".</summary>
    public enum Ease { Linear, OutQuad, InQuad, OutBack, InBack, OutElastic }

    /// <summary>
    /// Bộ tween tự viết, thay cho thư viện như DOTween. Tween = đổi một giá trị (scale, độ mờ, vị trí) từ A tới B
    /// trong một khoảng thời gian, theo một đường cong (Ease) để chuyển động có "nhịp" thay vì đều đều.
    ///
    /// Cách chạy: mỗi tween là một coroutine, mỗi khung hình tính t = thời gian đã qua / tổng thời gian,
    /// đưa t qua hàm Ease rồi nội suy giá trị. Dùng Time.unscaledDeltaTime nên vẫn chạy khi game tạm dừng
    /// (timeScale = 0), ví dụ popup Settings mở ra lúc đang chơi.
    ///
    /// Mỗi (object, loại tween) chỉ có một tween chạy: tween mới sẽ huỷ tween cũ cùng loại trên object đó,
    /// tránh hai tween giành nhau sửa cùng một giá trị (bấm nút liên tục chẳng hạn).
    /// </summary>
    public static class UITween
    {
        private enum Channel { Scale, Fade, Move }

        // Coroutine phải chạy trên một MonoBehaviour. Dùng một object ẩn sống xuyên scene để tween không bị dừng
        // khi chính object được tween đang tắt, và để code gọi tween không cần tự là MonoBehaviour.
        private class Runner : MonoBehaviour { }
        private static Runner runner;
        private static readonly Dictionary<(int, Channel), Coroutine> running = new Dictionary<(int, Channel), Coroutine>();

        private static Runner GetRunner()
        {
            if (runner == null)
            {
                var go = new GameObject("[UITween]");
                go.hideFlags = HideFlags.HideInHierarchy;
                UnityEngine.Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
            return runner;
        }

        // ------------------------------------------------------------------
        // Hàm easing
        // ------------------------------------------------------------------
        public static float Evaluate(Ease ease, float t)
        {
            switch (ease)
            {
                case Ease.OutQuad: return 1f - (1f - t) * (1f - t);
                case Ease.InQuad: return t * t;
                case Ease.OutBack:
                {
                    // Vượt quá đích một chút rồi lùi về: cảm giác "bật" ra.
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    float u = t - 1f;
                    return 1f + c3 * u * u * u + c1 * u * u;
                }
                case Ease.InBack:
                {
                    // Lùi lại một chút trước khi lao đi: hợp với lúc thu popup lại.
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return c3 * t * t * t - c1 * t * t;
                }
                case Ease.OutElastic:
                {
                    // Dao động tắt dần quanh đích như lò xo.
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    const float c4 = 2f * Mathf.PI / 3f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                }
                default: return t;
            }
        }

        // ------------------------------------------------------------------
        // Các tween
        // ------------------------------------------------------------------
        public static void Scale(Transform target, Vector3 to, float duration, Ease ease = Ease.OutQuad, Action onComplete = null)
        {
            Vector3 from = target.localScale;
            Start(target, Channel.Scale, duration, ease,
                  k => target.localScale = Vector3.LerpUnclamped(from, to, k), onComplete);
        }

        public static void Fade(CanvasGroup target, float to, float duration, Ease ease = Ease.OutQuad, Action onComplete = null)
        {
            float from = target.alpha;
            Start(target, Channel.Fade, duration, ease,
                  k => target.alpha = Mathf.LerpUnclamped(from, to, k), onComplete);
        }

        public static void Move(RectTransform target, Vector2 to, float duration, Ease ease = Ease.OutQuad, Action onComplete = null)
        {
            Vector2 from = target.anchoredPosition;
            Start(target, Channel.Move, duration, ease,
                  k => target.anchoredPosition = Vector2.LerpUnclamped(from, to, k), onComplete);
        }

        /// <summary>Phồng lên rồi trở về kích thước gốc (giật nhẹ để gây chú ý, ví dụ khi số xu đổi).</summary>
        public static void Punch(Transform target, float amount = 0.15f, float duration = 0.3f, Vector3? baseScale = null)
        {
            Vector3 b = baseScale ?? Vector3.one;
            // Hình sin nửa chu kỳ nhân với độ tắt dần: 0 -> phồng -> 0.
            Start(target, Channel.Scale, duration, Ease.Linear,
                  k => target.localScale = b * (1f + Mathf.Sin(k * Mathf.PI) * amount * (1f - k * 0.5f)), null);
        }

        /// <summary>Object có đang bị tween scale không (ví dụ nút đang lún / bật lại).</summary>
        public static bool IsScaling(Transform target) => running.ContainsKey((target.GetInstanceID(), Channel.Scale));

        /// <summary>Huỷ mọi tween đang chạy trên object (giữ nguyên giá trị hiện tại).</summary>
        public static void Kill(UnityEngine.Object target)
        {
            foreach (Channel c in Enum.GetValues(typeof(Channel))) Stop(target, c);
        }

        // ------------------------------------------------------------------
        private static void Start(UnityEngine.Object target, Channel channel, float duration, Ease ease,
                                  Action<float> apply, Action onComplete)
        {
            Stop(target, channel);
            var key = (target.GetInstanceID(), channel);
            running[key] = GetRunner().StartCoroutine(Run(target, key, duration, ease, apply, onComplete));
        }

        private static void Stop(UnityEngine.Object target, Channel channel)
        {
            var key = (target.GetInstanceID(), channel);
            if (running.TryGetValue(key, out var co))
            {
                if (co != null && runner != null) runner.StopCoroutine(co);
                running.Remove(key);
            }
        }

        private static IEnumerator Run(UnityEngine.Object target, (int, Channel) key, float duration, Ease ease,
                                       Action<float> apply, Action onComplete)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (target == null) { running.Remove(key); yield break; }   // object bị xoá giữa chừng (đổi scene)
                apply(Evaluate(ease, t / duration));
                yield return null;
            }
            if (target == null) { running.Remove(key); yield break; }
            apply(Evaluate(ease, 1f));
            running.Remove(key);
            onComplete?.Invoke();
        }
    }
}
