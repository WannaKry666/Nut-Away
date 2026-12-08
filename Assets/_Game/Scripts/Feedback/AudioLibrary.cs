using System;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>Các loại âm thanh trong game.</summary>
    public enum SfxType
    {
        Click,      // bấm nút UI
        Unscrew,    // vặn ốc ra
        Blocked,    // ốc bị che, không tháo được
        Drop,       // ốc rơi vào hộp
        Tray,       // ốc rơi vào khay chờ
        BoxDone,    // hộp đủ 3 ốc
        PieceFall,  // mảnh hết ốc và rơi
        Hammer,     // dùng búa
        Win,
        Lose,
    }

    /// <summary>
    /// Bảng tra "loại âm thanh → file âm thanh + âm lượng".
    /// File asset nằm trong thư mục Resources để <see cref="Sfx"/> tự nạp bằng Resources.Load,
    /// không cần kéo thả vào từng scene.
    /// Các file .wav được sinh bằng menu Tools > Nut Away > Tạo âm thanh.
    /// </summary>
    [CreateAssetMenu(menuName = "Nut Away/Audio Library")]
    public class AudioLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public SfxType type;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }


        [Header("Nhạc nền")]
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.35f;

        public List<Entry> entries = new List<Entry>();

        public Entry Get(SfxType type) => entries.Find(e => e.type == type);
    }
}
