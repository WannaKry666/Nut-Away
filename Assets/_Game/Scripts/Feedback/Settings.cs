using System;

namespace NutAway
{
    /// <summary>
    /// Các tuỳ chọn trong popup Cài đặt, lưu trong file save (PlayerData).
    /// Đổi tuỳ chọn nào cũng lưu ngay và phát sự kiện <see cref="Changed"/>
    /// để những ai quan tâm (ví dụ <see cref="Music"/>) tự cập nhật.
    /// </summary>
    public static class Settings
    {
        public static event Action Changed;

        /// <summary>Nhạc nền.</summary>
        public static bool Music
        {
            get => SaveSystem.Data.musicOn;
            set { SaveSystem.Data.musicOn = value; Commit(); }
        }

        /// <summary>Hiệu ứng âm thanh (SFX).</summary>
        public static bool Sound
        {
            get => SaveSystem.Data.soundOn;
            set { SaveSystem.Data.soundOn = value; Commit(); }
        }

        /// <summary>Rung điện thoại.</summary>
        public static bool Vibration
        {
            get => SaveSystem.Data.vibrationOn;
            set { SaveSystem.Data.vibrationOn = value; Commit(); }
        }

        /// <summary>Hiệu ứng hình ảnh: hạt nổ, pháo giấy, rung camera.</summary>
        public static bool Vfx
        {
            get => SaveSystem.Data.vfxOn;
            set { SaveSystem.Data.vfxOn = value; Commit(); }
        }

        /// <summary>
        /// Nút "Âm thanh" trong Cài đặt: bật/tắt cùng lúc âm thanh (SFX) và hiệu ứng hình ảnh (VFX).
        /// </summary>
        public static void SetSoundAndVfx(bool on)
        {
            SaveSystem.Data.soundOn = on;
            SaveSystem.Data.vfxOn = on;
            Commit();
        }

        private static void Commit()
        {
            SaveSystem.Save();
            Changed?.Invoke();
        }
    }
}
