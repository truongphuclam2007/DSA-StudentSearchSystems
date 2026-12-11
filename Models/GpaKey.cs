namespace StudentIndex.Models;

// =====================================================================================
// GpaKey — KHÓA SẮP XẾP của cây AVL theo GPA.
//
// Vấn đề: rất nhiều sinh viên có cùng GPA (thang 0.00–4.00 chỉ có 401 mức), mà cây nhị phân
// tìm kiếm cần mỗi khóa là DUY NHẤT. Giải pháp: khóa ghép (GPA, MSSV).
//   - So GPA trước  => cây vẫn có thứ tự theo GPA (phục vụ tìm theo khoảng, top-k, hạng k).
//   - Bằng GPA thì so MSSV => phân biệt được từng sinh viên (MSSV là duy nhất).
//
// "readonly struct": kiểu giá trị bất biến — nhỏ gọn (một double + một tham chiếu), sao chép rẻ,
// không cấp phát trên heap khi tạo, và không thể bị sửa sau khi tạo (khóa đổi sẽ làm hỏng cây).
// =====================================================================================
public readonly struct GpaKey : IComparable<GpaKey>
{
    public double Gpa { get; }   // Thành phần chính: điểm trung bình (đã làm tròn 2 chữ số).
    public string Sid { get; }   // Thành phần phụ: MSSV, dùng phân xử khi trùng GPA.

    public GpaKey(double gpa, string sid)
    {
        Gpa = gpa;
        Sid = sid;
    }

    // Tạo khóa từ dữ liệu hiện tại của sinh viên. Lưu ý: phải tạo khóa TRƯỚC khi đổi GPA
    // nếu muốn xóa nút cũ khỏi cây (StudentService.Update làm đúng thứ tự này).
    public static GpaKey From(Student s) => new GpaKey(s.Gpa, s.Sid);

    // So sánh theo thứ tự từ điển trên cặp (Gpa, Sid). Trả về < 0, 0, > 0.
    public int CompareTo(GpaKey other)
    {
        int c = Gpa.CompareTo(other.Gpa);          // Bước 1: so GPA.
        if (c != 0) return c;                      // GPA khác nhau => quyết định luôn.

        // Bước 2: cùng GPA => so MSSV theo mã ký tự (ordinal): nhanh, ổn định, không phụ thuộc
        // ngôn ngữ hệ điều hành. Chú ý ordinal nghĩa là "SV10" < "SV2" và chữ hoa < chữ thường.
        return string.CompareOrdinal(Sid, other.Sid);
    }
}
