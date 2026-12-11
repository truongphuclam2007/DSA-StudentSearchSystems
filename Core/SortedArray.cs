namespace StudentIndex.Core;

// =====================================================================================
// SortedArray<T> — MẢNG LUÔN ĐƯỢC GIỮ CÓ THỨ TỰ.
//
// Dùng để liệt kê sinh viên theo MSSV / theo tên mà không phải sắp lại mỗi lần hiển thị.
//   - Khởi tạo   : MergeSort toàn bộ dữ liệu một lần — O(n log n).
//   - Add        : tìm vị trí bằng TÌM KIẾM NHỊ PHÂN (O(log n)) rồi dời các phần tử phía sau
//                  sang phải 1 ô để chèn (O(n)) => tổng O(n).
//   - Remove     : tìm nhị phân + dời các phần tử phía sau sang trái => O(n).
//   - this[i]    : O(1).
// Đánh đổi so với cây cân bằng: thêm/xóa chậm hơn (O(n) so với O(log n)) nhưng duyệt tuần tự
// và truy cập theo vị trí rất nhanh, bộ nhớ liền mạch, cài đặt đơn giản.
//
// Ràng buộc "where T : class": T phải là kiểu tham chiếu, vì Remove so sánh bằng tham chiếu
// (ReferenceEquals) và gán null cho ô vừa giải phóng.
//
// LƯU Ý: Remove chỉ kiểm tra phần tử tại vị trí LowerBound. Vì vậy comparator nên cho thứ tự
// toàn phần (không bao giờ trả 0 cho hai đối tượng khác nhau) — StudentService làm điều này
// bằng cách so thêm MSSV khi khóa chính bằng nhau.
// =====================================================================================
public sealed class SortedArray<T> where T : class
{
    private T[] _items;                       // Mảng nền; đoạn [0, Count) luôn tăng dần theo _compare.
    private readonly Comparison<T> _compare;  // Hàm so sánh quyết định thứ tự (readonly: không đổi sau khi tạo).

    public int Count { get; private set; }    // Số phần tử đang có.

    // Khởi tạo từ một mảng chưa sắp. CHÚ Ý: mảng items được sắp TẠI CHỖ và dùng luôn làm mảng nền
    // (không sao chép, để tiết kiệm bộ nhớ khi có hàng triệu sinh viên) — người gọi nên truyền bản sao.
    public SortedArray(T[] items, Comparison<T> compare)
    {
        _compare = compare;                               // Lưu hàm so sánh.
        MergeSort.Sort(items, compare);                   // Sắp toàn bộ một lần: O(n log n), ổn định.
        _items = items.Length > 0 ? items : new T[4];     // Mảng rỗng thì tạo mảng nền dài 4 để Add có chỗ (và gấp đôi được).
        Count = items.Length;                             // Ban đầu số phần tử = độ dài mảng truyền vào.
    }

    // Đọc phần tử thứ index theo thứ tự đã sắp.
    public T this[int index]
    {
        get
        {
            // Ép sang uint để bắt cả index âm và index >= Count chỉ bằng một phép so sánh.
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];
        }
    }

    // Chèn item vào đúng vị trí để mảng vẫn có thứ tự.
    public void Add(T item)
    {
        if (Count == _items.Length)                       // Hết chỗ => nới mảng gấp đôi (giống DynamicArray).
        {
            var bigger = new T[_items.Length * 2];
            for (int i = 0; i < Count; i++) bigger[i] = _items[i];
            _items = bigger;
        }
        int pos = LowerBound(item);                       // Vị trí đầu tiên có phần tử >= item (tìm nhị phân, O(log n)).
        // Dời đoạn [pos, Count) sang phải 1 ô để chừa chỗ trống ở pos.
        // Array.Copy xử lý đúng cả khi vùng nguồn và đích chồng lấn nhau.
        Array.Copy(_items, pos, _items, pos + 1, Count - pos);
        _items[pos] = item;                               // Đặt phần tử mới vào chỗ trống.
        Count++;                                          // Tăng số lượng.
    }

    // Xóa đúng ĐỐI TƯỢNG item (so bằng tham chiếu). Trả về true nếu xóa được.
    public bool Remove(T item)
    {
        int pos = LowerBound(item);                       // Nơi item phải nằm nếu nó có trong mảng.
        // Không có nếu: pos vượt cuối mảng, hoặc phần tử tại pos không phải chính đối tượng cần xóa.
        if (pos == Count || !ReferenceEquals(_items[pos], item)) return false;
        Array.Copy(_items, pos + 1, _items, pos, Count - pos - 1); // Dời đoạn phía sau sang trái 1 ô, đè lên phần tử bị xóa.
        _items[--Count] = null!;                          // Giảm Count rồi xóa tham chiếu ở ô cuối thừa ra để GC thu hồi được.
        return true;
    }

    // Sao chép nội dung (đã có thứ tự) ra một DynamicArray mới — dùng làm "ảnh chụp" để hiển thị.
    public DynamicArray<T> ToDynamicArray()
    {
        var r = new DynamicArray<T>(Count);               // Cấp sẵn đủ sức chứa.
        for (int i = 0; i < Count; i++) r.Add(_items[i]);
        return r;
    }

    // TÌM KIẾM NHỊ PHÂN dạng lower bound: trả về chỉ số NHỎ NHẤT pos sao cho _items[pos] >= item
    // (hoặc Count nếu mọi phần tử đều nhỏ hơn item). Mỗi vòng lặp loại bỏ một nửa khoảng => O(log n).
    private int LowerBound(T item)
    {
        int lo = 0, hi = Count;                           // Khoảng tìm kiếm nửa mở [lo, hi); đáp án luôn nằm trong [lo, hi].
        while (lo < hi)                                   // Còn hơn 0 ứng viên.
        {
            int mid = lo + (hi - lo) / 2;                 // Điểm giữa (viết vậy để tránh tràn số).
            // _items[mid] < item => đáp án nằm bên phải mid; ngược lại mid có thể là đáp án => giữ mid trong khoảng.
            if (_compare(_items[mid], item) < 0) lo = mid + 1; else hi = mid;
        }
        return lo;                                        // Lúc này lo == hi chính là vị trí cần tìm.
    }
}
