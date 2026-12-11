namespace StudentIndex.Core;

// =====================================================================================
// MergeSort — SẮP XẾP TRỘN (chia để trị, top-down).
//
// Thuật toán:
//   1. CHIA   : cắt đoạn [lo, hi) làm đôi tại mid.
//   2. TRỊ    : sắp xếp đệ quy nửa trái [lo, mid) và nửa phải [mid, hi).
//   3. TRỘN   : hai nửa đã có thứ tự => dùng hai con trỏ i, j, mỗi bước lấy phần tử nhỏ hơn
//               đặt vào mảng đệm, cuối cùng chép đệm trở lại mảng gốc.
//
// Độ phức tạp: thời gian O(n log n) trong MỌI trường hợp (cây đệ quy cao log n, mỗi tầng
// trộn tổng cộng n phần tử); bộ nhớ phụ O(n) cho mảng đệm + O(log n) cho ngăn xếp đệ quy.
//
// Tính ỔN ĐỊNH (stable): hai phần tử "bằng nhau" theo compare giữ nguyên thứ tự ban đầu.
// Điều này quan trọng khi sắp nhiều tầng (vd sắp theo tên trước, rồi theo GPA).
//
// Tối ưu: nếu phần tử cuối nửa trái <= phần tử đầu nửa phải thì hai nửa đã nối tiếp đúng
// thứ tự => bỏ qua bước trộn. Với dữ liệu đã sắp sẵn, thuật toán chỉ tốn n - 1 phép so sánh.
// =====================================================================================
public static class MergeSort
{
    // Hàm công khai: sắp xếp TẠI CHỖ mảng items theo hàm so sánh compare
    // (compare(a, b) < 0 nghĩa là a đứng trước b; = 0 là bằng nhau; > 0 là a đứng sau b).
    public static void Sort<T>(T[] items, Comparison<T> compare)
    {
        if (items.Length < 2) return;                     // 0 hoặc 1 phần tử thì vốn đã có thứ tự.
        var buffer = new T[items.Length];                 // Cấp phát mảng đệm MỘT lần, dùng chung cho mọi lần trộn
                                                          // (tránh cấp phát lặp lại trong từng lời gọi đệ quy).
        SortRange(items, buffer, 0, items.Length, compare); // Sắp toàn bộ đoạn [0, n).
    }

    // Sắp xếp đoạn nửa mở [lo, hi) của mảng a, dùng buf làm vùng nhớ tạm.
    private static void SortRange<T>(T[] a, T[] buf, int lo, int hi, Comparison<T> compare)
    {
        if (hi - lo < 2) return;                          // Điều kiện dừng: đoạn có 0 hoặc 1 phần tử.
        int mid = lo + (hi - lo) / 2;                     // Điểm giữa; viết lo + (hi-lo)/2 thay vì (lo+hi)/2 để tránh tràn số int.
        SortRange(a, buf, lo, mid, compare);              // Đệ quy sắp nửa trái  [lo, mid).
        SortRange(a, buf, mid, hi, compare);              // Đệ quy sắp nửa phải  [mid, hi).

        // Tối ưu "đã có thứ tự": phần tử lớn nhất bên trái (a[mid-1]) <= phần tử nhỏ nhất bên phải (a[mid])
        // => cả đoạn đã sắp xong, không cần trộn.
        if (compare(a[mid - 1], a[mid]) <= 0) return;

        int i = lo, j = mid, k = lo;                      // i duyệt nửa trái, j duyệt nửa phải, k là vị trí ghi trong buf.
        while (i < mid && j < hi)                         // Khi cả hai nửa còn phần tử:
            // Chỉ lấy bên phải khi nó NHỎ HƠN HẲN (< 0). Nếu bằng nhau thì ưu tiên bên trái
            // => phần tử vốn đứng trước vẫn đứng trước => đây chính là điều làm MergeSort ỔN ĐỊNH.
            buf[k++] = compare(a[j], a[i]) < 0 ? a[j++] : a[i++];
        while (i < mid) buf[k++] = a[i++];                // Nửa phải đã hết: chép nốt phần còn lại của nửa trái.
        while (j < hi) buf[k++] = a[j++];                 // Nửa trái đã hết: chép nốt phần còn lại của nửa phải.
        for (k = lo; k < hi; k++) a[k] = buf[k];          // Chép kết quả đã trộn từ buf trở lại đúng đoạn [lo, hi) của a.
    }
}
