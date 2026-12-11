using System.Globalization;
using System.Text;
using StudentIndex.Core;
using StudentIndex.Models;
namespace StudentIndex.Services;

// =====================================================================================
// CsvImport — NHẬP DANH SÁCH SINH VIÊN TỪ FILE CSV (xuất từ Excel, Google Sheets...).
//
// Quy trình 2 bước, tách riêng để giao diện có thể XEM TRƯỚC kết quả rồi mới xác nhận:
//   1. Parse : đọc văn bản CSV -> một StudentService tạm ("incoming") + danh sách dòng lỗi.
//   2. Apply : gộp incoming vào dữ liệu hiện tại theo một trong hai chế độ (Merge / Replace).
//
// Bộ đọc CSV tự viết là một MÁY TRẠNG THÁI (state machine) duyệt từng ký tự một lần (O(n)),
// hỗ trợ đúng chuẩn RFC 4180: ô trong ngoặc kép, dấu "" trong ô, xuống dòng bên trong ô.
// Ngoài ra còn tự nhận biết: dấu phân cách (, ; tab), dòng "sep=", dòng tiêu đề bằng tiếng Việt
// hoặc tiếng Anh, mã hóa UTF-8 / Windows-1258, dấu phẩy thập phân kiểu Việt Nam ("3,45").
// =====================================================================================

// Chế độ nhập.
public enum ImportMode
{
    Merge,    // Gộp: thêm sinh viên mới, cập nhật sinh viên đã có; KHÔNG xóa ai.
    Replace,  // Thay thế: danh sách sau khi nhập chính là nội dung file (ai không có trong file bị loại).
}

// Kết quả bước Parse: dữ liệu đọc được (đã kiểm tra hợp lệ, không trùng MSSV) + các dòng bị bỏ qua kèm lý do.
public record CsvParseResult(StudentService Incoming, DynamicArray<string> Skipped);

// Kết quả bước Apply: dịch vụ sau khi nhập + thống kê để báo cho người dùng.
public record CsvImportResult(
    StudentService Service, ImportMode Mode,
    int Added, int Updated, int Unchanged, int Removed, // Số sinh viên thêm mới / được sửa / giữ nguyên / bị loại (Replace).
    DynamicArray<string> Skipped);

public static class CsvImport
{
    // Tiện ích: Parse rồi Apply ngay (không qua bước xem trước).
    public static CsvImportResult Import(StudentService current, string csvText, ImportMode mode) =>
        Apply(current, Parse(csvText), mode);

    // BƯỚC 1: phân tích văn bản CSV.
    public static CsvParseResult Parse(string csvText)
    {
        var incoming = new StudentService();        // Dùng chính StudentService để chứa dữ liệu => tận dụng sẵn kiểm tra hợp lệ và chống trùng MSSV.
        var skipped = new DynamicArray<string>();
        var records = ReadRecords(csvText);                 // Tách thành các bản ghi (mảng ô) kèm số dòng.
        if (records.Count == 0) return new CsvParseResult(incoming, skipped); // File rỗng.

        int idCol = 0, nameCol = 1, gpaCol = 2, first = 0;  // Mặc định: cột 0 = MSSV, 1 = họ tên, 2 = GPA; dữ liệu bắt đầu từ bản ghi 0.
        // Bản ghi đầu là dòng tiêu đề? Có => lấy vị trí cột theo tên cột và bỏ qua dòng đó (first = 1).
        if (TryReadHeader(records[0].Fields, out int hId, out int hName, out int hGpa))
            (idCol, nameCol, gpaCol, first) = (hId, hName, hGpa, 1);
        else
            // Không có tiêu đề => đoán cột GPA (có file chèn thêm cột lớp, ngày sinh... trước cột điểm).
            gpaCol = GuessGpaColumn(records);
        int needed = Math.Max(idCol, Math.Max(nameCol, gpaCol)) + 1; // Số ô tối thiểu một dòng phải có.

        for (int i = first; i < records.Count; i++)
        {
            var (line, f) = records[i];   // line: số dòng trong file (để báo lỗi); f: các ô.
            if (IsBlank(f)) continue;          // Bỏ qua dòng trống (vd dòng cuối file, hoặc ;;; do Excel xuất).
            try
            {
                if (f.Length < needed)
                    throw new ArgumentException($"Thiếu cột (có {f.Length}, cần {needed}).");
                // Insert tự kiểm tra MSSV/tên rỗng, GPA ngoài [0, 4] và trùng MSSV trong chính file.
                incoming.Insert(f[idCol], f[nameCol], ParseGpa(f[gpaCol]));
            }
            // Chỉ bắt lỗi DỮ LIỆU: một dòng sai không làm hỏng cả file, các dòng khác vẫn được nhập.
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                skipped.Add($"Dòng {line}: {FirstLine(e.Message)}");
            }
        }
        return new CsvParseResult(incoming, skipped);
    }

    // Giải mã byte của file thành chuỗi. Thử UTF-8 "nghiêm ngặt" trước (gặp byte sai thì ném lỗi);
    // nếu thất bại thì file nhiều khả năng là Windows-1258 (bảng mã tiếng Việt của Excel đời cũ).
    public static string Decode(byte[] bytes)
    {
        try
        {
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            // Bỏ ký tự BOM (U+FEFF) ở đầu nếu có — Excel hay thêm ký tự vô hình này vào file UTF-8.
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            // .NET Core mặc định không có bảng mã Windows => phải đăng ký thêm trước khi dùng.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            // Windows-1258 lưu dấu thanh tách rời chữ cái => chuẩn hóa về NFC (chữ dựng sẵn) như dữ liệu thường.
            return Encoding.GetEncoding(1258).GetString(bytes).Normalize(NormalizationForm.FormC);
        }
    }

    // BƯỚC 2: áp dụng dữ liệu đã phân tích vào dữ liệu hiện tại.
    public static CsvImportResult Apply(StudentService current, CsvParseResult parsed, ImportMode mode)
    {
        var incoming = parsed.Incoming;
        int added = 0, updated = 0, unchanged = 0, removed = 0;

        if (mode == ImportMode.Replace)
        {
            // Chống tai nạn: file lỗi hoàn toàn mà vẫn "thay thế" thì sẽ xóa sạch danh sách.
            if (incoming.Count == 0)
                throw new ArgumentException("File không có dòng hợp lệ nào — không thay thế để tránh xóa hết danh sách.");
            // Chỉ ĐẾM để báo cáo (so từng sinh viên mới với dữ liệu cũ), không sửa current.
            foreach (var s in incoming.ListAll())
            {
                var old = current.FindById(s.Sid);
                if (old == null) added++;
                else if (SameData(old, s)) unchanged++;
                else updated++;
            }
            removed = current.Count - updated - unchanged; // Người cũ không có trong file = tổng cũ - (người được giữ lại).
            return new CsvImportResult(incoming, mode, added, updated, unchanged, removed, parsed.Skipped); // Thay thế = dùng luôn incoming làm dữ liệu mới.
        }

        // Chế độ Merge: với mỗi sinh viên trong file — chưa có thì thêm, khác dữ liệu thì cập nhật, giống hệt thì bỏ qua.
        foreach (var s in incoming.ListAll())
        {
            var old = current.FindById(s.Sid);
            if (old == null) { current.Insert(s.Sid, s.HoTen, s.Gpa); added++; }
            else if (SameData(old, s)) unchanged++;
            else { current.Update(s.Sid, s.HoTen, s.Gpa); updated++; }
        }
        return new CsvImportResult(current, mode, added, updated, unchanged, removed, parsed.Skipped);
    }

    // Hai bản ghi cùng MSSV có giống nhau về nội dung không (để đếm "giữ nguyên" thay vì "cập nhật").
    private static bool SameData(Student a, Student b) => a.HoTen == b.HoTen && a.Gpa == b.Gpa;

    // BỘ ĐỌC CSV dạng máy trạng thái. Trạng thái chính là inQuotes (đang ở trong ô có ngoặc kép hay không):
    //   - Ngoài ngoặc : dấu phân cách => kết thúc ô; xuống dòng => kết thúc bản ghi; '"' ở đầu ô => vào ngoặc.
    //   - Trong ngoặc : mọi ký tự (kể cả dấu phân cách, xuống dòng) đều thuộc ô; '""' => một dấu '"';
    //                   '"' đơn => ra khỏi ngoặc.
    // Trả về danh sách (số dòng bắt đầu của bản ghi, mảng các ô).
    internal static DynamicArray<(int Line, string[] Fields)> ReadRecords(string text)
    {
        var records = new DynamicArray<(int, string[])>();
        // Bỏ BOM ở đầu (nếu người gọi chưa bỏ).
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];

        int pos = 0, line = 1;   // pos: vị trí đang đọc; line: số dòng hiện tại (đếm từ 1).
        char sep;                 // Dấu phân cách ô.
        // Excel cho phép dòng đầu "sep=;" để khai báo dấu phân cách. Có thì dùng nó và bỏ dòng đó.
        if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4 && text[4] is not ('\r' or '\n'))
        {
            sep = text[4];                                    // Ký tự ngay sau "sep=".
            pos = 5;
            while (pos < text.Length && text[pos] is not ('\r' or '\n')) pos++; // Bỏ phần còn lại của dòng.
            pos = SkipNewline(text, pos, ref line);
        }
        else sep = DetectSeparator(text);        // Không khai báo => tự đoán.

        var fields = new DynamicArray<string>();
        var cell = new StringBuilder();              // Ô đang đọc dở.
        bool inQuotes = false;
        int recordLine = line;                // Dòng bắt đầu của bản ghi hiện tại (ô có xuống dòng làm bản ghi trải nhiều dòng).

        while (pos < text.Length)
        {
            char c = text[pos];
            // --- Trạng thái TRONG ngoặc kép ---
            if (inQuotes)
            {
                if (c == '"')
                {
                    // Hai dấu nháy liền nhau "" là cách viết một dấu nháy bên trong ô.
                    if (pos + 1 < text.Length && text[pos + 1] == '"') { cell.Append('"'); pos += 2; continue; }
                    inQuotes = false; pos++; continue;                  // Nháy đơn => đóng ngoặc.
                }
                if (c == '\n') line++;                         // Xuống dòng bên trong ô vẫn tính số dòng.
                cell.Append(c); pos++;
            }
            // --- Trạng thái NGOÀI ngoặc kép ---
            // Dấu nháy chỉ mở ngoặc khi ở ĐẦU ô; ở giữa ô (vd: 12"3) thì coi là ký tự thường.
            else if (c == '"' && cell.Length == 0) { inQuotes = true; pos++; }
            else if (c == sep) { fields.Add(cell.ToString()); cell.Clear(); pos++; } // Hết một ô.
            else if (c is '\r' or '\n')                                     // Hết một bản ghi.
            {
                fields.Add(cell.ToString()); cell.Clear();
                records.Add((recordLine, fields.ToArray()));
                fields = new DynamicArray<string>();     // Bắt đầu bản ghi mới.
                pos = SkipNewline(text, pos, ref line);
                recordLine = line;                   // Bản ghi mới bắt đầu ở dòng kế tiếp.
            }
            else { cell.Append(c); pos++; }                       // Ký tự thường => thêm vào ô.
        }
        // File không kết thúc bằng xuống dòng => chốt bản ghi cuối (nếu nó có nội dung).
        if (cell.Length > 0 || fields.Count > 0 || inQuotes)
        {
            fields.Add(cell.ToString());
            records.Add((recordLine, fields.ToArray()));
        }
        return records;
    }

    // Bỏ qua một ký hiệu xuống dòng: "\r\n" (Windows), "\n" (Unix) hoặc "\r" (Mac cũ) — và tăng số dòng.
    private static int SkipNewline(string text, int pos, ref int line)
    {
        if (pos < text.Length && text[pos] == '\r') pos++;
        if (pos < text.Length && text[pos] == '\n') pos++;
        line++;
        return pos;
    }

    // Đoán dấu phân cách bằng cách ĐẾM dấu phẩy / chấm phẩy / tab trên dòng đầu tiên (bỏ qua phần
    // trong ngoặc kép). Excel bản tiếng Việt hay xuất ";" vì dấu phẩy đã dùng làm dấu thập phân.
    private static char DetectSeparator(string text)
    {
        int comma = 0, semi = 0, tab = 0;
        bool inQuotes = false;
        foreach (char c in text)
        {
            if (c == '"') inQuotes = !inQuotes;      // Vào/ra ngoặc kép.
            else if (inQuotes) continue;
            else if (c is '\r' or '\n') break;      // Chỉ xét dòng đầu.
            else if (c == ',') comma++;
            else if (c == ';') semi++;
            else if (c == '\t') tab++;
        }
        if (semi > comma && semi >= tab) return ';'; // Nhiều ";" nhất.
        if (tab > comma && tab > semi) return '\t';  // Nhiều tab nhất.
        return ',';                                       // Mặc định: dấu phẩy (chuẩn CSV).
    }

    // Nhận diện dòng tiêu đề: tìm vị trí cột MSSV, họ tên, GPA theo tên cột.
    //   - Không ô nào giống tên cột    => không phải tiêu đề (trả false, dòng đó là dữ liệu).
    //   - Có một phần nhưng thiếu cột  => báo lỗi rõ ràng thay vì đọc sai cột.
    private static bool TryReadHeader(string[] cells, out int id, out int name, out int gpa)
    {
        id = name = gpa = -1;                  // -1 = chưa tìm thấy.
        for (int i = 0; i < cells.Length; i++)
        {
            switch (HeaderKey(cells[i]))
            {
                case "id": if (id < 0) id = i; break;      // Nhiều cột trùng loại => lấy cột đầu tiên.
                case "name": if (name < 0) name = i; break;
                case "gpa": if (gpa < 0) gpa = i; break;
            }
        }
        if (id < 0 && name < 0 && gpa < 0) return false;
        if (id < 0 || name < 0 || gpa < 0)
        {
            var missing = new DynamicArray<string>();
            if (id < 0) missing.Add("MSSV");
            if (name < 0) missing.Add("Họ tên");
            if (gpa < 0) missing.Add("GPA");
            throw new ArgumentException($"Dòng tiêu đề thiếu cột: {string.Join(", ", missing.ToArray())}.");
        }
        return true;
    }

    // Chuẩn hóa tên cột rồi tra bảng từ đồng nghĩa: bỏ dấu + chữ thường (Fold), rồi chỉ giữ chữ và số.
    // Vd "Mã SV" -> "masv" -> "id"; "Họ và tên" -> "hovaten" -> "name"; "Điểm TB" -> "diemtb" -> "gpa".
    // Tên cột không có trong bảng (vd "Lớp") => null, tức là cột bị bỏ qua.
    private static string? HeaderKey(string cell)
    {
        var sb = new StringBuilder();
        foreach (char c in VietnameseText.Fold(cell))
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString() switch
        {
            "sid" or "mssv" or "masv" or "masosinhvien" or "maso" or "id" or "studentid" => "id",
            "hoten" or "hovaten" or "ten" or "name" or "fullname" or "tensinhvien" => "name",
            "gpa" or "diem" or "diemtb" or "diemtrungbinh" => "gpa",
            _ => null,
        };
    }

    // Thử các cột 2..7, chọn cột có nhiều giá trị "giống GPA" (số trong [0, 4]) nhất. Hòa thì giữ cột 2.
    private static int GuessGpaColumn(DynamicArray<(int Line, string[] Fields)> records)
    {
        int best = 2, bestHits = GpaHits(records, 2);
        for (int col = 3; col < 8; col++)
        {
            int hits = GpaHits(records, col);
            if (hits > bestHits) (best, bestHits) = (col, hits);
        }
        return best;
    }

    // Đếm trong tối đa 50 dòng không trống đầu tiên (đủ để đoán, không cần đọc hết file lớn)
    // có bao nhiêu ô ở cột col là số trong [0, 4]. Chấp nhận dấu phẩy thập phân ("3,45").
    private static int GpaHits(DynamicArray<(int Line, string[] Fields)> records, int col)
    {
        int hits = 0, seen = 0;
        for (int i = 0; i < records.Count && seen < 50; i++)
        {
            var f = records[i].Fields;
            if (IsBlank(f)) continue;
            seen++;
            if (col < f.Length && double.TryParse(f[col].Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var g)
                && g >= 0 && g <= 4) hits++;
        }
        return hits;
    }

    // Đọc GPA: chấp nhận cả "3.45" và "3,45" (đổi phẩy thành chấm rồi đọc theo InvariantCulture,
    // để kết quả không phụ thuộc cài đặt vùng của máy). Kiểm tra khoảng [0, 4] do Student.Validate làm.
    private static double ParseGpa(string text)
    {
        var t = text.Trim();
        if (t.Length == 0) throw new ArgumentException("GPA rỗng.");
        if (double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return v;
        throw new ArgumentException($"GPA không phải là số: \"{t}\".");
    }

    // Dòng trống = mọi ô đều rỗng hoặc chỉ có khoảng trắng.
    private static bool IsBlank(string[] fields)
    {
        foreach (var f in fields) if (!string.IsNullOrWhiteSpace(f)) return false;
        return true;
    }

    // Rút gọn thông báo lỗi: bỏ đuôi " (Parameter 'gpa')" mà ArgumentException tự thêm vào.
    private static string FirstLine(string msg)
    {
        int i = msg.IndexOf(" (Parameter", StringComparison.Ordinal);
        return i >= 0 ? msg[..i] : msg;
    }
}
