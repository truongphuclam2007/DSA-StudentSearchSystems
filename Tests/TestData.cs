// Dữ liệu dùng chung cho các file test: tạo sinh viên mẫu và sinh viên ngẫu nhiên (seed cố định
// để lỗi luôn tái hiện được).
public static class TestData
{
    public static Student S(string sid, string name = "Nguyễn Văn An", double gpa = 3.0) => new(sid, name, gpa);

    public static readonly string[] FamilyNames =
        ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý"];

    public static readonly string[] MiddleNames =
        ["Văn", "Thị", "Minh", "Ngọc", "Đức", "Thanh", "Quốc", "Gia", "Hoàng", "Thu", "Xuân", "Bảo"];

    public static readonly string[] GivenNames =
        ["An", "Anh", "Bình", "Châu", "Dũng", "Duy", "Hà", "Hải", "Hương", "Khánh", "Lan", "Long", "Mai", "Nam",
         "Ngọc", "Phong", "Quyên", "Sơn", "Tâm", "Trung", "Vy", "Yến", "Ánh", "Ân", "Ơn", "Ưng"];

    public static string RandomName(Random rnd) =>
        $"{FamilyNames[rnd.Next(FamilyNames.Length)]} {MiddleNames[rnd.Next(MiddleNames.Length)]} {GivenNames[rnd.Next(GivenNames.Length)]}";

    // GPA lấy theo bước 0.01 trong [0, 4] => 401 giá trị, nên với n lớn sẽ có rất nhiều GPA trùng nhau.
    public static double RandomGpa(Random rnd) => rnd.Next(0, 401) / 100.0;

    public static List<Student> RandomStudents(int n, int seed)
    {
        var rnd = new Random(seed);
        var list = new List<Student>(n);
        for (int i = 0; i < n; i++) list.Add(new Student($"SV{i:D7}", RandomName(rnd), RandomGpa(rnd)));
        // Xáo trộn để thứ tự chèn không trùng thứ tự MSSV.
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}
