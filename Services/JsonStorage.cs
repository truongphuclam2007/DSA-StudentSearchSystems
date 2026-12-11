using System.Text.Json;
using System.Text.Json.Serialization;
using StudentIndex.Core;
namespace StudentIndex.Services;

// =====================================================================================
// JsonStorage — LƯU / ĐỌC danh sách sinh viên ra file JSON.
//
// Định dạng file: một mảng JSON, mỗi phần tử là { "sid": ..., "hoTen": ..., "gpa": ... }.
// Ghi an toàn kiểu "ghi tạm rồi đổi tên" (atomic write): nếu chương trình tắt đột ngột giữa
// chừng thì file cũ vẫn nguyên vẹn, không bao giờ còn lại một file JSON ghi dở.
// =====================================================================================
public static class JsonStorage
{
    // Một dòng trong file JSON. Các trường cho phép null vì file có thể do người khác sửa tay.
    internal record Row(string? Sid, string? HoTen, double Gpa)
    {
        // Tương thích ngược: file cũ dùng tên trường "mssv" thay cho "sid" (trước khi đổi tên).
        // Khi ĐỌC thì nhận cả hai; khi GHI thì bỏ trường này nếu null => file mới chỉ có "sid".
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Mssv { get; init; }
    }

    // Cấu hình serializer, tạo một lần dùng chung (tạo mới mỗi lần sẽ chậm do phải dựng lại cache nội bộ).
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,                               // Xuống dòng + thụt lề cho dễ đọc bằng mắt.
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,  // HoTen -> "hoTen", Sid -> "sid".
        PropertyNameCaseInsensitive = true,                 // Khi đọc: "HOTEN", "hoten"... đều nhận.
        // Ghi thẳng ký tự tiếng Việt ("Nguyễn") thay vì mã thoát "ễ" => file đọc được bằng mắt.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Lưu toàn bộ dịch vụ ra file = chụp dữ liệu + ghi file.
    public static void Save(StudentService service, string path) => Write(Snapshot(service), path);

    // CHỤP ẢNH dữ liệu hiện tại thành mảng Row (nhanh, trong bộ nhớ; ListAll chỉ giữ khóa của
    // StudentService trong lúc sao chép). Tách riêng khỏi bước ghi file: phần ghi đĩa chậm (Write)
    // làm việc trên ảnh chụp nên không chặn người dùng — UI/AppState gọi cả hai trong luồng nền.
    public static SaveData Snapshot(StudentService service)
    {
        var all = service.ListAll();                        // Danh sách theo MSSV tăng dần => file ổn định giữa các lần lưu.
        var rows = new Row[all.Count];
        for (int i = 0; i < all.Count; i++) rows[i] = new Row(all[i].Sid, all[i].HoTen, all[i].Gpa); // Sao chép giá trị.
        return new SaveData(rows);
    }

    // Ghi ảnh chụp ra đĩa theo kiểu atomic.
    public static void Write(SaveData snapshot, string path)
    {
        string tmp = path + ".tmp";                         // Ghi vào file tạm trước.
        using (var stream = File.Create(tmp)) JsonSerializer.Serialize(stream, snapshot.Rows, Options); // "using" đảm bảo đóng file.
        File.Move(tmp, path, overwrite: true);              // Đổi tên đè lên file thật: thao tác gần như tức thời.
    }

    // Ảnh chụp dữ liệu; mảng Rows là internal để bên ngoài không sửa được nội dung, chỉ xem Count.
    public sealed class SaveData
    {
        internal Row[] Rows { get; }
        internal SaveData(Row[] rows) => Rows = rows;
        public int Count => Rows.Length;
    }

    // Đọc file JSON và dựng một StudentService mới. Dòng không hợp lệ (thiếu MSSV, GPA ngoài [0, 4],
    // trùng MSSV...) được BỎ QUA và ghi lý do vào Skipped, thay vì làm hỏng cả lần đọc.
    public static (StudentService Service, DynamicArray<string> Skipped) Load(string path)
    {
        var service = new StudentService();
        var skipped = new DynamicArray<string>();
        var rows = JsonSerializer.Deserialize<Row[]>(File.ReadAllText(path), Options) ?? []; // File chứa "null" => coi như rỗng.
        for (int i = 0; i < rows.Length; i++)
        {
            // Ưu tiên "sid", không có thì dùng "mssv" (file cũ), không có nữa thì "" (Validate sẽ báo lỗi).
            try { service.Insert(rows[i].Sid ?? rows[i].Mssv ?? "", rows[i].HoTen ?? "", rows[i].Gpa); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException) // Chỉ bắt lỗi dữ liệu; lỗi khác vẫn ném ra.
            {
                skipped.Add($"Dòng {i + 1}: {e.Message}");  // Đánh số dòng từ 1 cho dễ hiểu với người dùng.
            }
        }
        return (service, skipped);
    }
}
