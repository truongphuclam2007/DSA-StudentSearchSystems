# DSA-StudentSearchSystem

Hệ thống quản lý và tra cứu sinh viên (MSSV, họ tên, GPA thang 4) cho môn **Cấu trúc dữ liệu và Giải thuật**.
Mọi cấu trúc dữ liệu đều **tự cài đặt**: `Core/`, `Models/` và `Services/` không dùng `List`, `Dictionary`, `HashSet`,
`SortedDictionary` hay LINQ. Giao diện web viết bằng Blazor Server, đã thử với **1 triệu sinh viên**.

## Mục lục

- [Yêu cầu và cách chạy](#yêu-cầu-và-cách-chạy)
- [Cấu trúc thư mục](#cấu-trúc-thư-mục)
- [Cấu trúc dữ liệu và thuật toán](#cấu-trúc-dữ-liệu-và-thuật-toán)
- [Độ phức tạp](#độ-phức-tạp)
- [Giao diện](#giao-diện)
- [Tối ưu cho dữ liệu lớn](#tối-ưu-cho-dữ-liệu-lớn)
- [Kiểm thử](#kiểm-thử)
- [Định dạng dữ liệu](#định-dạng-dữ-liệu)

## Yêu cầu và cách chạy

Cần [.NET SDK 10](https://dotnet.microsoft.com/download) trở lên.

```bash
# Giao diện web: mở http://localhost:5080 -> "Get started" -> trang /students
cd UI && dotnet run

# Bản console: nạp seed_data.json và in danh sách theo GPA giảm dần
dotnet run

# Chạy toàn bộ unit test (xUnit)
cd Tests && dotnet test
```

Lần chạy UI đầu tiên nạp dữ liệu mẫu `seed_data.json` (20 sinh viên). Mọi thay đổi sau đó được lưu vào `UI/students.json`.
File mẫu gốc không bao giờ bị ghi đè. Muốn quay về dữ liệu mẫu thì xóa `UI/students.json`.

## Cấu trúc thư mục

```text
├── Core/                     Cấu trúc dữ liệu và thuật toán (tự cài đặt)
│   ├── StudentHashTable.cs   Bảng băm theo MSSV
│   ├── OrderStatisticAVL.cs  Cây AVL thống kê thứ tự theo GPA
│   ├── NameTrie.cs           Trie tìm theo tiền tố họ tên
│   ├── DynamicArray.cs       Mảng động
│   ├── SortedArray.cs        Mảng luôn giữ thứ tự
│   ├── MergeSort.cs          Sắp xếp trộn (ổn định)
│   └── VietnameseText.cs     Chuẩn hóa và so sánh chuỗi tiếng Việt
├── Models/
│   ├── Student.cs            Sinh viên: kiểm tra và chuẩn hóa dữ liệu
│   └── GpaKey.cs             Khóa (GPA, MSSV) của cây AVL
├── Services/
│   ├── StudentService.cs     Điều phối, giữ mọi chỉ mục luôn đồng bộ
│   ├── CsvImport.cs          Nhập file CSV
│   └── JsonStorage.cs        Lưu / nạp JSON
├── UI/                       Giao diện web Blazor Server
├── Tests/                    Unit test xUnit, mỗi class một file
├── Program.cs                Bản console
└── seed_data.json            Dữ liệu mẫu
```

Mã nguồn trong `Core/`, `Models/` và `Services/` có comment giải thích từng bước thuật toán.

## Cấu trúc dữ liệu và thuật toán

`StudentService` giữ **cùng một tập sinh viên** trong nhiều cấu trúc. Mỗi cấu trúc phục vụ một loại truy vấn, và mọi
thao tác thêm / sửa / xóa đều cập nhật tất cả. Các cấu trúc chỉ lưu tham chiếu tới cùng các đối tượng `Student`, nên
dữ liệu không bị nhân bản.

### Ba chỉ mục chính

| Chỉ mục | Cấu trúc | Ý tưởng chính |
|---|---|---|
| MSSV | **Bảng băm** (`StudentHashTable`) | Hàm băm đa thức cơ số 31 (Horner, lấy mod mỗi bước). Xử lý đụng độ bằng danh sách liên kết đơn (separate chaining). Gấp đôi số ô và băm lại khi hệ số tải > 0.75. |
| GPA | **Cây AVL thống kê thứ tự** (`OrderStatisticAvl`) | Khóa là cặp (GPA, MSSV) nên sinh viên trùng GPA vẫn có khóa riêng. Tự cân bằng bằng 4 kiểu xoay (LL, LR, RR, RL). Mỗi nút lưu `Size` của cây con, nhờ đó tìm hạng k và đếm theo khoảng chỉ mất O(log n). |
| Họ tên | **Trie** (`NameTrie`) | Khóa đã bỏ dấu, viết thường. Mỗi sinh viên được lập chỉ mục theo họ tên đầy đủ và theo từng từ sau họ, nên gõ tên hay tên đệm đều tìm ra. Họ không cần khóa riêng vì nó luôn là tiền tố của họ tên đầy đủ. Con của mỗi nút là danh sách liên kết đã sắp. Danh sách sinh viên ở mỗi nút chỉ được sắp khi có người tìm tới (sắp lười). |

### Cấu trúc và thuật toán hỗ trợ

| File | Nội dung |
|---|---|
| `DynamicArray.cs` | Mảng động thay cho `List<T>`. Gấp đôi sức chứa khi đầy, nên `Add` là O(1) khấu hao. |
| `MergeSort.cs` | Sắp xếp trộn ổn định, O(n log n), dùng một mảng đệm chung. Bỏ qua bước trộn khi hai nửa đã nối tiếp đúng thứ tự, nên dữ liệu đã sắp sẵn chỉ tốn n − 1 phép so sánh. |
| `SortedArray.cs` | Dựng một lần bằng merge sort. Sau đó thêm / xóa bằng tìm nhị phân rồi dời phần tử. |
| `VietnameseText.cs` | Chuẩn hóa Unicode (NFC/NFD), bỏ dấu, so sánh theo bảng chữ cái tiếng Việt (a < ă < â < b < … < d < đ < …). Chữ cái quyết định trước, thanh điệu (ngang < huyền < hỏi < ngã < sắc < nặng) phân xử sau. Họ tên được sắp theo kiểu Việt Nam: **tên trước, rồi họ và đệm**. |
| `StudentService.cs` | Chọn thuật toán theo kích thước kết quả. Ví dụ: khi tìm theo khoảng GPA rộng, dùng **counting sort** trên 401 mức GPA thay cho sắp xếp so sánh. |

## Độ phức tạp

n = số sinh viên, k = số kết quả, L = độ dài tên, W = số từ trong tên, P = độ dài tiền tố, σ = số con của một nút Trie.

| Thao tác | Độ phức tạp |
|---|---|
| Insert / Delete / Update | O(log n + W · L · σ) trung bình, cộng O(n) dời phần tử trong `SortedArray` (chép một vùng nhớ liền, khoảng 1 ms cho một triệu phần tử) |
| FindById | O(1) trung bình |
| FindByGpa (một giá trị / khoảng) | O(log n + k log k): lấy từ cây rồi sắp theo tên. Khi k ≥ n/8: O(n) bằng counting sort |
| CountByGpa / SelectKth | O(log n) |
| TopK | O(log n + k): duyệt ngược cây, dừng ngay khi đủ k |
| ListAll theo GPA | O(n): duyệt ngược cây, không cần sắp |
| ListAll theo MSSV / tên | O(n log n) lần đầu (merge sort), các lần sau O(n) để chép ra |
| SuggestNames | O(P · σ + V), với V = số nút Trie được duyệt trước khi đủ số kết quả yêu cầu |
| GPA trung bình | O(1): tổng GPA được cộng dồn khi thêm / sửa / xóa |

## Giao diện

- **Tổng quan:** tổng số sinh viên, GPA trung bình, GPA cao nhất (`SelectKth(1)`), số sinh viên xuất sắc có GPA ≥ 3.60 (`CountInRange`).
- **Tìm kiếm:**
  - theo **SID** (bảng băm);
  - theo **tên** (Trie, gợi ý ngay khi gõ, có dấu hay không dấu đều được);
  - theo **khoảng GPA** (cây AVL);
  - **Top K** (huy chương cho hạng 1–3).

  Mỗi lần tìm đều hiện số kết quả và thời gian chạy (ms).
- **Bảng kết quả:** phân trang 10 dòng. Ở chế độ "Show all", bấm tiêu đề SID / Name / GPA để đổi cách sắp xếp.
- **Xếp loại:** Excellent ≥ 3.6, Very good ≥ 3.2, Good ≥ 2.5, Average ≥ 2.0, Weak < 2.0.
- **Thêm / sửa / xóa:** thao tác qua hộp thoại. SID không sửa được. Khi xóa, hộp thoại xác nhận hiện SID và tên thật để tránh xóa nhầm. Có thông báo khi thành công hoặc có lỗi (ví dụ trùng SID).
- **Nhập CSV** (tối đa 50 MB). Có hai chế độ:
  - **Merge:** SID đã có thì cập nhật, SID mới thì thêm, sinh viên không có trong file giữ nguyên.
  - **Replace:** cho xem trước số sinh viên sẽ thêm / đổi / bị loại. Nếu file không có dòng hợp lệ nào thì từ chối, để tránh xóa sạch danh sách.

  Dòng lỗi được bỏ qua và liệt kê kèm số dòng.
- **Dữ liệu lớn:** truy vấn và việc lưu file đều chạy nền. Trong lúc chờ, trang hiện "Loading..." và vẫn bấm được.

## Tối ưu cho dữ liệu lớn

Số đo với 1.000.000 sinh viên:

| Thao tác | Trước | Sau | Cách làm |
|---|---|---|---|
| Show all theo tên | 61 s | 0,03 s | Mỗi `Student` lưu sẵn khóa tên (một chuỗi, so bằng `CompareOrdinal`). `SortedArray` giữ sẵn thứ tự và được dựng ở luồng nền lúc khởi động. |
| Show all theo SID | 1,4 s | 0,02 s | `SortedArray` giữ sẵn thứ tự |
| Tìm GPA 0 – 4 | 39 s | 0,34 s | Counting sort ổn định trên 401 mức GPA, chạy trên danh sách đã sắp theo tên: O(n) |
| GPA trung bình | 0,3 s mỗi lần | O(1) | Tổng GPA lưu bằng số nguyên (đơn vị 0,01), cộng dồn khi thêm / sửa / xóa |
| Lưu sau thêm / sửa / xóa | 4,2 s (đứng trang) | chạy nền | Gộp các lần lưu liên tiếp; ghi ra file tạm rồi mới thay file thật |

## Kiểm thử

```bash
cd Tests && dotnet test
```

Có 254 test, mỗi class trong `Core/` và `Models/` có một file test riêng. Test cho mỗi cấu trúc chia làm 4 nhóm:

1. **Happy path:** thêm, tìm, cập nhật, xóa, sắp xếp với dữ liệu bình thường.
2. **Trường hợp biên:** 0 / 1 / 2 phần tử; phần tử ở đầu, ở cuối, hoặc không tồn tại; chuỗi `""` và `"   "`; GPA 0.0, 4.0, 10.0, NaN.
3. **Trùng khóa và đụng độ:**
   - nhiều sinh viên trùng GPA;
   - tên có dấu / không dấu / lệch hoa thường;
   - bộ khóa `AaAa`, `AaBB`, `BBAa`, `BBBB` đụng độ ở mọi kích thước bảng băm, dùng để kiểm tra việc xóa nút ở đầu, giữa và cuối chuỗi.
4. **Bất biến và dữ liệu lớn:**
   - sau chuỗi thêm / xóa ngẫu nhiên trên cây AVL, kiểm tra balance factor, `Height`, `Size` và thứ tự BST ở mọi nút (duyệt độc lập bằng reflection);
   - đối chiếu `SelectKth` và các phép đếm với một List chuẩn;
   - chạy với 10.000 – 100.000 bản ghi ngẫu nhiên.

Dữ liệu ngẫu nhiên dùng seed cố định nên mọi lỗi đều tái hiện được.

Có 1 test đang được bỏ qua (`Skip`) để ghi lại một hạn chế đã biết của `SortedArray.Remove`. Hàm này chỉ xét phần tử
tại vị trí tìm nhị phân trả về, nên nếu hàm so sánh trả 0 cho hai đối tượng khác nhau thì có thể không xóa được.
`StudentService` không bị ảnh hưởng, vì các hàm so sánh của nó luôn so thêm MSSV khi khóa chính bằng nhau.

## Định dạng dữ liệu

**JSON** (`seed_data.json`, `UI/students.json`):

```json
[
  { "sid": "DH250001", "hoTen": "Nguyễn Văn An", "gpa": 3.45 },
  { "sid": "DH250002", "hoTen": "Trần Thị Bích", "gpa": 3.80 }
]
```

Khi nạp, tên trường không phân biệt hoa thường. Trường cũ `mssv` vẫn được chấp nhận thay cho `sid`.

**CSV:** gồm 3 cột MSSV, họ tên, GPA; các cột khác bị bỏ qua.

```csv
MSSV;Họ và tên;Điểm TB
DH250001;Nguyễn Văn An;3,45
DH250002;"Trần Thị Bích";3.80
```

- **Dòng tiêu đề:** không bắt buộc. Tên cột tiếng Việt hay tiếng Anh, có dấu hay không dấu đều được nhận (ví dụ `MSSV`, `Mã SV`, `SID`; `Họ tên`, `Name`; `GPA`, `Điểm TB`). Nếu không có tiêu đề, chương trình tự tìm cột GPA.
- **Dấu phân cách:** `,`, `;` hoặc tab, tự nhận biết. Cũng hỗ trợ dòng `sep=;` mà Excel thêm vào đầu file.
- **GPA:** viết `3.45` hay `3,45` đều được, và phải nằm trong [0, 4].
- **Mã hóa:** UTF-8 (có hoặc không có BOM) hoặc Windows-1258.
- **Ô trong ngoặc kép:** đọc đúng theo chuẩn RFC 4180, kể cả khi ô chứa dấu phân cách hoặc xuống dòng.
