namespace NutAway
{
    /// <summary>
    /// Thứ mà ốc bắt vào: Piece (bản 3D) hoặc Plate (bản 2D cũ, sẽ bỏ ở bước 3D-3).
    /// Interface giúp Screw không cần biết cụ thể mình đang gắn trên loại nào.
    /// </summary>
    public interface IScrewHolder
    {
        /// <summary>Ốc gọi khi vừa được tháo ra.</summary>
        void RemoveScrew(Screw screw);
    }
}
