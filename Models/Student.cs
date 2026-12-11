using System.Text.RegularExpressions;   // Regex dùng để gộp khoảng trắng trong họ tên.
using StudentIndex.Core;

namespace StudentIndex.Models;

// =====================================================================================
// Student — MÔ HÌNH DỮ LIỆU một sinh viên: MSSV, họ tên, GPA (thang 4).
//
// Bất biến (luôn đúng với mọi đối tượng Student):
//   - Sid đã Trim và khác rỗng; không bao giờ đổi sau khi tạo (là khóa của bảng băm).
//   - HoTen đã Trim, khoảng trắng liên tiếp gộp thành 1 dấu cách, khác rỗng.
//   - Gpa thuộc [0, 4] và đã làm tròn 2 chữ số thập phân.
//
// HoTen và Gpa có setter "internal": chỉ code trong cùng project (StudentService) được sửa,
// vì mỗi lần sửa phải đồng bộ lại các chỉ mục (cây AVL, Trie, mảng đã sắp). Code bên ngoài
// mà sửa trực tiếp sẽ làm các cấu trúc dữ liệu đó sai lệch.
// =====================================================================================
public class Student
{
    public string Sid { get; }           // Mã số sinh viên — chỉ có getter => bất biến.
    public string HoTen
    {
        get => _hoTen;
        internal set => _hoTen = value;  // Chỉ StudentService đổi tên (sau khi gỡ khỏi các chỉ mục).
    }
    public double Gpa { get; internal set; } // Tương tự: chỉ StudentService đổi GPA.

    private string _hoTen = "";          // Trường lưu trữ thật của HoTen.
    private NameKeyCache? _nameKey;      // Bộ nhớ đệm khóa sắp xếp theo tên (tính lười, xem NameKey).

    // Cặp (tên đã dùng để tính, khóa tương ứng). Dùng record bất biến để đọc/ghi nguyên khối:
    // luồng khác chỉ thấy cặp cũ hoặc cặp mới, không bao giờ thấy nửa cũ nửa mới.
    private sealed record NameKeyCache(string Name, string Key);

    // Khóa sắp xếp tiếng Việt theo tên (VietnameseText.MakeNameKey) — tính một lần rồi lưu lại.
    // Sắp xếp hàng triệu sinh viên theo tên cần ~n·log n phép so sánh; nếu mỗi lần so lại phải
    // tính khóa thì rất chậm. Nhờ cache, mỗi phép so sánh chỉ còn là so ordinal hai chuỗi.
    internal string NameKey
    {
        get
        {
            string name = _hoTen;        // Đọc tên hiện tại một lần (tránh tên đổi giữa chừng).
            var c = _nameKey;            // Đọc cache một lần.
            // Cache còn hợp lệ nếu nó được tính cho CHÍNH đối tượng chuỗi tên này (so tham chiếu: O(1)).
            // Khi tên bị đổi, _hoTen trỏ tới chuỗi khác => cache tự động bị coi là cũ.
            if (c != null && ReferenceEquals(c.Name, name)) return c.Key;
            string key = VietnameseText.MakeNameKey(name); // Cache cũ/chưa có => tính mới.
            _nameKey = new NameKeyCache(name, key);        // Lưu lại cho lần sau.
            return key;
        }
    }

    // Hàm khởi tạo: kiểm tra + chuẩn hóa dữ liệu trước khi gán (gán bộ ba bằng tuple deconstruction).
    public Student(string sid, string hoTen, double gpa)
    {
        (Sid, HoTen, Gpa) = Validate(sid, hoTen, gpa);
    }

    // Kiểm tra hợp lệ và trả về dữ liệu đã chuẩn hóa; ném ArgumentException nếu sai.
    // Để public static để StudentService dùng lại khi cập nhật (kiểm tra trước, sửa sau).
    public static (string Sid, string HoTen, double Gpa) Validate(string sid, string hoTen, double gpa)
    {
        if (string.IsNullOrWhiteSpace(sid))             // null, "" hoặc toàn khoảng trắng.
            throw new ArgumentException("MSSV không được rỗng.", nameof(sid));
        if (string.IsNullOrWhiteSpace(hoTen))
            throw new ArgumentException("Họ tên không được rỗng.", nameof(hoTen));
        // NaN phải kiểm tra riêng: mọi phép so sánh với NaN đều false nên "gpa < 0 || gpa > 4" không bắt được.
        if (double.IsNaN(gpa) || gpa < 0 || gpa > 4)
            throw new ArgumentException("GPA phải nằm trong [0, 4].", nameof(gpa));
        // Chuẩn hóa: cắt khoảng trắng MSSV; họ tên cắt đầu/cuối + gộp mọi chuỗi khoảng trắng (\s+) thành 1 dấu cách;
        // GPA làm tròn 2 chữ số.
        return (sid.Trim(), Regex.Replace(hoTen.Trim(), @"\s+", " "), RoundGpa(gpa));
    }

    // Làm tròn 2 chữ số thập phân, kiểu "làm tròn ra xa số 0" (2.125 -> 2.13) như cách làm tròn
    // thông thường ở trường học (mặc định của .NET là làm tròn về số chẵn: 2.125 -> 2.12).
    public static double RoundGpa(double gpa) => Math.Round(gpa, 2, MidpointRounding.AwayFromZero);

    // Chuỗi hiển thị, vd "SV01 | Nguyễn Văn An | 3.50" (GPA luôn 2 chữ số thập phân).
    public override string ToString() => $"{Sid} | {HoTen} | {Gpa:0.00}";
}
