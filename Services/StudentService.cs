using System.Diagnostics;
using StudentIndex.Core;
using StudentIndex.Models;
namespace StudentIndex.Services;

// =====================================================================================
// StudentService — LỚP ĐIỀU PHỐI: giữ CÙNG MỘT tập sinh viên trong nhiều cấu trúc dữ liệu,
// mỗi cấu trúc tối ưu cho một kiểu truy vấn:
//
//   Cấu trúc               Phục vụ                                   Độ phức tạp
//   -------------------    ----------------------------------------  -------------------
//   StudentHashTable       tìm/xóa theo MSSV, kiểm tra trùng MSSV     O(1) trung bình
//   OrderStatisticAvl      theo GPA: khoảng, top-k, hạng k, đếm       O(log n) (+ số kết quả)
//   NameTrie               gợi ý theo tiền tố họ tên                  O(|tiền tố| + kết quả)
//   SortedArray (x2)       liệt kê theo MSSV / theo tên               O(n) sao chép, không sắp lại
//
// Các cấu trúc chỉ lưu THAM CHIẾU tới cùng các đối tượng Student (không nhân bản dữ liệu).
// Mọi thao tác ghi (Insert/Delete/Update) phải cập nhật TẤT CẢ cấu trúc cho đồng bộ.
//
// An toàn đa luồng: giao diện web có thể gọi từ nhiều luồng, nên mọi truy cập dữ liệu đều nằm
// trong lock (_sync). Quy ước: hàm public lấy khóa rồi gọi hàm "...Locked" làm việc thật.
// =====================================================================================
public class StudentService
{
    private readonly StudentHashTable _byId = new();   // Chỉ mục theo MSSV — cũng là "nguồn sự thật" về ai đang tồn tại.
    private readonly OrderStatisticAvl _byGpa = new(); // Chỉ mục theo GPA.
    private readonly NameTrie _byName = new();         // Chỉ mục tiền tố họ tên.

    // Hai danh sách đã sắp, tạo LƯỜI: chỉ dựng khi lần đầu cần liệt kê (null = chưa dựng).
    // Khi đã dựng thì được cập nhật dần theo từng thao tác ghi thay vì sắp lại từ đầu.
    private SortedArray<Student>? _sortedById, _sortedByName;

    // Tổng GPA tính theo đơn vị 1/100 (số nguyên). Dùng số nguyên để cộng/trừ hàng triệu lần
    // mà không tích lũy sai số làm tròn của double. Nhờ đó GPA trung bình tính được trong O(1).
    private long _gpaHundredths;

    private readonly Lock _sync = new();   // Khóa bảo vệ toàn bộ dữ liệu (kiểu Lock của .NET 9+).
    private long _version;                 // Tăng sau MỖI thao tác ghi; dùng để phát hiện dữ liệu đã đổi (xem PrepareSortedLists).

    public int Count => _byId.Count;       // Số sinh viên.

    // GPA trung bình = tổng (đơn vị 1/100) / 100 / số sinh viên. Không có ai thì trả 0 (tránh chia cho 0).
    public double AverageGpa => Count == 0 ? 0 : _gpaHundredths / 100.0 / Count;

    // Đổi GPA sang số nguyên phần trăm: 3.45 -> 345. Math.Round để khử sai số nhị phân (3.45*100 = 344.99999...).
    private static long Hundredths(double gpa) => (long)Math.Round(gpa * 100);

    // THÊM sinh viên. Kiểm tra/chuẩn hóa dữ liệu (new Student) NGOÀI khóa để giữ khóa ngắn nhất có thể.
    public Student Insert(string sid, string hoTen, double gpa)
    {
        var s = new Student(sid, hoTen, gpa);  // Ném ArgumentException nếu dữ liệu sai.
        lock (_sync) return InsertLocked(s);
    }

    private Student InsertLocked(Student s)
    {
        // Thêm vào bảng băm TRƯỚC: nó vừa thêm vừa kiểm tra trùng MSSV. Nếu trùng thì dừng ngay,
        // các cấu trúc khác chưa bị đụng tới => dữ liệu vẫn nhất quán.
        if (!_byId.Add(s)) throw new InvalidOperationException($"MSSV {s.Sid} đã tồn tại.");
        _byGpa.Insert(s);                    // O(log n).
        _byName.Insert(s);                   // O(độ dài tên).
        _sortedById?.Add(s);                 // "?." : chỉ cập nhật nếu danh sách đã được dựng. O(n) dời phần tử.
        _sortedByName?.Add(s);
        _gpaHundredths += Hundredths(s.Gpa); // Cập nhật tổng để tính trung bình.
        _version++;                          // Đánh dấu dữ liệu đã thay đổi.
        return s;
    }

    // XÓA sinh viên theo MSSV. expectedName (tùy chọn) là lớp bảo vệ: người dùng nhập kèm tên,
    // nếu tên không khớp với MSSV thì từ chối xóa — tránh xóa nhầm do gõ sai MSSV.
    public Student Delete(string sid, string? expectedName = null)
    {
        lock (_sync) return DeleteLocked(sid, expectedName);
    }

    private Student DeleteLocked(string sid, string? expectedName)
    {
        var s = Require(sid);                // Không có MSSV => KeyNotFoundException.
        if (!string.IsNullOrWhiteSpace(expectedName) && !NameMatches(s, expectedName))
            throw new ArgumentException(
                $"MSSV {s.Sid} là của \"{s.HoTen}\", không khớp với tên đã nhập \"{expectedName.Trim()}\". Không xóa.");

        // Gỡ khỏi mọi cấu trúc. Với cây AVL phải dùng khóa (GPA, MSSV) HIỆN TẠI của sinh viên.
        _byId.Remove(s.Sid);
        _byGpa.Remove(GpaKey.From(s));
        _byName.Remove(s);
        _sortedById?.Remove(s);
        _sortedByName?.Remove(s);
        _gpaHundredths -= Hundredths(s.Gpa);
        _version++;
        return s;                            // Trả về sinh viên đã xóa (để giao diện hiển thị / hoàn tác).
    }

    // So tên không phân biệt hoa thường và khoảng trắng thừa, nhưng VẪN phân biệt dấu
    // ("Lê" khác "Le") — vì đây là bước xác nhận trước khi xóa nên cần chặt chẽ.
    public static bool NameMatches(Student s, string name) => VietnameseText.Clean(s.HoTen) == VietnameseText.Clean(name);

    // CẬP NHẬT tên và/hoặc GPA (tham số null = giữ nguyên giá trị cũ).
    public Student Update(string sid, string? hoTen = null, double? gpa = null)
    {
        lock (_sync) return UpdateLocked(sid, hoTen, gpa);
    }

    private Student UpdateLocked(string sid, string? hoTen, double? gpa)
    {
        var s = Require(sid);
        // Kiểm tra + chuẩn hóa giá trị mới TRƯỚC khi sửa bất cứ gì: nếu không hợp lệ thì ném lỗi
        // khi dữ liệu còn nguyên. "??" : null thì lấy giá trị hiện tại. "_" : bỏ qua MSSV trả về.
        var (_, newName, newGpa) = Student.Validate(s.Sid, hoTen ?? s.HoTen, gpa ?? s.Gpa);

        if (newGpa != s.Gpa)                   // Chỉ đụng tới cây AVL khi GPA thực sự đổi.
        {
            // Khóa của cây chứa GPA, nên KHÔNG được sửa GPA khi nút còn trong cây (cây sẽ sai thứ tự).
            // Quy trình chuẩn: gỡ theo khóa cũ -> sửa -> chèn lại theo khóa mới.
            _byGpa.Remove(GpaKey.From(s));
            _gpaHundredths += Hundredths(newGpa) - Hundredths(s.Gpa); // Cộng phần chênh lệch vào tổng.
            s.Gpa = newGpa;
            _byGpa.Insert(s);
        }
        if (newName != s.HoTen)                // Tương tự cho tên: Trie và danh sách theo tên dùng tên làm khóa.
        {
            _byName.Remove(s);                 // Gỡ theo tên CŨ (Trie tính khóa từ s.HoTen hiện tại).
            _sortedByName?.Remove(s);
            s.HoTen = newName;
            _byName.Insert(s);                 // Chèn lại theo tên MỚI.
            _sortedByName?.Add(s);
        }
        // MSSV không đổi nên bảng băm và danh sách theo MSSV không cần cập nhật.
        _version++;
        return s;
    }

    // Tìm theo MSSV (bỏ khoảng trắng thừa người dùng gõ). Trả null nếu không có.
    public Student? FindById(string sid)
    {
        lock (_sync) return _byId.Find(sid.Trim());
    }

    // Tìm theo GPA: hoặc đúng một giá trị (gpa), hoặc theo khoảng [low, high] (thiếu cận thì lấy 0 / 4).
    // Kết quả sắp theo GPA giảm dần, cùng GPA thì theo tên.
    public DynamicArray<Student> FindByGpa(double? gpa = null, double? low = null, double? high = null)
    {
        if (gpa != null && (low != null || high != null))
            throw new ArgumentException("Chỉ truyền gpa hoặc khoảng low/high, không cả hai.");
        double lo = Student.RoundGpa(gpa ?? low ?? 0.0), hi = Student.RoundGpa(gpa ?? high ?? 4.0);
        DynamicArray<Student> found;
        lock (_sync)
        {
            int k = _byGpa.CountInRange(lo, hi); // Đếm trước số kết quả: O(log n), chưa cần lấy ra.
            // CHỌN THUẬT TOÁN theo kích thước kết quả:
            //  - Kết quả LỚN (>= 1/8 tổng số) và đã có danh sách theo tên: dùng counting sort O(n)
            //    — rẻ hơn lấy k phần tử rồi MergeSort O(k log k) khi k gần bằng n.
            //  - Kết quả NHỎ: lấy từ cây AVL O(log n + k) rồi sắp k phần tử đó.
            if (_sortedByName != null && k >= Count / 8 && k > 0)
                return CountingSortByGpaDesc(_sortedByName, lo, hi, k);
            found = _byGpa.FindRange(lo, hi);
        }
        // Sắp NGOÀI khóa (đã có bản sao riêng) để không chặn các luồng khác trong lúc sắp.
        return Sorted(WithNameKeys(found.ToArray()), CompareByGpaDescThenName);
    }

    // COUNTING SORT (sắp xếp đếm) theo GPA giảm dần, ổn định.
    // GPA chỉ có 401 mức (0.00..4.00 => 0..400 phần trăm) nên đếm bằng mảng 401 ô thay vì so sánh.
    // Duyệt đầu vào theo thứ tự TÊN; vì counting sort ổn định nên trong cùng một mức GPA, thứ tự tên
    // được giữ nguyên => kết quả "GPA giảm dần, rồi theo tên" mà không cần phép so sánh nào. O(n + 401).
    private static DynamicArray<Student> CountingSortByGpaDesc(SortedArray<Student> byName, double lo, double hi, int expected)
    {
        const int Levels = 401;                            // Số mức GPA có thể có.
        long loH = Math.Max(0, Hundredths(lo)), hiH = Math.Min(Levels - 1, Hundredths(hi)); // Kẹp khoảng vào [0, 400].
        var count = new int[Levels];                       // Bước 1: ĐẾM số sinh viên ở mỗi mức GPA.
        for (int i = 0; i < byName.Count; i++)
        {
            long g = Hundredths(byName[i].Gpa);
            if (g >= loH && g <= hiH) count[g]++;          // Chỉ đếm sinh viên trong khoảng cần tìm.
        }
        // Bước 2: TỔNG TIỀN TỐ theo chiều GIẢM DẦN: next[g] = vị trí bắt đầu của nhóm GPA g trong kết quả
        // = tổng số sinh viên có GPA lớn hơn g. Duyệt từ 400 về 0 để nhóm GPA cao đứng đầu.
        var next = new int[Levels];
        int total = 0;
        for (int g = Levels - 1; g >= 0; g--) { next[g] = total; total += count[g]; }

        var result = new Student[total];                   // Bước 3: PHÂN PHỐI từng sinh viên vào đúng chỗ.
        for (int i = 0; i < byName.Count; i++)
        {
            var s = byName[i];
            long g = Hundredths(s.Gpa);
            if (g >= loH && g <= hiH) result[next[g]++] = s; // Ghi vào vị trí trống kế tiếp của nhóm g.
        }
        Debug.Assert(total == expected);                   // Kiểm tra (chỉ ở bản Debug): khớp với số đếm từ cây AVL.
        return DynamicArray<Student>.From(result);
    }

    // Đếm số sinh viên có GPA trong [low, high] — O(log n) nhờ Size trong cây AVL.
    public int CountByGpa(double? low = null, double? high = null)
    {
        lock (_sync) return _byGpa.CountInRange(low ?? 0.0, high ?? 4.0);
    }

    // k sinh viên GPA cao nhất — O(log n + k).
    public DynamicArray<Student> TopK(int k)
    {
        if (k < 0) throw new ArgumentException("K phải là số nguyên ≥ 0.");
        lock (_sync) return _byGpa.TopK(k);
    }

    // Sinh viên có GPA cao thứ k (k = 1 là cao nhất) — O(log n).
    public Student SelectKth(int k)
    {
        lock (_sync) return SelectKthLocked(k);
    }

    private Student SelectKthLocked(int k)
    {
        // Kiểm tra trước để báo lỗi dễ hiểu bằng tiếng Việt thay vì ArgumentOutOfRangeException của cây.
        if (Count == 0) throw new ArgumentException("Chưa có sinh viên nào.");
        if (k < 1 || k > Count) throw new ArgumentException($"Hạng k phải trong khoảng [1, {Count}].");
        return _byGpa.SelectKth(k);
    }

    // Gợi ý tối đa limit sinh viên có họ tên khớp tiền tố (không phân biệt dấu, hoa thường).
    public Student[] SuggestNames(string prefix, int limit = 10)
    {
        lock (_sync) return _byName.SearchByPrefix(prefix, limit);
    }


    // Liệt kê toàn bộ theo "id" (MSSV), "name" (tên) hoặc "gpa" (giảm dần).
    public DynamicArray<Student> ListAll(string sortBy = "id")
    {
        lock (_sync) return ListAllLocked(sortBy);
    }

    // Biểu thức switch: chọn nguồn dữ liệu đã có thứ tự sẵn, chỉ việc sao chép ra — O(n), không sắp lại.
    private DynamicArray<Student> ListAllLocked(string sortBy) => sortBy switch
    {
        "id" => SortedById().ToDynamicArray(),
        "name" => SortedByName().ToDynamicArray(),
        "gpa" => _byGpa.InOrderDescending(),             // Cây AVL vốn đã có thứ tự theo GPA.
        _ => throw new ArgumentException($"sortBy không hợp lệ: {sortBy}"),
    };

    // Lấy danh sách theo MSSV; nếu chưa có thì dựng ngay ("??=" : gán khi đang null) — O(n log n) một lần.
    private SortedArray<Student> SortedById() =>
        _sortedById ??= new SortedArray<Student>(_byId.ToArray(), CompareById);

    // Tương tự cho danh sách theo tên (tính sẵn khóa tên trước khi sắp).
    private SortedArray<Student> SortedByName() =>
        _sortedByName ??= new SortedArray<Student>(WithNameKeys(_byId.ToArray()), CompareByName);

    // Dựng TRƯỚC hai danh sách đã sắp ở luồng nền (UI/AppState gọi qua Task.Run ngay sau khi nạp dữ liệu), để lần liệt kê đầu
    // tiên của người dùng không phải chờ. Việc sắp xếp (tốn thời gian) chạy NGOÀI khóa, nên trong lúc
    // đó người dùng vẫn thêm/sửa/xóa được — kỹ thuật "khóa lạc quan" (optimistic concurrency):
    //   1. Trong khóa: chụp dữ liệu + ghi lại _version.
    //   2. Ngoài khóa: sắp xếp trên bản chụp.
    //   3. Trong khóa: nếu _version không đổi => bản chụp vẫn đúng, lưu lại; nếu đã đổi => làm lại từ đầu.
    public void PrepareSortedLists()
    {
        while (true)                                       // Lặp cho tới khi lưu được kết quả hợp lệ.
        {
            Student[] items;
            long version;
            lock (_sync)                                   // Bước 1.
            {
                if (_sortedById != null && _sortedByName != null) return; // Đã có đủ => không cần làm gì.
                items = _byId.ToArray();
                version = _version;
            }
            // Bước 2. Clone vì SortedArray sắp tại chỗ và giữ luôn mảng truyền vào — hai danh sách cần hai mảng riêng.
            var byId = new SortedArray<Student>((Student[])items.Clone(), CompareById);
            var byName = new SortedArray<Student>(WithNameKeys(items), CompareByName);
            lock (_sync)                                   // Bước 3.
            {
                if (version != _version) continue;         // Có thao tác ghi xen vào => bản chụp đã cũ, làm lại.
                _sortedById ??= byId;                      // "??=" : không đè nếu luồng khác đã kịp dựng.
                _sortedByName ??= byName;
                return;
            }
        }
    }

    // So theo MSSV (ordinal).
    private static int CompareById(Student a, Student b) => string.CompareOrdinal(a.Sid, b.Sid);

    // So theo tên tiếng Việt (khóa NameKey đã cache), trùng tên thì theo MSSV.
    // Phân xử bằng MSSV khiến thứ tự là TOÀN PHẦN (không có hai sinh viên "bằng nhau") — điều kiện
    // cần để SortedArray.Remove luôn tìm đúng phần tử.
    public static int CompareByName(Student a, Student b)
    {
        int c = string.CompareOrdinal(a.NameKey, b.NameKey);
        return c != 0 ? c : string.CompareOrdinal(a.Sid, b.Sid);
    }

    // GPA giảm dần (đảo b với a), cùng GPA thì theo tên.
    private static int CompareByGpaDescThenName(Student a, Student b)
    {
        int c = b.Gpa.CompareTo(a.Gpa);
        return c != 0 ? c : CompareByName(a, b);
    }

    // Tính sẵn khóa tên (NameKey) cho mọi sinh viên trước khi sắp xếp. Với mảng lớn (>= 10.000) thì
    // tính SONG SONG trên nhiều lõi CPU (Parallel.For); "_ =" nghĩa là chỉ cần tác dụng phụ (điền cache).
    // Sau đó MergeSort chỉ đọc khóa đã có => sắp xếp nhanh hơn nhiều.
    private static Student[] WithNameKeys(Student[] items)
    {
        if (items.Length >= 10_000) Parallel.For(0, items.Length, i => _ = items[i].NameKey);
        return items;
    }

    // Sắp mảng bằng MergeSort (ổn định) rồi bọc vào DynamicArray.
    private static DynamicArray<Student> Sorted(Student[] items, Comparison<Student> compare)
    {
        MergeSort.Sort(items, compare);
        return DynamicArray<Student>.From(items);
    }

    // Lộ các chỉ mục bên trong cho code cùng project (internal). Hiện chưa có chỗ nào dùng tới.
    internal OrderStatisticAvl GpaIndex => _byGpa;
    internal NameTrie NameIndex => _byName;

    // Tìm sinh viên theo MSSV hoặc ném lỗi "không tìm thấy" — dùng chung cho Delete/Update.
    private Student Require(string sid) =>
        _byId.Find(sid.Trim()) ?? throw new KeyNotFoundException($"Không tìm thấy MSSV {sid}.");
}
