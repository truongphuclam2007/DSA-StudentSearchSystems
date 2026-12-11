using System.Collections;              // Cần cho IEnumerable (bản không generic) ở cuối file.
namespace StudentIndex.Core;

// =====================================================================================
// DynamicArray<T> — MẢNG ĐỘNG (tương tự List<T> của .NET, tự cài đặt cho môn CTDL).
//
// Ý tưởng: dữ liệu nằm trong một mảng thường _items có sức chứa (capacity) cố định.
// Count là số ô đang thực sự dùng (luôn Count <= _items.Length). Khi mảng đầy mà vẫn
// muốn thêm, ta cấp phát mảng mới GẤP ĐÔI rồi chép toàn bộ sang.
//
// Độ phức tạp:
//   - Đọc theo chỉ số this[i]  : O(1)  (truy cập trực tiếp ô nhớ).
//   - Add                      : O(1) khấu hao (amortized). Lần nào phải resize thì tốn
//     O(n), nhưng vì mỗi lần gấp đôi nên tổng chi phí chép cho n lần Add chỉ là
//     1 + 2 + 4 + ... + n < 2n  =>  trung bình mỗi Add tốn hằng số.
//   - ToArray / duyệt          : O(n).
// =====================================================================================
public sealed class DynamicArray<T> : IEnumerable<T>
{
    private T[] _items;                 // Mảng nền chứa dữ liệu; phần [Count.._items.Length) là ô trống.

    // Hàm khởi tạo: tạo mảng nền với sức chứa ban đầu (mặc định 4).
    // Nếu truyền capacity < 1 (0 hoặc âm) thì ép về 1, vì mảng dài 0 sẽ không gấp đôi được (0 * 2 = 0).
    public DynamicArray(int capacity = 4) => _items = new T[capacity < 1 ? 1 : capacity];

    public int Count { get; private set; }   // Số phần tử hiện có; chỉ lớp này được phép thay đổi.

    // Indexer chỉ đọc: a[i].
    public T this[int index]
    {
        get
        {
            // Mẹo kiểm tra biên bằng 1 phép so sánh: ép sang uint thì số âm trở thành số rất lớn
            // (vd -1 -> 4294967295), nên điều kiện (uint)index >= (uint)Count bắt được cả index < 0
            // lẫn index >= Count. Lưu ý: so với Count chứ không phải _items.Length, để không đọc ô trống.
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];       // Truy cập trực tiếp: O(1).
        }
    }

    // Thêm một phần tử vào cuối mảng.
    public void Add(T item)
    {
        if (Count == _items.Length)     // Mảng nền đã đầy => phải nới rộng trước khi thêm.
        {
            var bigger = new T[_items.Length * 2];               // Cấp phát mảng mới gấp đôi.
            for (int i = 0; i < Count; i++) bigger[i] = _items[i]; // Chép lần lượt từng phần tử cũ sang (O(n)).
            _items = bigger;            // Trỏ sang mảng mới; mảng cũ sẽ được GC thu hồi.
        }
        _items[Count++] = item;         // Ghi vào ô trống đầu tiên rồi tăng Count (hậu tố ++: dùng Count cũ làm chỉ số).
    }

    // Trả về một mảng MỚI đúng bằng Count phần tử (không lộ các ô trống, không chia sẻ mảng nền).
    public T[] ToArray()
    {
        var r = new T[Count];                                 // Mảng kết quả có độ dài chính xác.
        for (int i = 0; i < Count; i++) r[i] = _items[i];     // Sao chép từng phần tử.
        return r;                                             // Sửa r không ảnh hưởng DynamicArray gốc.
    }

    // Tạo DynamicArray từ một mảng có sẵn (sao chép, không giữ tham chiếu tới mảng nguồn).
    public static DynamicArray<T> From(T[] items)
    {
        var r = new DynamicArray<T>(items.Length);            // Cấp đúng sức chứa => không phải resize lần nào.
        for (int i = 0; i < items.Length; i++) r.Add(items[i]); // Thêm lần lượt.
        return r;
    }

    // Cho phép dùng foreach / LINQ. "yield return" sinh iterator lười: mỗi bước trả 1 phần tử.
    public IEnumerator<T> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return _items[i]; // Chỉ duyệt tới Count, bỏ qua ô trống.
    }

    // Bản không generic mà interface IEnumerable yêu cầu; chuyển tiếp sang bản generic ở trên.
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
