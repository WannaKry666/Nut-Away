using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Nhạc nền chơi lặp liên tục, không bị ngắt khi đổi scene.
    /// Gọi <c>Music.Ensure()</c> ở đầu mỗi scene: lần đầu nó tạo một GameObject "Music" (DontDestroyOnLoad)
    /// với một AudioSource lặp; các lần sau không làm gì vì nhạc đang chạy sẵn.
    /// Bật/tắt theo <see cref="Settings.Music"/>.
    /// </summary>
    public static class Music
    {
        private static AudioSource _source;

        public static void Ensure()
        {
            if (!Application.isPlaying) return;
            if (_source == null)
            {
                var library = Resources.Load<AudioLibrary>("AudioLibrary");
                if (library == null || library.music == null)
                {
                    Debug.LogWarning("Chưa có nhạc nền. Chạy menu Tools > Nut Away > Tạo âm thanh.");
                    return;
                }

                var go = new GameObject("Music");
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.clip = library.music;
                _source.volume = library.musicVolume;
                _source.loop = true;
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
                Settings.Changed += Refresh;
            }
            Refresh();
        }

        private static void Refresh()
        {
            if (_source == null) return;
            if (Settings.Music && !_source.isPlaying) _source.Play();
            else if (!Settings.Music && _source.isPlaying) _source.Stop();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Settings.Changed -= Refresh;
            _source = null;
        }
    }
}
