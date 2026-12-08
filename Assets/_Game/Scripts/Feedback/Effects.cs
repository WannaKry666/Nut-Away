using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hiệu ứng hạt (particle) và rung camera, gọi được từ bất kỳ đâu.
    ///
    /// Chỉ dùng MỘT ParticleSystem (prefab Resources/FX_Burst) cho mọi vụ nổ:
    /// mỗi lần gọi Burst thì "phun" thêm hạt tại vị trí và màu mong muốn bằng ParticleSystem.Emit.
    /// Hệ thống mô phỏng trong không gian thế giới (Simulation Space = World),
    /// nên hạt đã phun ra không bị kéo theo khi hệ thống phun ở chỗ khác.
    /// </summary>
    public static class Effects
    {
        private static ParticleSystem _system;

        /// <summary>Nổ một chùm hạt tại <paramref name="position"/>.</summary>
        /// <param name="scale">Nhân kích thước và tốc độ hạt (hộp/khay ở gần camera nên cần hạt nhỏ hơn).</param>
        public static void Burst(Vector3 position, Color color, int count = 20, float scale = 1f, bool multicolor = false)
        {
            if (!Application.isPlaying || !Settings.Vfx || !EnsureCreated()) return;

            var main = _system.main;
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,   // vẫn dùng hình cầu của Shape module để toả hạt ra mọi hướng
            };
            for (int i = 0; i < count; i++)
            {
                Color c = multicolor ? Color.HSVToRGB(Random.value, 0.65f, 1f) : Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
                p.startColor = c;
                p.startSize = Random.Range(main.startSize.constantMin, main.startSize.constantMax) * scale;
                // Tốc độ = hướng ngẫu nhiên * độ lớn ngẫu nhiên, hơi hất lên trên.
                p.velocity = (Random.onUnitSphere + Vector3.up * 0.6f) * Random.Range(2f, 5f) * scale;
                _system.Emit(p, 1);
            }
        }

        /// <summary>Rung camera nhẹ (ObjectRotator đang điều khiển camera sẽ cộng thêm độ rung).</summary>
        public static void Shake(float strength = 0.15f, float duration = 0.25f)
        {
            if (!Settings.Vfx) return;
            if (ObjectRotator.Current != null) ObjectRotator.Current.Shake(strength, duration);
        }

        private static bool EnsureCreated()
        {
            if (_system != null) return true;
            var prefab = Resources.Load<ParticleSystem>("FX_Burst");
            if (prefab == null) { Debug.LogWarning("Không tìm thấy Resources/FX_Burst."); return false; }
            _system = Object.Instantiate(prefab);
            Object.DontDestroyOnLoad(_system.gameObject);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _system = null;
    }
}
