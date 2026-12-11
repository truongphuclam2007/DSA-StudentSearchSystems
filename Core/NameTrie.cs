using StudentIndex.Models;
namespace StudentIndex.Core;

// =====================================================================================
// NameTrie — CÂY TIỀN TỐ (Trie) để gợi ý/tìm sinh viên theo tiền tố họ tên tiếng Việt.
//
// Trie: mỗi cạnh ứng với một ký tự, đường đi từ gốc xuống một nút đánh vần ra một chuỗi.
// Mọi chuỗi có chung tiền tố thì chung đoạn đường đầu. Ví dụ với các khóa "an", "anh", "bao":
//
//          (gốc)
//          /    \
//         a      b
//         |      |
//         n*     a
//         |      |
//         h*     o*          (* = nút có danh sách sinh viên: kết thúc một khóa)
//
// Tìm theo tiền tố p: đi theo từng ký tự của p từ gốc (O(|p|)), rồi DUYỆT SÂU (DFS) cây con
// tại đó để gom mọi sinh viên — không phải quét toàn bộ danh sách sinh viên.
//
// Mỗi sinh viên được lập chỉ mục dưới NHIỀU khóa (đều đã bỏ dấu + chữ thường bằng Fold):
//   - Họ tên đầy đủ  : "nguyen van an"  => gõ "nguyen va" vẫn ra.
//   - Từng từ SAU HỌ : "van", "an" => gõ tên "an" hay đệm "van" cũng ra.
//     (Họ "nguyen" không cần khóa riêng: nó luôn là tiền tố của họ tên đầy đủ nên gõ "nguy" vẫn khớp.)
// Vì một sinh viên có thể khớp nhiều khóa, kết quả được LOẠI TRÙNG bằng một bảng băm.
//
// Cài đặt nút theo kiểu "con đầu - anh em kế" (first-child / next-sibling): mỗi nút chỉ giữ
// con trỏ tới con đầu tiên và tới anh em kế tiếp. Danh sách anh em được giữ TĂNG DẦN theo ký tự.
// Tiết kiệm bộ nhớ hơn nhiều so với mảng 26+ con mỗi nút (tiếng Việt/Unicode có rất nhiều ký tự).
// =====================================================================================
public class NameTrie
{
    // Một mục trong danh sách sinh viên của nút: sinh viên + khóa sắp xếp tiếng Việt tính sẵn
    // (tính một lần khi chèn để khỏi phải tính lại mỗi lần so sánh lúc sắp xếp).
    private sealed class Entry(Student student, VietnameseText.Key nameKey)
    {
        public readonly Student Student = student;
        public readonly VietnameseText.Key NameKey = nameKey;
    }

    // Thứ tự hiển thị trong một nút: theo tên tiếng Việt (có dấu), trùng tên thì theo MSSV.
    private static int CompareEntries(Entry a, Entry b)
    {
        int c = VietnameseText.CompareKeys(a.NameKey, b.NameKey);
        return c != 0 ? c : string.CompareOrdinal(a.Student.Sid, b.Student.Sid);
    }

    // "Thùng" chứa các sinh viên kết thúc tại một nút, với SẮP XẾP LƯỜI (lazy sorting):
    // khi chèn chỉ nối vào cuối (O(1) khấu hao) và ghi nhận có còn đúng thứ tự không;
    // chỉ khi có người TÌM KIẾM mới sắp xếp (một lần), những lần tìm sau dùng lại kết quả.
    // Nhờ vậy nạp hàng triệu sinh viên rất nhanh, chi phí sắp chỉ trả cho những nút được tìm tới.
    private sealed class Bucket
    {
        private Entry[] _items = new Entry[2]; // Mảng động tự quản lý (bắt đầu với 2 ô).
        private bool _sorted = true;            // true nếu _items[0..Count) đang đúng thứ tự.
        public int Count { get; private set; }

        public void Add(Entry e)
        {
            if (Count == _items.Length)         // Đầy => gấp đôi (như DynamicArray).
            {
                var bigger = new Entry[_items.Length * 2];
                for (int i = 0; i < Count; i++) bigger[i] = _items[i];
                _items = bigger;
            }
            // Nếu phần tử mới nhỏ hơn phần tử cuối thì thứ tự bị phá => đánh dấu cần sắp lại.
            // (Chèn theo đúng thứ tự tăng dần thì không bao giờ phải sắp.)
            if (_sorted && Count > 0 && CompareEntries(_items[Count - 1], e) > 0) _sorted = false;
            _items[Count++] = e;                // Nối vào cuối.
        }

        // Xóa theo tham chiếu đối tượng sinh viên: tìm tuần tự rồi dời các phần tử sau lên 1 ô.
        // Việc dời giữ nguyên thứ tự tương đối => cờ _sorted vẫn đúng.
        public bool Remove(Student s)
        {
            int i = 0;
            while (i < Count && !ReferenceEquals(_items[i].Student, s)) i++; // Tìm vị trí.
            if (i == Count) return false;                                    // Không có.
            for (; i < Count - 1; i++) _items[i] = _items[i + 1];            // Dời trái 1 ô.
            _items[--Count] = null!;                                         // Bỏ tham chiếu ở ô cuối thừa.
            return true;
        }

        // Trả về mảng đã sắp (người gọi chỉ được đọc Count phần tử đầu).
        // Dùng "khóa kiểm tra kép" (double-checked locking): nhiều luồng tìm kiếm cùng lúc thì chỉ
        // một luồng thực hiện sắp xếp, các luồng khác chờ rồi dùng kết quả.
        public Entry[] Sorted()
        {
            if (_sorted) return _items;          // Đường nhanh: đã sắp rồi thì trả luôn, không cần khóa.
            lock (this)
            {
                if (!_sorted)                     // Kiểm tra lại trong khóa: có thể luồng khác vừa sắp xong.
                {
                    var a = new Entry[Count];     // Sắp trên bản sao để luồng khác đang đọc _items cũ không bị ảnh hưởng.
                    for (int i = 0; i < Count; i++) a[i] = _items[i];
                    MergeSort.Sort(a, CompareEntries); // Sắp ổn định O(m log m), m = số sinh viên trong thùng.
                    _items = a;                   // Thay mảng đã sắp...
                    _sorted = true;               // ...rồi mới bật cờ.
                }
                return _items;
            }
        }
    }

    // Một nút của Trie.
    private sealed class TrieNode(char ch)
    {
        public readonly char Ch = ch;     // Ký tự trên cạnh đi vào nút này.
        public TrieNode? FirstChild;      // Con đầu tiên (có ký tự nhỏ nhất).
        public TrieNode? NextSibling;     // Anh em kế tiếp (cùng cha, ký tự lớn hơn).
        public Bucket? Students;          // Sinh viên có một khóa kết thúc đúng tại đây (null nếu không có).

        // Nút "chết" = không còn sinh viên nào và không còn con => có thể cắt bỏ khỏi cây khi xóa.
        public bool IsDead => Students == null && FirstChild == null;

        // Tìm con có ký tự c. Vì danh sách anh em tăng dần, gặp ký tự > c thì dừng sớm.
        public TrieNode? GetChild(char c)
        {
            for (TrieNode? x = FirstChild; x != null && x.Ch <= c; x = x.NextSibling)
                if (x.Ch == c) return x;
            return null;
        }

        // Tìm con có ký tự c; chưa có thì tạo mới và chèn vào ĐÚNG VỊ TRÍ để giữ danh sách tăng dần
        // (giống chèn vào danh sách liên kết có thứ tự).
        public TrieNode GetOrAddChild(char c)
        {
            TrieNode? prev = null, cur = FirstChild;
            while (cur != null && cur.Ch < c) { prev = cur; cur = cur.NextSibling; } // Bỏ qua các ký tự nhỏ hơn.
            if (cur != null && cur.Ch == c) return cur;                               // Đã có.

            var node = new TrieNode(c) { NextSibling = cur };            // Nút mới đứng trước cur.
            if (prev == null) FirstChild = node; else prev.NextSibling = node; // Nối vào đầu hoặc sau prev.
            return node;
        }

        // Gỡ một nút con khỏi danh sách anh em (xóa nút khỏi danh sách liên kết đơn).
        public void RemoveChild(TrieNode child)
        {
            if (FirstChild == child) { FirstChild = child.NextSibling; return; } // Là con đầu.
            for (TrieNode? x = FirstChild; x != null; x = x.NextSibling)
                if (x.NextSibling == child) { x.NextSibling = child.NextSibling; return; } // Nối bỏ qua child.
        }
    }

    private readonly TrieNode _root = new('\0'); // Nút gốc ứng với chuỗi rỗng; ký tự '\0' không được dùng.

    public int Count { get; private set; }      // Số sinh viên đã chèn (mỗi sinh viên đếm 1 lần dù có nhiều khóa).

    internal bool IsEmpty => _root.IsDead;      // Cây không còn gì (dùng trong test để kiểm tra việc cắt nút).

    // Sinh các khóa lập chỉ mục của một họ tên: [họ tên đầy đủ, từ thứ 2, từ thứ 3, ...], đã Fold và loại trùng.
    // Từ đầu tiên (họ) được BỎ QUA có chủ ý vì nó đã là tiền tố của khóa họ tên đầy đủ.
    // Vd "Nguyễn Văn An" -> ["nguyen van an", "van", "an"]; "An" -> ["an"]; "An Văn An" -> ["an van an", "van", "an"].
    private static string[] Keys(string name)
    {
        string full = VietnameseText.Fold(name);    // Bỏ dấu, chữ thường, gộp khoảng trắng.
        int words = 1;
        for (int i = 0; i < full.Length; i++) if (full[i] == ' ') words++; // Số từ = số dấu cách + 1.

        var keys = new string[words];               // Tối đa 1 (họ tên đầy đủ) + (words - 1) từ sau họ = words ô.
        keys[0] = full;                             // Khóa đầu tiên luôn là họ tên đầy đủ.
        // k: số khóa đã có. start: vị trí bắt đầu của từ đang đọc; khởi tạo -1 để từ ĐẦU TIÊN (họ) bị bỏ qua
        // ở ranh giới đầu tiên — sau đó start mới được gán vị trí thật.
        int k = 1, start = -1;
        for (int i = 0; i <= full.Length; i++)      // Duyệt tới cả i == Length để chốt từ cuối cùng.
        {
            if (i == full.Length || full[i] == ' ') // Gặp ranh giới từ.
            {
                if (start >= 0)                      // start = -1: đang ở từ đầu tiên (họ) => không lấy.
                {
                    string word = full.Substring(start, i - start); // Cắt ra một từ.
                    bool dup = false;
                    for (int j = 0; j < k && !dup; j++) dup = keys[j] == word; // Đã có khóa này chưa?
                    if (!dup) keys[k++] = word;                               // Chưa có thì thêm.
                }
                start = i + 1;                       // Từ tiếp theo bắt đầu sau dấu cách.
            }
        }
        if (k == keys.Length) return keys;          // Dùng hết mảng => trả luôn.
        var unique = new string[k];                 // Còn dư (do loại trùng) => cắt gọn.
        for (int i = 0; i < k; i++) unique[i] = keys[i];
        return unique;
    }

    // Chèn sinh viên dưới mọi khóa của tên. Độ phức tạp O(tổng độ dài các khóa) ≈ O(2·|tên|).
    public void Insert(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var entry = new Entry(s, VietnameseText.MakeKey(s.HoTen)); // Một Entry dùng chung cho mọi khóa.
        foreach (string key in Keys(s.HoTen))
        {
            TrieNode node = _root;
            for (int i = 0; i < key.Length; i++) node = node.GetOrAddChild(key[i]); // Đi/tạo đường theo từng ký tự.
            (node.Students ??= new Bucket()).Add(entry); // Nút cuối: tạo thùng nếu chưa có ("??=") rồi thêm vào.
        }
        Count++;
    }

    // Xóa sinh viên khỏi mọi khóa của tên. Trả về true nếu có xóa được ít nhất một chỗ.
    // Lưu ý: dùng s.HoTen hiện tại để tính khóa => phải xóa TRƯỚC khi đổi tên sinh viên.
    public bool Remove(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool removed = false;
        foreach (string key in Keys(s.HoTen)) removed |= RemoveKey(key, s); // "|=": chỉ cần một khóa xóa được là true.
        if (removed) Count--;
        return removed;
    }

    // Xóa s khỏi nút cuối của key, rồi CẮT TỈA các nút đã chết từ dưới lên.
    private bool RemoveKey(string key, Student s)
    {
        var path = new TrieNode[key.Length + 1];    // Ghi lại đường đi gốc -> nút cuối để quay ngược lên khi cắt.
        path[0] = _root;
        for (int i = 0; i < key.Length; i++)
        {
            TrieNode? next = path[i].GetChild(key[i]);
            if (next == null) return false;         // Đường đi không tồn tại => khóa không có trong cây.
            path[i + 1] = next;
        }

        TrieNode end = path[key.Length];            // Nút ứng với toàn bộ khóa.
        if (end.Students == null || !end.Students.Remove(s)) return false; // Sinh viên không nằm ở đây.
        if (end.Students.Count == 0) end.Students = null; // Thùng rỗng => bỏ thùng (để nút có thể "chết").

        // Đi ngược lên: nút nào đã chết (không sinh viên, không con) thì gỡ khỏi cha.
        // Dừng ngay ở nút còn sống đầu tiên — các nút phía trên chắc chắn còn sống vì còn con này.
        for (int i = key.Length; i > 0 && path[i].IsDead; i--)
            path[i - 1].RemoveChild(path[i]);
        return true;
    }

    // Tìm tối đa limit sinh viên có khóa bắt đầu bằng prefix (không phân biệt dấu/hoa thường).
    public Student[] SearchByPrefix(string prefix, int limit = int.MaxValue)
    {
        if (limit <= 0) return [];                  // Không cần kết quả nào.
        string key = VietnameseText.Fold(prefix);   // Chuẩn hóa giống lúc chèn: bỏ dấu, chữ thường, gộp khoảng trắng.

        TrieNode? node = _root;
        for (int i = 0; i < key.Length && node != null; i++) node = node.GetChild(key[i]); // Đi theo tiền tố: O(|prefix|).
        if (node == null) return [];                // Không có khóa nào bắt đầu bằng tiền tố này.

        var result = new DynamicArray<Student>();
        var seen = new StudentHashTable();          // Tập các sinh viên đã lấy (theo MSSV) để loại trùng.
        Dfs(node, result, seen, limit);             // Gom sinh viên trong cây con.
        return result.ToArray();
    }

    // DUYỆT THEO CHIỀU SÂU (tiền thứ tự): lấy sinh viên của nút hiện tại trước, sau đó tới các con
    // theo thứ tự ký tự tăng dần => khóa ngắn/nhỏ ra trước. Dừng ngay khi đủ limit.
    private static void Dfs(TrieNode node, DynamicArray<Student> result, StudentHashTable seen, int limit)
    {
        if (node.Students is { } bucket)            // Nút có thùng sinh viên (pattern "is { } x": khác null thì gán vào x).
        {
            Entry[] items = bucket.Sorted();        // Sắp lười (nếu cần) rồi lấy mảng đã sắp.
            int n = bucket.Count;                   // Chỉ đọc Count phần tử đầu (mảng có thể dài hơn).
            for (int i = 0; i < n; i++)
            {
                if (result.Count >= limit) return;  // Đủ số lượng thì dừng toàn bộ.
                if (seen.Add(items[i].Student)) result.Add(items[i].Student); // seen.Add trả false nếu đã gặp => bỏ qua.
            }
        }
        for (TrieNode? c = node.FirstChild; c != null; c = c.NextSibling) // Duyệt từng con theo thứ tự ký tự.
        {
            if (result.Count >= limit) return;
            Dfs(c, result, seen, limit);
        }
    }
}
