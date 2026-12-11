using StudentIndex.Models;
namespace StudentIndex.Core;

// =====================================================================================
// OrderStatisticAvl — CÂY AVL CÓ THỐNG KÊ THỨ TỰ (order-statistic tree), khóa là GPA.
//
// 1) Cây nhị phân tìm kiếm (BST): với mọi nút n, mọi khóa ở cây con trái < n.Key < mọi khóa
//    ở cây con phải. Khóa là GpaKey = (GPA, MSSV): so GPA trước, bằng nhau thì so MSSV.
//    Nhờ có MSSV, nhiều sinh viên trùng GPA vẫn có khóa phân biệt => mỗi nút đúng 1 sinh viên.
//
// 2) Cân bằng AVL: tại mọi nút, |chiều cao(trái) - chiều cao(phải)| <= 1 (balance factor).
//    Sau mỗi lần thêm/xóa, nếu lệch thì XOAY (rotation) để cân bằng lại. Nhờ đó chiều cao
//    luôn <= ~1.44·log2(n) => Insert / Remove / tìm kiếm đều O(log n) kể cả khi dữ liệu
//    được chèn theo thứ tự tăng dần (BST thường sẽ suy biến thành danh sách O(n)).
//
// 3) Thống kê thứ tự: mỗi nút lưu thêm Size = số nút trong cây con gốc tại nó.
//    Nhờ Size, ta trả lời được trong O(log n):
//      - SelectKth(k): sinh viên có GPA cao thứ k.
//      - CountInRange(a, b): có bao nhiêu sinh viên có GPA trong [a, b] (không cần duyệt từng người).
// =====================================================================================
public class OrderStatisticAvl
{
    // Một nút của cây.
    private sealed class Node(GpaKey key, Student value)
    {
        public GpaKey Key = key;          // Khóa (GPA, MSSV) dùng để sắp xếp trong cây.
        public Student Value = value;     // Sinh viên tương ứng.
        public Node? Left, Right;         // Con trái (khóa nhỏ hơn) và con phải (khóa lớn hơn).
        public int Height = 1;            // Chiều cao cây con gốc tại nút này (lá có Height = 1, null coi là 0).
        public int Size = 1;              // Số nút trong cây con gốc tại nút này (lá có Size = 1).
    }

    private Node? _root;                  // Gốc cây (null khi cây rỗng).

    public int Count => Size(_root);      // Tổng số nút = Size của gốc: O(1), không cần đếm lại.

    // Thêm sinh viên; trả về false nếu khóa (GPA, MSSV) đã tồn tại.
    public bool Insert(Student s)
    {
        bool added = false;                                   // Hàm đệ quy sẽ bật cờ này khi thật sự tạo nút mới.
        _root = Insert(_root, GpaKey.From(s), s, ref added);  // Gốc có thể đổi sau khi xoay => gán lại.
        return added;
    }

    // Xóa nút có khóa key; trả về false nếu không tìm thấy.
    public bool Remove(GpaKey key)
    {
        bool removed = false;
        _root = Remove(_root, key, ref removed);
        return removed;
    }

    // CHỌN PHẦN TỬ THỨ k theo thứ tự GIẢM DẦN (k = 1 là GPA cao nhất). Độ phức tạp O(log n).
    // Ý tưởng: tại nút n, cây con PHẢI chứa Size(n.Right) phần tử LỚN HƠN n.
    //   - k <= right          : phần tử cần tìm nằm trong cây con phải.
    //   - k == right + 1      : chính là n (có đúng "right" phần tử lớn hơn nó).
    //   - k >  right + 1      : nằm bên trái; bỏ qua right + 1 phần tử lớn hơn => tìm phần tử thứ k-(right+1) bên trái.
    public Student SelectKth(int k)
    {
        if (k < 1 || k > Count) throw new ArgumentOutOfRangeException(nameof(k)); // k phải nằm trong [1, Count].
        var n = _root!;                                // Cây chắc chắn khác rỗng vì Count >= k >= 1.
        while (true)
        {
            int right = Size(n.Right);                 // Số phần tử lớn hơn n trong cây con của n.
            if (k <= right) n = n.Right!;              // Đi sang phải, k giữ nguyên.
            else if (k == right + 1) return n.Value;   // Tìm thấy.
            else { k -= right + 1; n = n.Left!; }      // Đi sang trái, trừ đi số phần tử đã bỏ qua.
        }
    }

    // Đếm số sinh viên có GPA trong [a, b] bằng hiệu hai lần "đếm số phần tử nhỏ hơn":
    //   #{GPA <= b} - #{GPA < a}. Mỗi lần đếm O(log n) nên tổng O(log n). a > b thì đoạn rỗng.
    public int CountInRange(double a, double b) => a > b ? 0 : CountLess(b, inclusive: true) - CountLess(a, inclusive: false);

    // Tìm mọi sinh viên có GPA đúng bằng gpa = tìm theo khoảng [gpa, gpa].
    public DynamicArray<Student> FindExact(double gpa) => FindRange(gpa, gpa);

    // Lấy mọi sinh viên có GPA trong [low, high], theo thứ tự tăng dần (GPA, MSSV).
    public DynamicArray<Student> FindRange(double low, double high)
    {
        var result = new DynamicArray<Student>();
        // Làm tròn 2 chữ số như GPA đã lưu, để vd 3.449..3.451 vẫn khớp 3.45.
        Collect(_root, Student.RoundGpa(low), Student.RoundGpa(high), result);
        return result;
    }

    // Toàn bộ sinh viên theo GPA giảm dần = TopK với k không giới hạn.
    public DynamicArray<Student> InOrderDescending() => TopK(int.MaxValue);

    // k sinh viên có GPA cao nhất, theo thứ tự giảm dần.
    public DynamicArray<Student> TopK(int k)
    {
        if (k < 0) throw new ArgumentOutOfRangeException(nameof(k), "k phải ≥ 0.");
        var result = new DynamicArray<Student>();
        CollectDescending(_root, k, result);     // Duyệt ngược (phải -> gốc -> trái) và dừng sớm khi đủ k.
        return result;
    }

    public int Height => H(_root);               // Chiều cao cả cây (0 nếu rỗng).

    // Kiểm tra toàn bộ bất biến của cây (dùng cho test/debug): thứ tự BST, cân bằng AVL,
    // Height và Size lưu đúng ở mọi nút. Check trả -1 nếu có vi phạm.
    public bool IsBalanced() => Check(_root, null, null) >= 0;

    private static int H(Node? n) => n?.Height ?? 0;  // Chiều cao, quy ước nút null = 0.
    private static int Size(Node? n) => n?.Size ?? 0; // Kích thước, quy ước nút null = 0.

    // Tính lại Height và Size của n từ hai con. PHẢI gọi mỗi khi con của n thay đổi.
    private static void Update(Node n)
    {
        n.Height = 1 + Math.Max(H(n.Left), H(n.Right)); // Cao hơn con cao nhất 1 tầng.
        n.Size = 1 + Size(n.Left) + Size(n.Right);      // Chính nó + hai cây con.
    }

    // XOAY PHẢI quanh y (dùng khi cây lệch trái):
    //
    //         y                x
    //        / \              / \
    //       x   C    ==>     A   y
    //      / \                  / \
    //     A   B                B   C
    //
    // Thứ tự BST A < x < B < y < C được giữ nguyên; chỉ đổi 3 con trỏ.
    private static Node RotateRight(Node y)
    {
        var x = y.Left!;                  // x là con trái, sẽ trở thành gốc mới.
        y.Left = x.Right; x.Right = y;    // B chuyển từ phải của x sang trái của y; y thành con phải của x.
        Update(y); Update(x);             // Cập nhật y TRƯỚC (giờ là con), rồi mới tới x (cha) vì x phụ thuộc y.
        return x;                         // Trả về gốc mới của cây con.
    }

    // XOAY TRÁI quanh x (đối xứng với xoay phải, dùng khi cây lệch phải):
    //
    //       x                    y
    //      / \                  / \
    //     A   y      ==>       x   C
    //        / \              / \
    //       B   C            A   B
    private static Node RotateLeft(Node x)
    {
        var y = x.Right!;                 // y là con phải, sẽ trở thành gốc mới.
        x.Right = y.Left; y.Left = x;     // B chuyển sang phải của x; x thành con trái của y.
        Update(x); Update(y);             // Cập nhật con trước, cha sau.
        return y;
    }

    // CÂN BẰNG LẠI nút n sau khi một cây con của nó thay đổi chiều cao. 4 trường hợp kinh điển:
    //   LL (lệch trái, con trái lệch trái)   : 1 lần xoay phải.
    //   LR (lệch trái, con trái lệch phải)   : xoay trái ở con trái, rồi xoay phải ở n.
    //   RR (lệch phải, con phải lệch phải)   : 1 lần xoay trái.
    //   RL (lệch phải, con phải lệch trái)   : xoay phải ở con phải, rồi xoay trái ở n.
    private static Node Rebalance(Node n)
    {
        Update(n);                                    // Chiều cao/Size của n phải đúng trước khi tính độ lệch.
        int bf = H(n.Left) - H(n.Right);              // Balance factor: > 0 lệch trái, < 0 lệch phải.
        if (bf > 1)                                   // Lệch trái quá mức.
        {
            // Trường hợp LR: con trái nặng về phía phải => xoay trái con trái để đưa về dạng LL.
            if (H(n.Left!.Left) < H(n.Left.Right)) n.Left = RotateLeft(n.Left);
            return RotateRight(n);                    // Trường hợp LL (hoặc LR đã được chuyển thành LL).
        }
        if (bf < -1)                                  // Lệch phải quá mức.
        {
            // Trường hợp RL: con phải nặng về phía trái => xoay phải con phải để đưa về dạng RR.
            if (H(n.Right!.Right) < H(n.Right.Left)) n.Right = RotateRight(n.Right);
            return RotateLeft(n);                     // Trường hợp RR.
        }
        return n;                                     // |bf| <= 1: đã cân bằng, giữ nguyên.
    }

    // Chèn đệ quy: đi xuống như BST, tạo lá mới, rồi trên đường quay về (unwinding)
    // cân bằng lại từng nút tổ tiên. Trả về gốc (có thể mới) của cây con.
    private static Node Insert(Node? n, GpaKey key, Student s, ref bool added)
    {
        if (n == null) { added = true; return new Node(key, s); } // Gặp chỗ trống => tạo lá mới.
        int c = key.CompareTo(n.Key);                              // So khóa cần chèn với khóa của nút hiện tại.
        if (c < 0) n.Left = Insert(n.Left, key, s, ref added);     // Nhỏ hơn => chèn vào cây con trái.
        else if (c > 0) n.Right = Insert(n.Right, key, s, ref added); // Lớn hơn => chèn vào cây con phải.
        else return n;                                             // Trùng khóa => không chèn, cây không đổi.
        return Rebalance(n);                                       // Cập nhật Height/Size và xoay nếu cần.
    }

    // Xóa đệ quy theo 3 trường hợp kinh điển của BST, rồi cân bằng lại trên đường quay về.
    private static Node? Remove(Node? n, GpaKey key, ref bool removed)
    {
        if (n == null) return null;                                 // Không tìm thấy khóa.
        int c = key.CompareTo(n.Key);
        if (c < 0) n.Left = Remove(n.Left, key, ref removed);       // Khóa nằm bên trái.
        else if (c > 0) n.Right = Remove(n.Right, key, ref removed); // Khóa nằm bên phải.
        else                                                         // Đây là nút cần xóa.
        {
            removed = true;
            if (n.Left == null) return n.Right;   // TH1/TH2: không có con trái (lá hoặc chỉ có con phải) => con phải thế chỗ.
            if (n.Right == null) return n.Left;   // TH2: chỉ có con trái => con trái thế chỗ.
            // TH3: có đủ hai con => tìm nút KẾ TIẾP (successor) = nút nhỏ nhất của cây con phải
            // (đi phải 1 bước rồi đi trái đến cùng). Nó lớn hơn mọi nút bên trái và nhỏ hơn mọi nút
            // còn lại bên phải, nên đặt vào vị trí n vẫn đúng thứ tự BST.
            var min = n.Right;
            while (min.Left != null) min = min.Left;
            n.Key = min.Key; n.Value = min.Value;  // Chép dữ liệu của successor lên n.
            bool dummy = false;                    // Cờ phụ: việc xóa ở đây chắc chắn thành công, không cần dùng.
            n.Right = Remove(n.Right, min.Key, ref dummy); // Xóa nút successor gốc khỏi cây con phải (nó có tối đa 1 con).
        }
        return Rebalance(n);                       // Cập nhật và cân bằng lại nút trên đường đi.
    }

    // Đếm số nút có GPA < g (inclusive = false) hoặc <= g (inclusive = true) trong O(log n).
    // Đi từ gốc xuống: nếu nút hiện tại thỏa điều kiện thì nó VÀ toàn bộ cây con trái của nó đều
    // thỏa (vì đều nhỏ hơn) => cộng Size(trái) + 1 rồi sang phải tìm thêm; ngược lại sang trái.
    private int CountLess(double g, bool inclusive)
    {
        g = Student.RoundGpa(g);                   // Làm tròn như GPA đã lưu.
        int count = 0;
        for (var n = _root; n != null;)
        {
            bool goRight = inclusive ? n.Key.Gpa <= g : n.Key.Gpa < g; // Nút n có được tính không?
            if (goRight) { count += Size(n.Left) + 1; n = n.Right; }   // Tính cả n và cây con trái, rồi xét bên phải.
            else n = n.Left;                                           // n quá lớn => kết quả chỉ có thể ở bên trái.
        }
        return count;
    }

    // Duyệt TRUNG THỨ TỰ (trái - gốc - phải) có CẮT TỈA để lấy các nút có GPA trong [low, high].
    // Chỉ đi xuống nhánh có thể chứa kết quả => O(log n + số kết quả).
    private static void Collect(Node? n, double low, double high, DynamicArray<Student> result)
    {
        if (n == null) return;
        if (n.Key.Gpa >= low) Collect(n.Left, low, high, result);   // Bên trái chỉ có thể có kết quả nếu n >= low.
        if (n.Key.Gpa >= low && n.Key.Gpa <= high) result.Add(n.Value); // n nằm trong khoảng => lấy.
        if (n.Key.Gpa <= high) Collect(n.Right, low, high, result); // Bên phải chỉ có thể có kết quả nếu n <= high.
    }

    // Duyệt TRUNG THỨ TỰ NGƯỢC (phải - gốc - trái) để được thứ tự giảm dần; dừng ngay khi đã đủ k.
    // Nhờ dừng sớm, TopK chỉ tốn O(log n + k) thay vì O(n).
    private static void CollectDescending(Node? n, int k, DynamicArray<Student> result)
    {
        if (n == null || result.Count >= k) return;  // Hết nhánh hoặc đã đủ k phần tử.
        CollectDescending(n.Right, k, result);       // Các phần tử lớn hơn trước.
        if (result.Count < k) result.Add(n.Value);   // Rồi tới chính n (kiểm tra lại vì nhánh phải có thể đã lấy đủ).
        CollectDescending(n.Left, k, result);        // Cuối cùng các phần tử nhỏ hơn.
    }

    // Kiểm tra đệ quy mọi bất biến. min/max là cận (loại trừ) mà khóa của n phải nằm giữa,
    // được truyền xuống từ tổ tiên. Trả về chiều cao thực của cây con, hoặc -1 nếu có vi phạm.
    private static int Check(Node? n, GpaKey? min, GpaKey? max)
    {
        if (n == null) return 0;                                    // Cây rỗng hợp lệ, cao 0.
        if (min is { } lo && n.Key.CompareTo(lo) <= 0) return -1;   // Khóa phải > cận dưới (vi phạm BST).
        if (max is { } hi && n.Key.CompareTo(hi) >= 0) return -1;   // Khóa phải < cận trên (vi phạm BST).
        int l = Check(n.Left, min, n.Key), r = Check(n.Right, n.Key, max); // Con trái: cận trên là n; con phải: cận dưới là n.
        if (l < 0 || r < 0 || Math.Abs(l - r) > 1) return -1;       // Lỗi ở cây con hoặc mất cân bằng AVL.
        if (n.Height != 1 + Math.Max(l, r) || n.Size != 1 + Size(n.Left) + Size(n.Right)) return -1; // Height/Size lưu sai.
        return 1 + Math.Max(l, r);                                  // Chiều cao thực của cây con gốc n.
    }
}
