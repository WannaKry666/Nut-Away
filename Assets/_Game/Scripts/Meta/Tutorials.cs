namespace NutAway
{
    /// <summary>
    /// Nhớ các hướng dẫn đã xem (lưu trong save.json), để mỗi hướng dẫn chỉ hiện một lần.
    /// Mã hướng dẫn là chuỗi tự đặt, ví dụ "intro_Magnet", "tap_screw", "tray".
    /// Menu "Xoá dữ liệu lưu" tạo PlayerData mới nên mọi hướng dẫn hiện lại từ đầu.
    /// </summary>
    public static class Tutorials
    {
        public static bool IsDone(string id)
        {
            var list = SaveSystem.Data.tutorialsDone;
            return list != null && list.Contains(id);
        }

        public static void MarkDone(string id)
        {
            var d = SaveSystem.Data;
            d.tutorialsDone ??= new System.Collections.Generic.List<string>();   // file lưu cũ chưa có danh sách này
            if (d.tutorialsDone.Contains(id)) return;
            d.tutorialsDone.Add(id);
            SaveSystem.Save();
        }
    }
}
