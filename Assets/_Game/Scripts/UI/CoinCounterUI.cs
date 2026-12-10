using TMPro;
using UnityEngine;

namespace NutAway
{
    /// <summary>Hiện số xu. Tự cập nhật nhờ lắng nghe sự kiện Economy.CoinsChanged.</summary>
    public class CoinCounterUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;

        // Đăng ký trong OnEnable, huỷ trong OnDisable: nếu quên huỷ, sự kiện static vẫn giữ tham chiếu tới
        // object đã bị xoá và gây lỗi khi được gọi.
        private void OnEnable()
        {
            Economy.CoinsChanged += Refresh;
            Refresh(Economy.Coins);
        }

        private void OnDisable() => Economy.CoinsChanged -= Refresh;

        // Chỉ hiện số: icon đồng xu nằm ngay bên trái (do Trang trí UI thêm vào).
        private void Refresh(int coins) => text.text = coins.ToString();
    }
}
