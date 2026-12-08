using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Phát âm thanh từ bất kỳ đâu: <c>Sfx.Play(SfxType.Drop)</c>.
    ///
    /// Lần đầu được gọi, nó tự tạo một GameObject "Sfx" (DontDestroyOnLoad, sống qua mọi scene)
    /// chứa vài AudioSource dùng xoay vòng. Nhờ vậy nhiều âm thanh chồng lên nhau được,
    /// và đổi pitch của âm này không làm méo âm khác đang phát.
    /// </summary>
    public static class Sfx
    {
        private const int SourceCount = 8;

        private static AudioLibrary _library;
        private static AudioSource[] _sources;
        private static int _next;

        /// <summary>Bật/tắt âm thanh, lưu vào file save.</summary>
        public static bool Enabled
        {
            get => SaveSystem.Data.soundOn;
            set { SaveSystem.Data.soundOn = value; SaveSystem.Save(); }
        }

        public static void Play(SfxType type, float pitch = 1f, float volume = 1f)
        {
            if (!Application.isPlaying || !Enabled) return;
            if (!EnsureCreated()) return;

            var entry = _library.Get(type);
            if (entry == null || entry.clip == null) return;

            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(entry.clip, entry.volume * volume);
        }

        private static bool EnsureCreated()
        {
            if (_sources != null && _sources[0] != null) return _library != null;

            _library = Resources.Load<AudioLibrary>("AudioLibrary");
            if (_library == null)
            {
                Debug.LogWarning("Không tìm thấy Resources/AudioLibrary. Chạy menu Tools > Nut Away > Tạo âm thanh.");
                return false;
            }

            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            _sources = new AudioSource[SourceCount];
            for (int i = 0; i < SourceCount; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;   // âm 2D: nghe như nhau dù vật ở đâu
                _sources[i] = s;
            }
            return true;
        }

        // Khi tắt Domain Reload, biến static không tự xoá giữa các lần Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _library = null;
            _sources = null;
            _next = 0;
        }
    }
}
