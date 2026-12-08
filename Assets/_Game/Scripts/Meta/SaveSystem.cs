using System;
using System.IO;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Đọc/ghi PlayerData ra file JSON trong <c>Application.persistentDataPath</c>.
    /// Đây là thư mục riêng của game trên từng máy (Windows: AppData/LocalLow/...; Android: bộ nhớ trong của app).
    ///
    /// Dùng kiểu "lazy load": lần đầu truy cập <see cref="Data"/> thì mới đọc file.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "save.json";
        private static PlayerData _data;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static PlayerData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    _data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(FilePath));
                }
            }
            catch (Exception e)
            {
                // File hỏng thì không để game crash: báo lỗi rồi dùng dữ liệu mới.
                Debug.LogWarning($"Không đọc được file lưu, tạo dữ liệu mới. Lỗi: {e.Message}");
                _data = null;
            }

            if (_data == null)
            {
                _data = new PlayerData();
                // Chuyển tiến độ cũ (bước 4 lưu bằng PlayerPrefs) sang file mới.
                _data.levelIndex = PlayerPrefs.GetInt("nutaway.levelIndex", 0);
            }

            // File cũ có thể thiếu phần tử nếu sau này thêm booster mới.
            int boosterCount = Enum.GetValues(typeof(BoosterType)).Length;
            if (_data.boosters == null || _data.boosters.Length < boosterCount)
                Array.Resize(ref _data.boosters, boosterCount);
        }

        public static void Save()
        {
            // prettyPrint = true để mở file ra đọc được, tiện cho việc học/debug.
            File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
        }

        /// <summary>Xoá dữ liệu lưu (dùng khi test).</summary>
        public static void Reset()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            PlayerPrefs.DeleteKey("nutaway.levelIndex");
            _data = null;
        }

#if UNITY_EDITOR
        // Khi tắt "Domain Reload" lúc vào Play mode, biến static không tự xoá.
        // Hàm này đảm bảo mỗi lần Play đều đọc lại file.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _data = null;
#endif
    }
}
