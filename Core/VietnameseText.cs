using System.Globalization;
using System.Text;
namespace StudentIndex.Core;

// =====================================================================================
// VietnameseText — XỬ LÝ CHUỖI TIẾNG VIỆT: chuẩn hóa để tìm kiếm và so sánh theo thứ tự từ điển.
//
// Kiến thức Unicode cần biết: một chữ có dấu như "ễ" có thể biểu diễn 2 cách:
//   - NFC (dựng sẵn) : 1 ký tự U+1EC5 "ễ".
//   - NFD (tổ hợp)   : 'e' + U+0302 (dấu mũ ^) + U+0303 (dấu ngã ~).
// Các dấu tổ hợp thuộc nhóm NonSpacingMark. Đưa chuỗi về NFD rồi BỎ các dấu này => chữ không dấu.
// Riêng "đ/Đ" là chữ cái riêng (không tách được thành d + dấu) nên phải đổi tay sang 'd'.
//
// Ba nhóm chức năng:
//   1. Clean / Fold   : chuẩn hóa chuỗi (giữ dấu / bỏ dấu), chữ thường, gộp khoảng trắng.
//   2. MakeKey/Compare: so sánh theo BẢNG CHỮ CÁI TIẾNG VIỆT (a < ă < â < b < ... < d < đ < ...),
//                       chữ cái quyết định trước, thanh điệu (ngang < huyền < hỏi < ngã < sắc < nặng)
//                       chỉ phân xử khi chữ cái giống hệt; cuối cùng so ordinal để không bao giờ
//                       trả về 0 cho hai chuỗi khác nhau (thứ tự toàn phần, sắp xếp ổn định).
//   3. MakeNameKey    : khóa sắp xếp theo kiểu Việt Nam — TÊN trước, rồi mới tới họ + đệm.
// =====================================================================================
public static class VietnameseText
{
    // 29 chữ cái tiếng Việt + f, j, w, z (chữ ngoại lai) theo đúng thứ tự từ điển.
    // Vị trí trong chuỗi này chính là "hạng" của chữ cái khi so sánh.
    private const string Alphabet = "aăâbcdđeêfghijklmnoôơpqrstuưvwxyz";

    // Clean: GIỮ dấu. Chuẩn hóa về NFC (dựng sẵn) để hai cách gõ khác nhau cho cùng một chuỗi,
    // rồi chuyển chữ thường + cắt/gộp khoảng trắng. Vd "  NGUYỄN   Văn " -> "nguyễn văn".
    public static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;   // null hoặc "" => chuỗi rỗng.
        return CollapseLower(s.Normalize(NormalizationForm.FormC), keepMarks: true);
    }

    // Fold: BỎ dấu. Tách về NFD để chữ cái và dấu thành các ký tự riêng, rồi CollapseLower
    // loại bỏ dấu. Vd "Đặng Quốc Huy" -> "dang quoc huy". Dùng làm khóa cho NameTrie.
    public static string Fold(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return CollapseLower(s.Normalize(NormalizationForm.FormD), keepMarks: false);
    }

    // Một lượt duyệt O(n) làm 3 việc: chữ thường, bỏ dấu (nếu keepMarks = false), và chuẩn hóa
    // khoảng trắng (bỏ đầu/cuối, gộp nhiều khoảng trắng liên tiếp thành 1 dấu cách).
    // Kỹ thuật "khoảng trắng chờ" (pendingSpace): gặp khoảng trắng thì chưa ghi ngay, chỉ ghi
    // MỘT dấu cách khi sắp ghi ký tự thật tiếp theo => tự động bỏ khoảng trắng cuối chuỗi.
    private static string CollapseLower(string s, bool keepMarks)
    {
        var buf = new char[s.Length];     // Kết quả không bao giờ dài hơn đầu vào.
        int n = 0;                        // Số ký tự đã ghi vào buf.
        bool pendingSpace = false;        // Có khoảng trắng đang chờ ghi không.
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            // Khoảng trắng (space, tab, xuống dòng...): chỉ đánh dấu chờ nếu đã có chữ phía trước
            // (n > 0) => khoảng trắng ở ĐẦU chuỗi bị bỏ.
            if (char.IsWhiteSpace(c)) { pendingSpace = n > 0; continue; }
            if (!keepMarks)               // Chế độ bỏ dấu:
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue; // Bỏ ký tự dấu tổ hợp.
                if (c == 'đ' || c == 'Đ') c = 'd'; // 'đ' không tách được trong NFD => đổi tay.
            }
            if (pendingSpace) { buf[n++] = ' '; pendingSpace = false; } // Ghi đúng 1 dấu cách trước chữ này.
            buf[n++] = char.ToLowerInvariant(c); // Chữ thường không phụ thuộc ngôn ngữ máy (Invariant).
        }
        return new string(buf, 0, n);     // Chỉ lấy n ký tự đầu.
    }

    // So sánh hai chuỗi theo thứ tự tiếng Việt (tiện dùng, nhưng tạo khóa mỗi lần gọi;
    // khi so một chuỗi nhiều lần thì nên MakeKey một lần rồi dùng CompareKeys).
    public static int Compare(string? a, string? b) => CompareKeys(MakeKey(a), MakeKey(b));

    // Khóa so sánh đã tính sẵn của một chuỗi: 3 tầng so sánh lần lượt.
    public sealed class Key
    {
        internal readonly int[] Letters, Tones; // Letters[i]: hạng chữ cái thứ i; Tones[i]: thanh điệu của chữ đó (0..5).
        internal readonly string? Text;         // Chuỗi gốc, dùng phân xử cuối cùng (vd hoa/thường).
        internal Key(int[] letters, int[] tones, string? text) => (Letters, Tones, Text) = (letters, tones, text);
    }

    public static Key MakeKey(string? s)
    {
        var (letters, tones) = SortKey(s ?? "");   // null coi như chuỗi rỗng khi tính chữ cái/thanh.
        return new Key(letters, tones, s);         // Nhưng vẫn giữ null trong Text (null < "" khi so ordinal).
    }

    public static int CompareKeys(Key x, Key y)
    {
        int c = CompareArrays(x.Letters, y.Letters);              // Tầng 1: chữ cái (bỏ qua thanh). Vd "ám" < "an" vì m < n.
        if (c != 0) return c;
        c = CompareArrays(x.Tones, y.Tones);                      // Tầng 2: thanh điệu. Vd "ma" < "mà" < "má".
        return c != 0 ? c : string.CompareOrdinal(x.Text, y.Text); // Tầng 3: mã Unicode của chuỗi gốc. Vd "An" < "an".
    }

    // So sánh họ tên kiểu Việt Nam (tên trước, họ sau) bằng cách so ordinal hai khóa chuỗi.
    public static int CompareNames(string? a, string? b) => string.CompareOrdinal(MakeNameKey(a), MakeNameKey(b));

    // Ký tự phân cách giữa các phần của khóa. Nhỏ hơn mọi ký tự mã hóa khác (đều >= 2),
    // nên phần ngắn hơn (là tiền tố) luôn đứng trước: "an" < "anh".
    private const char EndOfPart = (char)1;

    // Tạo khóa CHUỖI sao cho so sánh ordinal hai khóa cho đúng thứ tự họ tên tiếng Việt.
    // Lợi ích: khóa tính một lần rồi lưu cache (Student.NameKey); mỗi phép so sánh lúc sắp xếp
    // chỉ còn là string.CompareOrdinal rất nhanh. Cấu trúc khóa (mỗi phần kết thúc bằng EndOfPart):
    //   [chữ cái của tên][thanh của tên][tên] [chữ cái họ+đệm][thanh họ+đệm][họ+đệm] [chuỗi gốc]
    public static string MakeNameKey(string? name)
    {
        var (rest, given) = SplitGivenName(Clean(name));  // Tách "nguyễn văn" | "an" (sau khi chuẩn hóa).
        var (givenLetters, givenTones) = SortKey(given);  // Hạng chữ cái + thanh của TÊN.
        var (restLetters, restTones) = SortKey(rest);     // Hạng chữ cái + thanh của HỌ + ĐỆM.
        // Ước lượng sức chứa để StringBuilder không phải nới: mỗi phần 2 lần độ dài (chữ cái + thanh) + chuỗi gốc + phân cách.
        var sb = new StringBuilder(2 * (given.Length + rest.Length) + (name?.Length ?? 0) + 6);
        AppendPart(sb, givenLetters);                     // Ưu tiên 1: chữ cái của tên.
        AppendPart(sb, givenTones);                       // Ưu tiên 2: thanh điệu của tên.
        sb.Append(given).Append(EndOfPart);               // Ưu tiên 3: chính chuỗi tên (đã Clean).
        AppendPart(sb, restLetters);                      // Ưu tiên 4: chữ cái họ + đệm.
        AppendPart(sb, restTones);                        // Ưu tiên 5: thanh họ + đệm.
        sb.Append(rest).Append(EndOfPart);                // Ưu tiên 6: chuỗi họ + đệm.
        if (name != null) sb.Append(EndOfPart).Append(name); // Ưu tiên 7: chuỗi gốc chưa chuẩn hóa (phân biệt hoa/thường, khoảng trắng).
        return sb.ToString();
    }

    // Mã hóa dãy số nguyên thành ký tự sao cho THỨ TỰ ORDINAL của chuỗi = thứ tự của dãy số.
    //   - Giá trị nhỏ (< 1000: khoảng trắng, chữ số, chữ cái Việt, thanh 0..5): 1 ký tự = v + 2
    //     (cộng 2 để tránh 0 và EndOfPart = 1).
    //   - Giá trị lớn (ký tự lạ, hạng = 1000 + mã): 2 ký tự — byte cao đặt từ 0x8000 (luôn lớn hơn
    //     mọi ký tự 1-ô ở trên), byte thấp + 2. So từng cặp vẫn giữ đúng thứ tự.
    private static void AppendPart(StringBuilder sb, int[] values)
    {
        foreach (int v in values)
        {
            if (v < 1000) sb.Append((char)(v + 2));     // Mã hóa 1 ký tự.
            else
            {
                int c = v - 1000;                         // Lấy lại mã Unicode gốc.
                sb.Append((char)(0x8000 + (c >> 8))).Append((char)(2 + (c & 0xFF))); // 8 bit cao rồi 8 bit thấp.
            }
        }
        sb.Append(EndOfPart);                             // Kết thúc phần.
    }

    private static (string FamilyAndMiddle, string Given) SplitGivenName(string name)
    {
        int sp = -1;                                       // Vị trí dấu cách CUỐI CÙNG.
        for (int i = name.Length - 1; i >= 0; i--) if (name[i] == ' ') { sp = i; break; } // Quét từ phải sang.
        // Không có dấu cách => cả chuỗi là tên. Ngược lại: trước dấu cách là họ + đệm, sau là tên.
        return sp < 0 ? ("", name) : (name.Substring(0, sp), name.Substring(sp + 1));
    }

    // Phân tích chuỗi thành 2 dãy song song: hạng chữ cái và thanh điệu của từng chữ.
    // Chuỗi được tách NFD: mỗi chữ cái gốc theo sau bởi 0..2 dấu tổ hợp. Có 2 loại dấu:
    //   - Dấu tạo CHỮ CÁI MỚI : trăng (ă), mũ (â ê ô), móc (ơ ư)  => đổi chữ cái.
    //   - Dấu THANH ĐIỆU      : huyền, hỏi, ngã, sắc, nặng        => ghi vào tones.
    // Vd "ỗ" = 'o' + U+0302 (mũ) + U+0303 (ngã) => chữ 'ô', thanh 3 (ngã).
    private static (int[] Letters, int[] Tones) SortKey(string s)
    {
        string d = s.Normalize(NormalizationForm.FormD); // Tách chữ cái và dấu.
        var letters = new int[d.Length];                 // Cấp dư (số chữ <= số ký tự NFD), cắt gọn ở cuối.
        var tones = new int[d.Length];
        int n = 0;                                       // Số chữ đã xử lý.
        for (int i = 0; i < d.Length; i++)
        {
            char c = char.ToLowerInvariant(d[i]);        // Chữ cái gốc, chữ thường.
            int tone = 0;                                // Mặc định thanh ngang.
            // Gom mọi dấu tổ hợp đi liền sau chữ cái này (thứ tự dấu trong NFD không cố định nên xét từng cái).
            while (i + 1 < d.Length && CharUnicodeInfo.GetUnicodeCategory(d[i + 1]) == UnicodeCategory.NonSpacingMark)
            {
                char m = d[++i];                         // Lấy dấu và tiến chỉ số (dấu không thành chữ riêng).
                switch (m)
                {
                    case '̆': if (c == 'a') c = 'ă'; break;                     // Dấu trăng U+0306: a -> ă.
                    case '̂': c = c switch { 'a' => 'â', 'e' => 'ê', 'o' => 'ô', _ => c }; break; // Dấu mũ U+0302.
                    case '̛': c = c switch { 'o' => 'ơ', 'u' => 'ư', _ => c }; break;            // Dấu móc U+031B.
                    case '̀': tone = 1; break;   // Huyền U+0300.
                    case '̉': tone = 2; break;   // Hỏi U+0309.
                    case '̃': tone = 3; break;   // Ngã U+0303.
                    case '́': tone = 4; break;   // Sắc U+0301.
                    case '̣': tone = 5; break;   // Nặng U+0323. (Dấu khác: bỏ qua.)
                }
            }
            letters[n] = Rank(c);                        // Hạng của chữ cái (sau khi đã áp dấu trăng/mũ/móc).
            tones[n] = tone;                             // Thanh của chữ đó.
            n++;
        }
        return (Trim(letters, n), Trim(tones, n));       // Cắt bỏ phần cấp dư.
    }

    private static int Rank(char c)
    {
        if (c == ' ') return 0;                          // Khoảng trắng nhỏ nhất => "an b" < "anb", tên ngắn đứng trước.
        if (c >= '0' && c <= '9') return 1 + (c - '0');  // Chữ số: 1..10, đứng trước chữ cái.
        int idx = Alphabet.IndexOf(c);                   // Vị trí trong bảng chữ cái tiếng Việt.
        return idx >= 0 ? 100 + idx : 1000 + c;          // Chữ Việt: 100..132; ký tự lạ: 1000 + mã Unicode (đứng sau cùng).
    }

    // Trả về n phần tử đầu của a (dùng lại chính a nếu vừa khít, tránh cấp phát).
    private static int[] Trim(int[] a, int n)
    {
        if (a.Length == n) return a;
        var r = new int[n];
        for (int i = 0; i < n; i++) r[i] = a[i];
        return r;
    }

    private static int CompareArrays(int[] x, int[] y)
    {
        // So sánh TỪ ĐIỂN (lexicographic) hai dãy số: phần tử khác nhau đầu tiên quyết định;
        // nếu dãy này là tiền tố của dãy kia thì dãy ngắn hơn đứng trước.
        int len = x.Length < y.Length ? x.Length : y.Length;   // Độ dài phần chung.
        for (int i = 0; i < len; i++)
            if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;    // Khác nhau tại i.
        return x.Length.CompareTo(y.Length);                   // Bằng nhau toàn phần chung => so độ dài.
    }
}
