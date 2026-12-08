using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Tự tổng hợp các tiếng động của game bằng toán (sóng sin, sóng vuông, tiếng ồn trắng, đường bao âm lượng)
    /// rồi ghi ra file .wav trong Assets/_Game/Audio. Sau đó tạo Resources/AudioLibrary.asset trỏ tới các file đó.
    ///
    /// Âm thanh số = một dãy mẫu (sample) biên độ -1..1, 44100 mẫu mỗi giây.
    /// File WAV = phần đầu 44 byte mô tả định dạng + các mẫu dạng số nguyên 16 bit.
    /// </summary>
    public static class SfxGenerator
    {
        private const int Rate = 44100;
        private const string AudioFolder = "Assets/_Game/Audio";
        private const string LibraryPath = "Assets/_Game/Resources/AudioLibrary.asset";

        [MenuItem("Tools/Nut Away/Tạo âm thanh")]
        public static void GenerateAll()
        {
            Directory.CreateDirectory(AudioFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
            var rng = new System.Random(12345);   // cố định seed để mỗi lần sinh ra giống hệt nhau

            Write(SfxType.Click, 0.05f, (t, k) => Sine(1800f, t) * Decay(k, 30f) * 0.5f);

            // Vặn ốc: tiếng "rè rè" (sóng vuông có các nhịp tách) cao dần.
            Write(SfxType.Unscrew, 0.28f, (t, k) =>
            {
                float f = Mathf.Lerp(260f, 720f, k);
                float ratchet = Mathf.Repeat(t * 38f, 1f) < 0.35f ? 1f : 0.25f;   // 38 "nấc" mỗi giây
                return Square(f, t) * ratchet * Envelope(k, 0.05f, 0.25f) * 0.28f;
            });

            // Bị che: hai tiếng "bụp" trầm.
            Write(SfxType.Blocked, 0.22f, (t, k) =>
            {
                float local = k < 0.5f ? k * 2f : (k - 0.5f) * 2f;
                return Square(110f, t) * Decay(local, 8f) * 0.3f;
            });

            // Rơi vào hộp: tiếng "cốc" gỗ (sin cao tắt nhanh + chút tiếng ồn lúc chạm).
            Write(SfxType.Drop, 0.12f, (t, k) => (Sine(900f, t) * 0.7f + Noise(rng) * 0.3f * Decay(k, 60f)) * Decay(k, 22f) * 0.6f);
            Write(SfxType.Tray, 0.12f, (t, k) => (Sine(520f, t) * 0.7f + Noise(rng) * 0.3f * Decay(k, 60f)) * Decay(k, 22f) * 0.55f);

            // Hộp đầy: hai nốt chuông đi lên (Mi - Si).
            Write(SfxType.BoxDone, 0.45f, (t, k) =>
            {
                float f = k < 0.35f ? 659f : 988f;
                float local = k < 0.35f ? k / 0.35f : (k - 0.35f) / 0.65f;
                return Bell(f, t) * Decay(local, 5f) * 0.45f;
            });

            // Mảnh rơi: tiếng gió "vù" (ồn trắng được làm mượt) + tiếng "bịch" trầm.
            float smooth = 0f;
            Write(SfxType.PieceFall, 0.5f, (t, k) =>
            {
                smooth = Mathf.Lerp(smooth, Noise(rng), 0.12f);   // lọc thông thấp đơn giản
                float whoosh = smooth * Envelope(k, 0.3f, 0.6f) * 1.6f;
                float thud = Sine(Mathf.Lerp(90f, 50f, k), t) * Decay(k, 9f);
                return (whoosh + thud * 0.7f) * 0.5f;
            });

            // Búa: tiếng kim loại "keng" (các tần số không hài hoà) + cú gõ.
            Write(SfxType.Hammer, 0.5f, (t, k) =>
                ((Sine(523f, t) + Sine(1410f, t) * 0.6f + Sine(2350f, t) * 0.4f) * Decay(k, 7f) * 0.3f
                 + Noise(rng) * Decay(k, 80f) * 0.5f) * 0.6f);

            // Thắng: rải hợp âm Đô trưởng đi lên.
            Write(SfxType.Win, 0.9f, (t, k) => Arpeggio(new[] { 523f, 659f, 784f, 1047f }, t, 0.9f) * 0.4f);
            // Thua: ba nốt đi xuống.
            Write(SfxType.Lose, 0.8f, (t, k) => Arpeggio(new[] { 392f, 330f, 262f }, t, 0.8f, square: true) * 0.22f);

            WriteMusic(rng);

            AssetDatabase.Refresh();
            BuildLibrary();
            Debug.Log("Đã tạo âm thanh trong " + AudioFolder);
        }

        // ------------------------------------------------------------------
        // Nhạc nền: 8 ô nhịp, vòng hợp âm C - Am - F - G lặp 2 lần, 100 nhịp/phút (~19 giây).
        // Ba lớp: pad (hợp âm ngân nhẹ), bass (nốt gốc mỗi nửa ô nhịp), giai điệu ngũ cung (móc đơn),
        // thêm tiếng "tsk" nhẹ ở phách lẻ. Mọi nốt tắt hẳn trước cuối bài nên vòng lặp nối liền không bị "tách".
        // ------------------------------------------------------------------
        private const string MusicPath = AudioFolder + "/music_loop.wav";

        private static void WriteMusic(System.Random rng)
        {
            const float bpm = 100f;
            const int bars = 8;
            float beat = 60f / bpm;
            float eighth = beat / 2f;
            float seconds = bars * 4 * beat;

            float[] roots = { 130.81f, 110f, 87.31f, 98f };   // C3, A2, F2, G2
            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392f },    // C
                new[] { 220f, 261.63f, 329.63f },    // Am
                new[] { 174.61f, 220f, 261.63f },    // F
                new[] { 196f, 246.94f, 293.66f },    // G
            };
            float[] scale = { 523.25f, 587.33f, 659.26f, 783.99f, 880f, 1046.5f, 1174.66f, 1318.51f };   // Đô ngũ cung

            // Soạn giai điệu trước: mỗi móc đơn một nốt (-1 = nghỉ), đi lên/xuống từng bước nhỏ cho mượt.
            int steps = bars * 8;
            var melody = new int[steps];
            int idx = 2;
            for (int i = 0; i < steps; i++)
            {
                bool offBeat = i % 2 == 1;
                if (rng.NextDouble() < (offBeat ? 0.55 : 0.15) || i >= steps - 2) { melody[i] = -1; continue; }
                idx = Mathf.Clamp(idx + rng.Next(-2, 3), 0, scale.Length - 1);
                melody[i] = idx;
            }

            WriteFile(MusicPath, seconds, (t, k) =>
            {
                int bar = Mathf.Min((int)(t / (4 * beat)), bars - 1);
                int chord = bar % 4;
                float barK = (t - bar * 4 * beat) / (4 * beat);

                float pad = 0f;
                foreach (float f in chords[chord]) pad += Sine(f, t) + Sine(f * 2f, t) * 0.15f;
                pad *= Envelope(barK, 0.2f, 0.3f) * 0.06f;

                float halfBar = 2 * beat;
                float tb = t % halfBar;
                float bass = (Sine(roots[chord], t) + Sine(roots[chord] * 2f, t) * 0.3f) * Decay(tb / halfBar, 4f) * Mathf.Min(1f, tb * 200f) * 0.22f;

                int e = Mathf.Min((int)(t / eighth), steps - 1);
                float te = t - e * eighth;
                float lead = 0f;
                if (melody[e] >= 0)
                    lead = Bell(scale[melody[e]], t) * Mathf.Exp(-te * 5f) * Mathf.Min(1f, te * 300f) * 0.13f;

                float hat = (e % 2 == 1) ? Noise(rng) * Mathf.Exp(-te * 90f) * 0.035f : 0f;

                return pad + bass + lead + hat;
            });
        }

        // ------------------------------------------------------------------
        // Các khối dựng âm thanh. t = thời gian (giây), k = tiến độ 0..1 trong suốt âm thanh.
        // ------------------------------------------------------------------
        private static float Sine(float freq, float t) => Mathf.Sin(2f * Mathf.PI * freq * t);
        private static float Square(float freq, float t) => Mathf.Repeat(freq * t, 1f) < 0.5f ? 1f : -1f;
        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Tiếng chuông: nốt chính + hoạ âm bậc 2, 3 nhỏ dần.</summary>
        private static float Bell(float freq, float t) => Sine(freq, t) + Sine(freq * 2f, t) * 0.3f + Sine(freq * 3f, t) * 0.12f;

        /// <summary>Tắt dần theo hàm mũ: càng lớn càng tắt nhanh.</summary>
        private static float Decay(float k, float speed) => Mathf.Exp(-k * speed);

        /// <summary>Lên dần trong <paramref name="attack"/>, giữ, rồi xuống dần trong <paramref name="release"/> cuối.</summary>
        private static float Envelope(float k, float attack, float release)
        {
            if (k < attack) return k / attack;
            if (k > 1f - release) return (1f - k) / release;
            return 1f;
        }

        private static float Arpeggio(float[] notes, float t, float total, bool square = false)
        {
            float step = total / (notes.Length + 1);   // nốt cuối ngân dài gấp đôi
            int i = Mathf.Min((int)(t / step), notes.Length - 1);
            float local = (t - i * step) / (i == notes.Length - 1 ? step * 2f : step);
            float wave = square ? Square(notes[i], t) : Bell(notes[i], t);
            return wave * Decay(local, 4f) * Mathf.Min(1f, local * 50f);
        }

        // ------------------------------------------------------------------
        // Ghi file WAV (PCM 16-bit, 1 kênh).
        // ------------------------------------------------------------------
        private static void Write(SfxType type, float seconds, Func<float, float, float> generator)
            => WriteFile(PathOf(type), seconds, generator);

        private static void WriteFile(string path, float seconds, Func<float, float, float> generator)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            var samples = new short[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / Rate;
                float k = (float)i / count;
                float v = Mathf.Clamp(generator(t, k), -1f, 1f);
                // 3ms cuối giảm về 0 để không có tiếng "tách" khi âm dừng đột ngột.
                v *= Mathf.Clamp01((count - i) / (Rate * 0.003f));
                samples[i] = (short)(v * short.MaxValue);
            }

            using var w = new BinaryWriter(File.Create(path));
            int dataBytes = count * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataBytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16);
            w.Write((short)1);          // PCM
            w.Write((short)1);          // mono
            w.Write(Rate);
            w.Write(Rate * 2);          // byte mỗi giây
            w.Write((short)2);          // byte mỗi mẫu
            w.Write((short)16);         // bit mỗi mẫu
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(dataBytes);
            foreach (var s in samples) w.Write(s);
        }

        private static string PathOf(SfxType type) => $"{AudioFolder}/sfx_{type.ToString().ToLowerInvariant()}.wav";

        private static void BuildLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            foreach (SfxType type in Enum.GetValues(typeof(SfxType)))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(PathOf(type));
                var entry = lib.Get(type);
                if (entry == null) { entry = new AudioLibrary.Entry { type = type }; lib.entries.Add(entry); }
                entry.clip = clip;   // giữ nguyên âm lượng đã chỉnh tay nếu có
            }
            lib.music = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }
    }
}
