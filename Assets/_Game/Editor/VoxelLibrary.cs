using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Một mô hình voxel: các ô (toạ độ nguyên) và mảnh mỗi ô thuộc về.
    /// Dựng bằng các lệnh tô khối: lệnh sau ghi đè lệnh trước, nên có thể tô khối lớn rồi "đắp" chi tiết lên.
    ///
    /// Quy ước trục: X sang phải, Y lên trên, mặt trước của vật quay về -Z (phía camera lúc bắt đầu).
    /// Vật đối xứng qua mặt x = 0 thì dùng <see cref="Sym"/> (tô khối và khối đối xứng của nó).
    /// </summary>
    public class VoxelModel
    {
        public readonly string name;
        public readonly Dictionary<Vector3Int, char> cells = new Dictionary<Vector3Int, char>();
        public readonly List<(char id, string name, Color color)> parts = new List<(char, string, Color)>();

        public VoxelModel(string name) { this.name = name; }

        /// <summary>Khai báo một mảnh: ký hiệu, tên, màu (hex không có #).</summary>
        public VoxelModel Part(char id, string partName, string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            parts.Add((id, partName, c));
            return this;
        }

        /// <summary>Tô khối [x0..x1] × [y0..y1] × [z0..z1] (gồm cả hai đầu) bằng mảnh id. id = ' ' để xoá ô.</summary>
        public VoxelModel Box(char id, int x0, int x1, int y0, int y1, int z0, int z1)
        {
            for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
                for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
                    for (int z = Mathf.Min(z0, z1); z <= Mathf.Max(z0, z1); z++)
                    {
                        var c = new Vector3Int(x, y, z);
                        if (id == ' ') cells.Remove(c); else cells[c] = id;
                    }
            return this;
        }

        /// <summary>Tô khối và khối đối xứng qua x = 0 (cùng một mảnh).</summary>
        public VoxelModel Sym(char id, int x0, int x1, int y0, int y1, int z0, int z1) =>
            Box(id, x0, x1, y0, y1, z0, z1).Box(id, -x0, -x1, y0, y1, z0, z1);

        public VoxelModel Cell(char id, int x, int y, int z) => Box(id, x, x, y, y, z, z);

        /// <summary>
        /// Đổi thành danh sách mảnh voxel (chưa có ốc). Mọi mảnh cùng vị trí: dời sao cho tâm khung bao của cả vật nằm ở gốc.
        /// </summary>
        public List<PieceData> ToPieces()
        {
            var all = cells.Keys.ToList();
            var bounds = ShapeMeshes.VoxelBounds(all, Piece.CellSize);
            var offset = -bounds.center;
            var list = new List<PieceData>();
            foreach (var (id, partName, color) in parts)
            {
                var own = cells.Where(kv => kv.Value == id).Select(kv => kv.Key)
                               .OrderBy(c => c.z).ThenBy(c => c.y).ThenBy(c => c.x).ToList();
                if (own.Count == 0) continue;
                list.Add(new PieceData { name = partName, shape = PieceShape.Voxel, position = offset, color = color, cells = own,
                                         size = ShapeMeshes.VoxelBounds(own, Piece.CellSize).size });
            }
            return list;
        }
    }

    /// <summary>
    /// Thư viện 20 mô hình voxel tự thiết kế cho màn 1–20 (dễ dần lên khó: ít mảnh → nhiều mảnh chồng lớp).
    /// Mỗi mảnh một màu; mảnh nhỏ đắp lên mảnh lớn (mỏ, mắt, bụng, cánh...) che ốc của mảnh bên dưới, tạo chiều sâu.
    /// </summary>
    public static class VoxelLibrary
    {
        public const int Count = 20;

        // Bảng màu đồ chơi dùng chung.
        private const string Red = "E8453C", Orange = "F5922A", Yellow = "FFD23F", Cream = "FFF1C9", Green = "5CC94A", DarkGreen = "2E8B3E",
                             Blue = "3D7DE0", Sky = "8FD3F4", Purple = "9B5DE0", Pink = "FF8FB8", White = "F4F4F0", Grey = "9AA3AE",
                             Dark = "3A3A48", Brown = "A0622D", Tan = "E0B27A", Teal = "26B8A6";

        public static VoxelModel Get(int number)
        {
            // Mẹo tạo "ốc bị che": để KHE HỞ một ô giữa hai mảnh khác nhau (tai trái / tai phải, chân trái / chân phải,
            // vòm trên nắp, cánh quạt trước tháp...). Mặt nằm sát mảnh khác thì không đặt ốc được, còn mặt nhìn qua khe
            // sang mảnh khác thì đặt được nhưng bị che cho tới khi mảnh kia rơi.
            switch (number)
            {
                case 1: // Hộp quà: quai nơ dạng vòm che ốc trên nắp.
                    return new VoxelModel("Hộp quà")
                        .Part('a', "Hop", Red).Part('b', "RuyBang", Yellow).Part('c', "Nap", Pink).Part('d', "QuaiNo", Yellow)
                        .Box('a', -2, 2, 0, 3, -2, 2)
                        .Box('b', 0, 0, 0, 3, -3, -3)
                        .Box('c', -2, 2, 4, 4, -2, 2)
                        .Box('d', -2, 2, 6, 6, 0, 0).Cell('d', -2, 5, 0).Cell('d', 2, 5, 0);
                case 2: // Nấm: hai chấm trắng tách rời che ốc của nhau.
                    return new VoxelModel("Nấm")
                        .Part('a', "Than", Cream).Part('b', "Mu", Red).Part('c', "DinhMu", Red).Part('d', "ChamTrai", White).Part('e', "ChamPhai", White)
                        .Box('a', -1, 1, 0, 2, -1, 1)
                        .Box('b', -3, 3, 3, 3, -3, 3).Box(' ', -3, -3, 3, 3, -3, -3).Box(' ', 3, 3, 3, 3, -3, -3).Box(' ', -3, -3, 3, 3, 3, 3).Box(' ', 3, 3, 3, 3, 3, 3)
                        .Box('c', -2, 2, 4, 4, -2, 2)
                        .Box('d', -2, -1, 5, 5, -1, 0).Box('e', 1, 2, 5, 5, -1, 0);
                case 3: // Gà con
                    return new VoxelModel("Gà con")
                        .Part('a', "Than", Yellow).Part('b', "Dau", Cream).Part('c', "Mo", Orange).Part('d', "CanhTrai", White)
                        .Part('e', "CanhPhai", White).Part('f', "ChanTrai", Orange).Part('g', "ChanPhai", Orange)
                        .Box('a', -2, 2, 0, 3, -2, 2)
                        .Box('b', -1, 1, 4, 6, -2, 0)
                        .Box('c', -1, 1, 5, 5, -3, -3)
                        .Box('d', -3, -3, 1, 2, -1, 1).Box('d', -4, -4, 0, 1, -1, 1)
                        .Box('e', 3, 3, 1, 2, -1, 1).Box('e', 4, 4, 0, 1, -1, 1)
                        .Box('f', -1, -1, -1, -1, -2, -1).Box('g', 1, 1, -1, -1, -2, -1);
                case 4: // Cây thông: quả chuông treo ở rìa tầng giữa che ốc trên tầng dưới.
                    return new VoxelModel("Cây thông")
                        .Part('a', "Goc", Brown).Part('b', "TangDuoi", Green).Part('c', "TangGiua", DarkGreen).Part('d', "TangTren", Green)
                        .Part('e', "Sao", Yellow).Part('f', "ChuongTrai", Red).Part('g', "ChuongPhai", Red)
                        .Box('a', -1, 1, 0, 1, -1, 1)
                        .Box('b', -3, 3, 2, 3, -3, 3)
                        .Box('c', -2, 2, 4, 5, -2, 2)
                        .Box('d', -1, 1, 6, 7, -1, 1)
                        .Box('e', -1, 1, 8, 8, 0, 0)
                        .Box('f', -3, -3, 5, 5, -1, 0).Box('g', 3, 3, 5, 5, -1, 0);
                case 5: // Xe đồ chơi (nhìn ngang): cánh gió sau che ốc trên gầm, bánh xe ghim vào gầm.
                    return new VoxelModel("Xe đồ chơi")
                        .Part('a', "Gam", Red).Part('b', "Cabin", Sky).Part('c', "BanhTruocTrai", Dark).Part('d', "BanhSauTrai", Dark)
                        .Part('e', "BanhTruocPhai", Dark).Part('f', "BanhSauPhai", Dark).Part('g', "CanhGio", Yellow)
                        .Box('a', -4, 4, 1, 2, -2, 2)
                        .Box('b', -1, 2, 3, 4, -2, 2)
                        .Box('c', 2, 3, 0, 1, -3, -3).Box('d', -3, -2, 0, 1, -3, -3)
                        .Box('e', 2, 3, 0, 1, 3, 3).Box('f', -3, -2, 0, 1, 3, 3)
                        .Box('g', -4, -3, 4, 4, -2, 2).Cell('g', -4, 3, -2).Cell('g', -4, 3, 2);
                case 6: // Mèo
                    return new VoxelModel("Mèo")
                        .Part('a', "Than", Orange).Part('b', "Dau", Orange).Part('c', "TaiTrai", Dark).Part('d', "TaiPhai", Dark)
                        .Part('e', "Mom", White).Part('f', "MatTrai", Dark).Part('g', "MatPhai", Dark).Part('h', "Duoi", Brown)
                        .Box('a', -2, 2, 0, 2, -1, 2)
                        .Box('b', -2, 2, 3, 5, -2, 1)
                        .Box('c', -2, -1, 6, 6, -1, -1).Box('d', 1, 2, 6, 6, -1, -1)
                        .Box('e', -1, 1, 3, 3, -3, -3)
                        .Cell('f', -1, 5, -3).Cell('f', -1, 4, -3).Cell('g', 1, 5, -3).Cell('g', 1, 4, -3)
                        .Box('h', 0, 0, 1, 4, 3, 3);
                case 7: // Ếch
                    return new VoxelModel("Ếch")
                        .Part('a', "Than", Green).Part('b', "Bung", Cream).Part('c', "MatTrai", White).Part('d', "MatPhai", White)
                        .Part('e', "Mieng", Red).Part('f', "ChanTrai", DarkGreen).Part('g', "ChanPhai", DarkGreen)
                        .Box('a', -3, 3, 0, 2, -2, 2)
                        .Box('b', -2, 2, 0, 1, -3, -3)
                        .Box('c', -3, -2, 3, 4, -2, -1).Box('d', 2, 3, 3, 4, -2, -1)
                        .Box('e', -1, 1, 2, 2, -3, -3)
                        .Box('f', -5, -4, 0, 0, -3, 2).Box('f', -5, -5, 1, 1, 1, 2)
                        .Box('g', 4, 5, 0, 0, -3, 2).Box('g', 5, 5, 1, 1, 1, 2);
                case 8: // Nhà gỗ: mái hiên che ốc trên bậc thềm.
                    return new VoxelModel("Nhà gỗ")
                        .Part('a', "Tuong", Tan).Part('b', "MaiDuoi", Red).Part('c', "MaiTren", Red).Part('d', "Cua", Brown)
                        .Part('e', "MaiHien", Orange).Part('f', "OngKhoi", Grey).Part('g', "BacThem", Grey)
                        .Box('a', -3, 3, 0, 3, -2, 2)
                        .Box('b', -4, 4, 4, 4, -3, 3).Box('b', -3, 3, 5, 5, -3, 3)
                        .Box('c', -2, 2, 6, 6, -3, 3).Box('c', -1, 1, 7, 7, -3, 3)
                        .Box('g', -2, 2, 0, 0, -4, -3)
                        .Box('d', -1, 1, 0, 2, -3, -3)
                        .Box('e', -2, 2, 3, 3, -4, -3)
                        .Box('f', 2, 2, 6, 8, 1, 1);
                case 9: // Tên lửa: tầng đẩy hai bên che ốc trên cánh.
                    return new VoxelModel("Tên lửa")
                        .Part('a', "Than", White).Part('b', "Mui", Red).Part('c', "CuaSo", Sky).Part('d', "CanhTrai", Red)
                        .Part('e', "CanhPhai", Red).Part('f', "TangDayTrai", Orange).Part('g', "TangDayPhai", Orange).Part('h', "Lua", Yellow)
                        .Box('a', -1, 1, 0, 6, -1, 1)
                        .Box('b', -1, 1, 7, 7, -1, 1).Cell('b', 0, 8, 0)
                        .Box('c', -1, 1, 4, 5, -2, -2)
                        .Box('d', -3, -2, 0, 2, 0, 0).Box('e', 2, 3, 0, 2, 0, 0)
                        .Box('f', -3, -2, 4, 6, 0, 0).Box('g', 2, 3, 4, 6, 0, 0)
                        .Box('h', -1, 1, -1, -1, -1, 1);
                case 10: // Chim cánh cụt: cánh xoè ra che ốc hai bên sườn.
                    return new VoxelModel("Chim cánh cụt")
                        .Part('a', "Than", Dark).Part('b', "Bung", White).Part('c', "Mat", White).Part('d', "Mo", Orange)
                        .Part('e', "CanhTrai", Dark).Part('f', "CanhPhai", Dark).Part('g', "ChanTrai", Orange).Part('h', "ChanPhai", Orange)
                        .Box('a', -2, 2, 0, 5, -1, 2)
                        .Box('b', -1, 1, 0, 3, -2, -2)
                        .Sym('c', 1, 1, 5, 5, -2, -2)
                        .Box('d', 0, 0, 4, 4, -3, -2)
                        .Box('e', -3, -3, 2, 4, 0, 1).Box('e', -4, -4, 0, 2, 0, 1)
                        .Box('f', 3, 3, 2, 4, 0, 1).Box('f', 4, 4, 0, 2, 0, 1)
                        .Box('g', -1, -1, -1, -1, -2, -1).Box('h', 1, 1, -1, -1, -2, -1);
                case 11: // Heo
                    return new VoxelModel("Heo")
                        .Part('a', "Than", Pink).Part('b', "Mom", "FFB3CF").Part('c', "TaiTrai", "C2577A").Part('d', "TaiPhai", "C2577A")
                        .Part('e', "ChanTruocTrai", "FFB3CF").Part('f', "ChanTruocPhai", "FFB3CF").Part('g', "ChanSauTrai", "FFB3CF")
                        .Part('h', "ChanSauPhai", "FFB3CF").Part('i', "Duoi", "C2577A").Part('j', "Mat", Dark)
                        .Box('a', -3, 3, 1, 4, -2, 3)
                        .Box('b', -1, 1, 2, 3, -3, -3)
                        .Box('c', -3, -2, 5, 5, -2, -1).Box('d', 2, 3, 5, 5, -2, -1)
                        .Box('e', -3, -2, 0, 0, -2, -1).Box('f', 2, 3, 0, 0, -2, -1)
                        .Box('g', -3, -2, 0, 0, 2, 3).Box('h', 2, 3, 0, 0, 2, 3)
                        .Box('i', 0, 0, 3, 3, 4, 5)
                        .Sym('j', 2, 2, 4, 4, -3, -3);
                case 12: // Thuyền buồm: buồm che ốc trên boong.
                    return new VoxelModel("Thuyền buồm")
                        .Part('a', "Than", Brown).Part('b', "Boong", Tan).Part('c', "Cot", Dark).Part('d', "BuomLon", White)
                        .Part('e', "BuomNho", Cream).Part('f', "Co", Red).Part('g', "Soc", Red)
                        .Box('a', -4, 4, 0, 1, -1, 1).Box(' ', -4, -4, 0, 0, -1, 1).Box(' ', 4, 4, 0, 0, -1, 1)
                        .Box('b', -3, 3, 2, 2, -1, 1)
                        .Box('c', 0, 0, 3, 9, 0, 0)
                        .Box('d', 1, 3, 4, 8, 0, 0)
                        .Box('e', -3, -1, 4, 7, 0, 0)
                        .Box('f', 0, 1, 10, 10, 0, 0)
                        .Box('g', -3, 3, 1, 1, -2, -2);
                case 13: // Cối xay gió: 4 cánh quạt phía trước che cửa và ốc trên tháp.
                    return new VoxelModel("Cối xay gió")
                        .Part('a', "Thap", Cream).Part('b', "Mai", Red).Part('c', "Truc", Dark).Part('d', "CanhTren", Brown)
                        .Part('e', "CanhDuoi", Brown).Part('f', "CanhTrai", Brown).Part('g', "CanhPhai", Brown).Part('h', "Cua", Blue)
                        .Box('a', -2, 2, 0, 5, -2, 2)
                        .Box('b', -2, 2, 6, 6, -2, 2).Box('b', -1, 1, 7, 7, -1, 1)
                        .Box('h', 0, 0, 0, 1, -3, -3)
                        .Box('c', 0, 0, 4, 4, -4, -3)
                        .Box('d', 0, 0, 5, 8, -4, -4)
                        .Box('e', 0, 0, 0, 3, -4, -4)
                        .Box('f', -4, -1, 4, 4, -4, -4)
                        .Box('g', 1, 4, 4, 4, -4, -4);
                case 14: // Rùa: vành mai che ốc trên chân.
                    return new VoxelModel("Rùa")
                        .Part('a', "Mai", Green).Part('b', "DinhMai", DarkGreen).Part('c', "Dau", "9BD86A").Part('d', "ChanTruocTrai", "9BD86A")
                        .Part('e', "ChanTruocPhai", "9BD86A").Part('f', "ChanSauTrai", "9BD86A").Part('g', "ChanSauPhai", "9BD86A")
                        .Part('h', "Bung", Yellow).Part('i', "Mat", Dark)
                        .Box('h', -2, 2, 0, 0, -3, 3)
                        .Box('a', -3, 3, 1, 2, -3, 3).Box('a', -4, 4, 2, 2, -3, 3)
                        .Box('b', -2, 2, 3, 3, -2, 2).Box('b', -1, 1, 4, 4, -1, 1)
                        .Box('c', -1, 1, 1, 2, -5, -4)
                        .Box('d', -4, -3, 0, 0, -3, -2).Box('e', 3, 4, 0, 0, -3, -2)
                        .Box('f', -4, -3, 0, 0, 2, 3).Box('g', 3, 4, 0, 0, 2, 3)
                        .Sym('i', 1, 1, 2, 2, -6, -6);
                case 15: // Robot
                    return new VoxelModel("Robot")
                        .Part('a', "ChanTrai", Grey).Part('b', "ChanPhai", Grey).Part('c', "Than", Blue).Part('d', "Nguc", Yellow)
                        .Part('e', "TayTrai", Grey).Part('f', "TayPhai", Grey).Part('g', "Dau", Grey).Part('h', "Mat", Sky)
                        .Part('i', "AngTen", Red).Part('j', "GiayTrai", Dark).Part('k', "GiayPhai", Dark)
                        .Box('j', -2, -1, 0, 0, -2, 0).Box('k', 1, 2, 0, 0, -2, 0)
                        .Box('a', -1, -1, 1, 2, -1, 0).Box('b', 1, 1, 1, 2, -1, 0)
                        .Box('c', -2, 2, 3, 6, -1, 1)
                        .Box('d', -1, 1, 4, 5, -2, -2)
                        .Box('e', -3, -3, 3, 6, -1, 0).Box('f', 3, 3, 3, 6, -1, 0)
                        .Box('g', -1, 1, 7, 8, -1, 1)
                        .Sym('h', 1, 1, 8, 8, -2, -2)
                        .Box('i', 0, 0, 9, 10, 0, 0);
                case 16: // Gấu
                    return new VoxelModel("Gấu")
                        .Part('a', "Than", Brown).Part('b', "Bung", Tan).Part('c', "Dau", Brown).Part('d', "Mom", Tan)
                        .Part('e', "Mui", Dark).Part('f', "TaiTrai", Brown).Part('g', "TaiPhai", Brown).Part('h', "TayTrai", Brown)
                        .Part('i', "TayPhai", Brown).Part('j', "ChanTrai", Tan).Part('k', "ChanPhai", Tan).Part('l', "Mat", Dark)
                        .Box('a', -3, 3, 0, 4, -2, 2)
                        .Box('b', -2, 2, 0, 3, -3, -3)
                        .Box('c', -2, 2, 5, 8, -2, 1)
                        .Box('d', -1, 1, 5, 6, -3, -3)
                        .Box('e', 0, 0, 5, 6, -4, -4)
                        .Box('f', -3, -2, 9, 9, -1, 0).Box('g', 2, 3, 9, 9, -1, 0)
                        .Sym('l', 1, 1, 7, 7, -3, -3)
                        .Box('h', -5, -4, 1, 4, -1, 0).Box('i', 4, 5, 1, 4, -1, 0)
                        .Box('j', -2, -1, -1, -1, -3, -1).Box('k', 1, 2, -1, -1, -3, -1);
                case 17: // Cáo
                    return new VoxelModel("Cáo")
                        .Part('a', "Than", Orange).Part('b', "Nguc", White).Part('c', "Dau", Orange).Part('d', "Mom", White)
                        .Part('e', "Mui", Dark).Part('f', "TaiTrai", "C8641E").Part('g', "TaiPhai", "C8641E").Part('h', "Duoi", Orange)
                        .Part('i', "DauDuoi", White).Part('j', "ChanTrai", Dark).Part('k', "ChanPhai", Dark).Part('l', "Mat", Dark)
                        .Box('a', -2, 2, 0, 3, -1, 3)
                        .Box('b', -1, 1, 0, 2, -2, -2)
                        .Box('c', -2, 2, 4, 6, -3, 0)
                        .Box('d', -1, 1, 4, 5, -5, -4)
                        .Box('e', 0, 0, 4, 5, -6, -6)
                        .Box('f', -2, -1, 7, 8, -2, -2).Box('g', 1, 2, 7, 8, -2, -2)
                        .Sym('l', 1, 1, 6, 6, -4, -4)
                        .Box('h', -1, 1, 1, 3, 4, 6)
                        .Box('i', -1, 1, 1, 3, 7, 7)
                        .Box('j', -2, -1, -1, -1, -1, 0).Box('k', 1, 2, -1, -1, -1, 0);
                case 18: // Lâu đài
                    return new VoxelModel("Lâu đài")
                        .Part('a', "Tuong", Grey).Part('b', "ThapTrai", "B7BEC8").Part('c', "ThapPhai", "B7BEC8").Part('d', "MaiTrai", Blue)
                        .Part('e', "MaiPhai", Blue).Part('f', "Cong", Brown).Part('g', "VomCong", Dark).Part('h', "ThapGiua", "B7BEC8")
                        .Part('i', "Co", Red).Part('j', "RangCuaTrai", Grey).Part('k', "RangCuaPhai", Grey)
                        .Box('a', -4, 4, 0, 3, -1, 1)
                        .Box('b', -6, -5, 0, 5, -2, 1)
                        .Box('c', 5, 6, 0, 5, -2, 1)
                        .Box('d', -6, -5, 6, 6, -2, 1).Box('d', -6, -5, 7, 7, -1, 0)
                        .Box('e', 5, 6, 6, 6, -2, 1).Box('e', 5, 6, 7, 7, -1, 0)
                        .Box('f', -1, 1, 0, 2, -2, -2)
                        .Box('g', -2, 2, 3, 3, -2, -2)
                        .Box('h', -1, 1, 4, 6, -1, 1)
                        .Box('i', 0, 0, 7, 8, 0, 0).Cell('i', 1, 8, 0)
                        .Box('j', -3, -3, 4, 4, -1, 1).Box('k', 3, 3, 4, 4, -1, 1);
                case 19: // Máy bay (mũi quay về phía camera): cánh quạt che ốc trên mũi.
                    return new VoxelModel("Máy bay")
                        .Part('a', "Than", White).Part('b', "Mui", Red).Part('c', "BuongLai", Sky).Part('d', "CanhTrai", Blue)
                        .Part('e', "CanhPhai", Blue).Part('f', "DuoiDung", Red).Part('g', "DuoiTrai", Blue).Part('h', "DuoiPhai", Blue)
                        .Part('i', "CanhQuat", Dark).Part('j', "BanhTrai", Dark).Part('k', "BanhPhai", Dark)
                        .Box('a', -1, 1, 0, 2, -4, 4)
                        .Box('b', -1, 1, 0, 2, -5, -5).Cell('b', 0, 1, -6)
                        .Box('c', -1, 1, 3, 3, -3, -1)
                        .Box('d', -6, -2, 1, 1, -1, 1).Box('e', 2, 6, 1, 1, -1, 1)
                        .Box('f', 0, 0, 3, 5, 3, 4)
                        .Box('g', -3, -2, 2, 2, 3, 4).Box('h', 2, 3, 2, 2, 3, 4)
                        .Box('i', 0, 0, -1, 3, -7, -7).Box('i', -2, 2, 1, 1, -7, -7)
                        .Box('j', -1, -1, -1, -1, -2, -1).Box('k', 1, 1, -1, -1, -2, -1);
                case 20: // Khủng long
                    return new VoxelModel("Khủng long")
                        .Part('a', "Than", Green).Part('b', "Co", Green).Part('c', "Dau", "7DDB5C").Part('d', "ChanTruocTrai", DarkGreen)
                        .Part('e', "ChanTruocPhai", DarkGreen).Part('f', "ChanSauTrai", DarkGreen).Part('g', "ChanSauPhai", DarkGreen)
                        .Part('h', "Duoi", "7DDB5C").Part('i', "Gai", Yellow).Part('j', "Bung", Cream).Part('k', "TayTrai", DarkGreen)
                        .Part('l', "TayPhai", DarkGreen).Part('m', "Mat", Dark)
                        .Box('a', -2, 2, 2, 5, -2, 3)
                        .Box('b', -1, 1, 6, 8, -3, -2)
                        .Box('c', -1, 1, 9, 10, -5, -2)
                        .Box('d', -2, -1, 0, 1, -1, 0).Box('e', 1, 2, 0, 1, -1, 0)
                        .Box('f', -2, -1, 0, 1, 2, 3).Box('g', 1, 2, 0, 1, 2, 3)
                        .Box('h', -1, 1, 3, 4, 4, 7).Box('h', 0, 0, 3, 3, 8, 9)
                        .Box('i', 0, 0, 6, 6, 0, 3).Cell('i', 0, 7, 1).Cell('i', 0, 7, 3)
                        .Box('j', -1, 1, 2, 4, -3, -3)
                        .Box('k', -2, -2, 3, 4, -4, -3).Box('l', 2, 2, 3, 4, -4, -3)
                        .Sym('m', 2, 2, 10, 10, -4, -4);
                default:
                    return null;
            }
        }
    }
}
