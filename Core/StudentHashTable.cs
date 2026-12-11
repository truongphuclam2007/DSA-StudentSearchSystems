using StudentIndex.Models;
namespace StudentIndex.Core;

// =====================================================================================
// StudentHashTable — BẢNG BĂM tra cứu sinh viên theo MSSV, xử lý đụng độ bằng
// DANH SÁCH LIÊN KẾT (separate chaining).
//
// Cấu trúc: mảng _buckets gồm Capacity "ô" (bucket). Mỗi ô là đầu một danh sách liên kết đơn
// chứa các sinh viên có cùng giá trị băm Hash(MSSV) = chỉ số ô.
//
//   _buckets[0] -> null
//   _buckets[1] -> [SV03] -> [SV17] -> null     <- SV03 và SV17 "đụng độ" (cùng ô 1)
//   _buckets[2] -> [SV08] -> null
//
// Hệ số tải (load factor) α = Count / Capacity = số phần tử trung bình mỗi ô.
// Khi α vượt 0.75, bảng gấp đôi Capacity và băm lại mọi phần tử (rehash) để chuỗi luôn ngắn.
//
// Độ phức tạp: Add / Find / Remove trung bình O(1 + α) = O(1); xấu nhất O(n) nếu mọi khóa
// rơi vào cùng một ô. Rehash tốn O(n) nhưng hiếm (mỗi lần gấp đôi) => O(1) khấu hao.
// =====================================================================================
public class StudentHashTable
{
    private const int DefaultCapacity = 16;      // Số ô mặc định khi khởi tạo.
    private const double MaxLoadFactor = 0.75;   // Ngưỡng α; vượt ngưỡng thì rehash.
    private const ulong P = 31;                  // Cơ số của hàm băm đa thức (số nguyên tố nhỏ, phân tán tốt với chuỗi).

    // Một nút trong danh sách liên kết của một ô.
    private sealed class Node
    {
        public readonly Student Value;           // Sinh viên lưu tại nút (khóa chính là Value.Sid).
        public Node? Next;                       // Nút kế tiếp trong cùng ô (null nếu là cuối chuỗi).
        public Node(Student value, Node? next) { Value = value; Next = next; }
    }

    private Node?[] _buckets;                    // Mảng các ô; mỗi phần tử là đầu chuỗi hoặc null.

    public int Count { get; private set; }       // Tổng số sinh viên đang lưu.
    public int Capacity { get; private set; }    // Số ô hiện tại (= _buckets.Length).
    public long CollisionCount { get; private set; } // Thống kê: số lần thêm vào một ô đã có sẵn phần tử.
    public double LoadFactor => (double)Count / Capacity; // α = Count / Capacity (ép double để chia số thực).

    public StudentHashTable(int initialCapacity = DefaultCapacity)
    {
        if (initialCapacity < 1) initialCapacity = DefaultCapacity; // Sức chứa không hợp lệ => dùng mặc định.
        Capacity = initialCapacity;
        _buckets = new Node?[Capacity];          // Mọi ô ban đầu là null (chuỗi rỗng).
    }

    // HÀM BĂM ĐA THỨC (polynomial rolling hash) theo quy tắc Horner:
    //   h = (k0·P^(L-1) + k1·P^(L-2) + ... + k(L-1)) mod capacity
    // Tính dần từ trái sang: h = (h·P + ký tự) mod m. Lấy mod NGAY mỗi bước nên h luôn < m,
    // vì vậy h·31 + 65535 không bao giờ tràn ulong. Kết quả là chỉ số ô trong [0, capacity).
    // Thứ tự ký tự có ảnh hưởng: "AB" và "BA" cho giá trị khác nhau.
    internal static int Hash(string key, int capacity)
    {
        ulong h = 0;                             // Giá trị băm tích lũy.
        ulong m = (ulong)capacity;               // Modulo = số ô.
        for (int i = 0; i < key.Length; i++)     // Duyệt từng ký tự của MSSV.
            h = (h * P + key[i]) % m;            // Bước Horner + lấy mod để giữ số nhỏ.
        return (int)h;                           // Chỉ số ô.
    }

    // Thêm sinh viên; trả về false nếu đã có sinh viên cùng MSSV (MSSV là khóa duy nhất).
    public bool Add(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);    // Không cho phép thêm null.

        int idx = Hash(s.Sid, Capacity);         // Xác định ô chứa.
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next) // Duyệt chuỗi của ô đó...
            if (cur.Value.Sid == s.Sid) return false;                 // ...nếu đã có MSSV này thì từ chối.

        if (_buckets[idx] != null) CollisionCount++;  // Ô đã có phần tử => đây là một lần đụng độ.
        _buckets[idx] = new Node(s, _buckets[idx]);   // Chèn vào ĐẦU chuỗi: O(1), nút mới trỏ tới đầu cũ.
        Count++;

        if (LoadFactor > MaxLoadFactor) Rehash(Capacity * 2); // Bảng quá dày => gấp đôi số ô.
        return true;
    }

    // Tìm sinh viên theo MSSV; trả về null nếu không có.
    public Student? Find(string sid)
    {
        if (sid == null) return null;            // Khóa null thì chắc chắn không có.
        int idx = Hash(sid, Capacity);           // Chỉ cần xét đúng một ô...
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next)
            if (cur.Value.Sid == sid) return cur.Value; // ...và duyệt chuỗi ngắn của ô đó.
        return null;
    }

    // Xóa sinh viên theo MSSV — XÓA NÚT KHỎI DANH SÁCH LIÊN KẾT ĐƠN.
    public bool Remove(string sid)
    {
        if (sid == null) return false;
        int idx = Hash(sid, Capacity);

        Node? prev = null;                       // Nút đứng trước cur (cần để nối lại chuỗi khi xóa).
        for (Node? cur = _buckets[idx]; cur != null; prev = cur, cur = cur.Next)
        {
            if (cur.Value.Sid != sid) continue;  // Chưa phải nút cần xóa => đi tiếp.

            if (prev == null) _buckets[idx] = cur.Next; // cur là đầu chuỗi => đầu chuỗi mới là nút sau nó.
            else prev.Next = cur.Next;           // cur ở giữa/cuối => nút trước "bỏ qua" cur, nối thẳng tới nút sau.
            Count--;
            return true;
        }
        return false;                            // Duyệt hết chuỗi mà không thấy.
    }

    // BĂM LẠI: tạo mảng ô mới và chuyển từng nút sang đúng ô của nó theo capacity mới.
    // Phải tính lại Hash vì chỉ số phụ thuộc vào capacity (phép mod thay đổi).
    private void Rehash(int newCapacity)
    {
        var newBuckets = new Node?[newCapacity];
        for (int i = 0; i < _buckets.Length; i++)    // Duyệt mọi ô cũ...
        {
            Node? cur = _buckets[i];
            while (cur != null)                      // ...và mọi nút trong chuỗi của ô đó.
            {
                Node? next = cur.Next;               // Lưu nút kế tiếp trước khi cur.Next bị ghi đè.
                int idx = Hash(cur.Value.Sid, newCapacity); // Ô mới của nút.
                cur.Next = newBuckets[idx];          // Chèn nút vào đầu chuỗi ô mới (tái sử dụng nút, không cấp phát).
                newBuckets[idx] = cur;
                cur = next;                          // Sang nút tiếp theo của chuỗi cũ.
            }
        }
        _buckets = newBuckets;                       // Thay mảng ô.
        Capacity = newCapacity;
    }

    // Lấy toàn bộ sinh viên ra một mảng (thứ tự theo ô, KHÔNG theo MSSV).
    public Student[] ToArray()
    {
        var result = new Student[Count];
        int k = 0;                                   // Vị trí ghi tiếp theo trong result.
        for (int i = 0; i < _buckets.Length; i++)    // Mỗi ô...
            for (Node? cur = _buckets[i]; cur != null; cur = cur.Next) // ...mỗi nút trong chuỗi.
                result[k++] = cur.Value;
        return result;
    }
}
