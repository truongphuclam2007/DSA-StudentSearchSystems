using System.Diagnostics;
using System.Reflection;
using System.Text;

public class NameTrieTests
{
    private static readonly PropertyInfo IsEmptyProp =
        typeof(NameTrie).GetProperty("IsEmpty", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static bool IsEmpty(NameTrie t) => (bool)IsEmptyProp.GetValue(t)!;

    private static List<Student> Sample() =>
    [
        TestData.S("SV01", "Nguyễn Văn An"),
        TestData.S("SV02", "Trần Thị Bích"),
        TestData.S("SV03", "Lê Hoàng Anh"),
        TestData.S("SV04", "Hoàng Đức Duy"),
        TestData.S("SV05", "Nguyễn Thị Ngọc Anh"),
        TestData.S("SV06", "Đặng Quốc Huy"),
        TestData.S("SV07", "Lâm Thảo Vy"),
    ];

    private static NameTrie Build(IEnumerable<Student> students)
    {
        var t = new NameTrie();
        foreach (var s in students) t.Insert(s);
        return t;
    }

    private static string[] Ids(Student[] r) => r.Select(s => s.Sid).ToArray();
    private static string[] SortedIds(Student[] r) => r.Select(s => s.Sid).Order(StringComparer.Ordinal).ToArray();

    // Cách tính đúng "bằng tay": khớp nếu họ tên đầy đủ hoặc một từ bất kỳ (đã bỏ dấu) bắt đầu bằng tiền tố.
    private static bool BruteMatch(Student s, string prefix)
    {
        string p = VietnameseText.Fold(prefix);
        string full = VietnameseText.Fold(s.HoTen);
        return full.StartsWith(p, StringComparison.Ordinal)
            || full.Split(' ').Any(w => w.StartsWith(p, StringComparison.Ordinal));
    }

    // ===================== 1. Happy Path =====================

    [Theory]
    [InlineData("nguyễn", "SV01,SV05")]
    [InlineData("an", "SV01,SV03,SV05")]          // từ "an" và "anh"
    [InlineData("anh", "SV03,SV05")]
    [InlineData("hoàng", "SV03,SV04")]            // tên đệm và họ
    [InlineData("thị", "SV02,SV05")]
    [InlineData("d", "SV04,SV06")]                // "đức", "duy", "đặng" (đ gập thành d)
    [InlineData("lâm thảo", "SV07")]              // tiền tố của họ tên đầy đủ
    [InlineData("nguyễn văn an", "SV01")]
    [InlineData("vy", "SV07")]
    public void SearchByPrefix_Sample(string prefix, string expectedCsv)
    {
        var t = Build(Sample());
        Assert.Equal(expectedCsv.Split(','), SortedIds(t.SearchByPrefix(prefix)));
    }

    [Fact]
    public void Insert_Remove_Count()
    {
        var students = Sample();
        var t = Build(students);
        Assert.Equal(7, t.Count);

        Assert.True(t.Remove(students[0]));
        Assert.Equal(6, t.Count);
        Assert.Equal(["SV05"], Ids(t.SearchByPrefix("nguyễn")));
        Assert.Empty(t.SearchByPrefix("nguyễn văn"));
    }

    [Fact]
    public void Update_Name_RemoveThenInsertRenamed()
    {
        var students = Sample();
        var t = Build(students);
        var old = students[1];   // Trần Thị Bích

        Assert.True(t.Remove(old));
        t.Insert(new Student(old.Sid, "Phạm Thị Bích Ngọc", old.Gpa));

        Assert.Empty(t.SearchByPrefix("trần"));
        Assert.Equal(["SV02"], Ids(t.SearchByPrefix("phạm")));
        Assert.Equal(["SV02", "SV05"], SortedIds(t.SearchByPrefix("ngọc")));
        Assert.Equal(7, t.Count);
    }

    [Fact]
    public void Limit_RestrictsResultCount()
    {
        var t = Build(Sample());
        Assert.Equal(2, t.SearchByPrefix("an", 2).Length);
        Assert.Single(t.SearchByPrefix("an", 1));
        Assert.Equal(3, t.SearchByPrefix("an", 100).Length);
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void EmptyTrie_SearchReturnsEmpty_RemoveFalse()
    {
        var t = new NameTrie();
        Assert.True(IsEmpty(t));
        Assert.Equal(0, t.Count);
        Assert.Empty(t.SearchByPrefix("a"));
        Assert.Empty(t.SearchByPrefix(""));
        Assert.False(t.Remove(TestData.S("SV01")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \n")]
    [InlineData(null)]
    public void EmptyOrWhitespacePrefix_ReturnsAllStudentsOnce(string? prefix)
    {
        // Tiền tố rỗng (sau khi chuẩn hóa) dừng ở gốc => liệt kê toàn bộ, không trùng lặp.
        var t = Build(Sample());
        var r = t.SearchByPrefix(prefix!);
        Assert.Equal(7, r.Length);
        Assert.Equal(7, r.Select(s => s.Sid).Distinct().Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NonPositiveLimit_ReturnsEmpty(int limit)
    {
        Assert.Empty(Build(Sample()).SearchByPrefix("an", limit));
    }

    [Theory]
    [InlineData("zzz")]
    [InlineData("nguyễn văn an x")]   // dài hơn họ tên có thật
    [InlineData("van an")]            // cụm giữa tên: chỉ họ tên đầy đủ được lập chỉ mục theo cụm
    [InlineData("anhh")]
    public void NonExistingPrefix_ReturnsEmpty(string prefix)
    {
        Assert.Empty(Build(Sample()).SearchByPrefix(prefix));
    }

    [Theory]
    [InlineData("  nguyễn  ")]
    [InlineData("nguyễn   văn")]     // khoảng trắng thừa ở giữa được gộp
    [InlineData("\tnguyễn\nvăn ")]
    public void ExtraWhitespaceInPrefix_IsNormalized(string prefix)
    {
        Assert.Contains("SV01", Ids(Build(Sample()).SearchByPrefix(prefix)));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var t = new NameTrie();
        Assert.Throws<ArgumentNullException>(() => t.Insert(null!));
        Assert.Throws<ArgumentNullException>(() => t.Remove(null!));
    }

    [Fact]
    public void SingleStudent_SingleWordName()
    {
        var s = TestData.S("SV01", "An");   // họ tên đầy đủ trùng với từ duy nhất => chỉ 1 khóa
        var t = Build([s]);
        Assert.Equal([s], t.SearchByPrefix("a"));
        Assert.Equal([s], t.SearchByPrefix("An"));
        Assert.True(t.Remove(s));
        Assert.True(IsEmpty(t));
        Assert.Equal(0, t.Count);
    }

    [Fact]
    public void TwoStudents_RemoveOne_SharedPathKept()
    {
        var an = TestData.S("SV01", "Nguyễn Văn An");
        var anh = TestData.S("SV02", "Nguyễn Văn Anh");
        var t = Build([an, anh]);

        Assert.True(t.Remove(an));   // nút "...an" vẫn còn con "h" => không được cắt nhánh
        Assert.Equal(["SV02"], Ids(t.SearchByPrefix("nguyễn văn an")));
        Assert.Equal(["SV02"], Ids(t.SearchByPrefix("an")));

        Assert.True(t.Remove(anh));
        Assert.True(IsEmpty(t));
    }

    [Fact]
    public void Remove_NotInserted_OrDifferentObject_ReturnsFalse()
    {
        var students = Sample();
        var t = Build(students);
        Assert.False(t.Remove(TestData.S("SV99", "Người Lạ")));
        Assert.False(t.Remove(TestData.S("SV01", "Nguyễn Văn An")));   // cùng dữ liệu nhưng khác đối tượng
        Assert.Equal(7, t.Count);
        Assert.True(t.Remove(students[0]));
        Assert.False(t.Remove(students[0]));                            // xóa lần 2
        Assert.Equal(6, t.Count);
    }

    [Fact]
    public void Remove_First_And_Last_InsertedStudents()
    {
        var students = Sample();
        var t = Build(students);
        Assert.True(t.Remove(students[0]));
        Assert.True(t.Remove(students[^1]));
        Assert.Equal(["SV02", "SV03", "SV04", "SV05", "SV06"], SortedIds(t.SearchByPrefix("")));
    }

    [Fact]
    public void RemoveAll_PrunesEveryNode()
    {
        var students = Sample();
        var t = Build(students);
        foreach (var s in students.AsEnumerable().Reverse()) Assert.True(t.Remove(s));
        Assert.True(IsEmpty(t));
        Assert.Empty(t.SearchByPrefix(""));
    }

    [Fact]
    public void RepeatedWordInName_IndexedOnce()
    {
        var s = TestData.S("SV01", "An Văn An");   // "an" xuất hiện 2 lần + họ tên đầy đủ bắt đầu bằng "an"
        var t = Build([s]);
        Assert.Equal([s], t.SearchByPrefix("an"));
        Assert.True(t.Remove(s));
        Assert.True(IsEmpty(t));
    }

    // ===================== 3. Duplicate (tiếng Việt có dấu / không dấu / hoa thường) =====================

    [Theory]
    [InlineData("nguyễn")]
    [InlineData("NGUYỄN")]
    [InlineData("Nguyễn")]
    [InlineData("nGuYễN")]
    [InlineData("nguyen")]
    [InlineData("NGUYEN")]
    [InlineData("ngúyên")]   // dấu sai vẫn khớp vì so khớp sau khi bỏ dấu
    public void Search_IgnoresCaseAndDiacritics(string prefix)
    {
        Assert.Equal(["SV01", "SV05"], SortedIds(Build(Sample()).SearchByPrefix(prefix)));
    }

    [Theory]
    [InlineData("đặng")]
    [InlineData("ĐẶNG")]
    [InlineData("dang")]
    [InlineData("Đang")]
    public void Search_DStrokeFoldsToD(string prefix)
    {
        Assert.Equal(["SV06"], Ids(Build(Sample()).SearchByPrefix(prefix)));
    }

    [Fact]
    public void Search_DecomposedUnicodeInput_MatchesComposed()
    {
        string nfd = "Nguyễn".Normalize(NormalizationForm.FormD);
        var t = Build([TestData.S("SV01", "Nguyễn Văn An".Normalize(NormalizationForm.FormD))]);
        Assert.Equal(["SV01"], Ids(t.SearchByPrefix("nguyễn")));
        Assert.Equal(["SV01"], Ids(t.SearchByPrefix(nfd)));
    }

    [Fact]
    public void SameFoldedName_DifferentAccentsAndCase_AllFound_InVietnameseOrder()
    {
        var plain = TestData.S("SV01", "Le Van An");
        var upper = TestData.S("SV02", "LÊ VĂN AN");
        var proper = TestData.S("SV03", "Lê Văn An");
        var t = Build([proper, plain, upper]);   // chèn lộn xộn để buộc sắp xếp lười

        // e < ê (chữ cái); cùng chữ cái và thanh => so ordinal: 'Ê' (U+00CA) < 'ê' (U+00EA).
        string[] expected = ["SV01", "SV02", "SV03"];
        Assert.Equal(expected, Ids(t.SearchByPrefix("le van an")));
        Assert.Equal(expected, Ids(t.SearchByPrefix("LÊ VĂN AN")));
        Assert.Equal(expected, Ids(t.SearchByPrefix("lê")));
        Assert.Equal(expected, SortedIds(t.SearchByPrefix("văn")));
    }

    [Fact]
    public void SameNameDifferentSid_SortedBySid_NoDuplicates()
    {
        var t = Build(new[] { "SV03", "SV01", "SV05", "SV02", "SV04" }.Select(id => TestData.S(id, "Nguyễn Văn An")));
        var r = t.SearchByPrefix("nguyễn văn an");
        Assert.Equal(["SV01", "SV02", "SV03", "SV04", "SV05"], Ids(r));
        Assert.Equal(5, t.SearchByPrefix("an").Length);   // khớp cả họ tên đầy đủ lẫn từ "an" nhưng không lặp
    }

    [Fact]
    public void InsertAfterSearch_ResortsBucket_RemoveKeepsOrder()
    {
        var t = new NameTrie();
        var s3 = TestData.S("SV03", "Lê An");
        var s1 = TestData.S("SV01", "Lê An");
        t.Insert(s3); t.Insert(s1);
        Assert.Equal(["SV01", "SV03"], Ids(t.SearchByPrefix("lê an")));

        var s2 = TestData.S("SV02", "Lê An");
        t.Insert(s2);                                    // thêm sau khi bucket đã được sắp
        Assert.Equal(["SV01", "SV02", "SV03"], Ids(t.SearchByPrefix("lê an")));

        Assert.True(t.Remove(s2));                       // xóa phần tử giữa bucket
        Assert.Equal(["SV01", "SV03"], Ids(t.SearchByPrefix("lê an")));
    }

    [Fact]
    public void DifferentToneSameLetters_SameBucket_OrderedByTone()
    {
        // Ngang < huyền < hỏi < ngã < sắc < nặng
        var names = new[] { "Lê Mạ", "Lê Má", "Lê Ma", "Lê Mã", "Lê Mà", "Lê Mả" };
        var t = Build(names.Select((n, i) => TestData.S($"SV{i}", n)));
        Assert.Equal(["Lê Ma", "Lê Mà", "Lê Mả", "Lê Mã", "Lê Má", "Lê Mạ"], t.SearchByPrefix("le ma").Select(s => s.HoTen));
    }

    // ===================== 4. Invariant & Stress =====================

    [Fact]
    public void Stress_15kStudents_MatchesBruteForce_ThenRemoveAll()
    {
        var students = TestData.RandomStudents(15_000, seed: 50);
        var sw = Stopwatch.StartNew();
        var t = Build(students);
        sw.Stop();
        Assert.Equal(15_000, t.Count);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"Chèn 15k sinh viên mất {sw.ElapsedMilliseconds} ms");

        string[] prefixes = ["nguyen", "Nguyễn Văn", "lê thị a", "an", "ánh", "ân", "ơn", "ưng", "đ", "d", "h", "tr", "ngọc anh", "bùi bảo", "x", "zz", ""];

        void CheckAll(List<Student> alive)
        {
            foreach (var p in prefixes)
            {
                var result = t.SearchByPrefix(p);
                Assert.Equal(result.Length, result.Select(s => s.Sid).Distinct().Count());   // không trùng
                var expected = alive.Where(s => BruteMatch(s, p)).Select(s => s.Sid).Order(StringComparer.Ordinal);
                Assert.Equal(expected, SortedIds(result));

                var limited = t.SearchByPrefix(p, 25);
                Assert.Equal(Math.Min(25, result.Length), limited.Length);
                Assert.All(limited, s => Assert.True(BruteMatch(s, p)));
            }
        }

        CheckAll(students);

        var rnd = new Random(51);
        var alive = students.ToList();
        for (int i = 0; i < 7_500; i++)
        {
            int idx = rnd.Next(alive.Count);
            Assert.True(t.Remove(alive[idx]));
            alive[idx] = alive[^1];
            alive.RemoveAt(alive.Count - 1);
        }
        Assert.Equal(alive.Count, t.Count);
        CheckAll(alive);

        foreach (var s in alive) Assert.True(t.Remove(s));
        Assert.Equal(0, t.Count);
        Assert.True(IsEmpty(t));
    }

    [Fact]
    public void Stress_BucketResultsAreSortedByVietnameseNameThenSid()
    {
        var students = TestData.RandomStudents(10_000, seed: 52);
        var t = Build(students);
        // Mọi sinh viên có tên "an" nằm chung bucket của từ "an" => kết quả phải theo thứ tự (tên, MSSV).
        var r = t.SearchByPrefix("an").Where(s => VietnameseText.Fold(s.HoTen).Split(' ').Contains("an")).ToArray();
        Assert.NotEmpty(r);
        var exact = t.SearchByPrefix("an").TakeWhile(s => VietnameseText.Fold(s.HoTen).Split(' ').Contains("an")).ToArray();
        for (int i = 1; i < exact.Length; i++)
        {
            int c = VietnameseText.Compare(exact[i - 1].HoTen, exact[i].HoTen);
            Assert.True(c < 0 || (c == 0 && string.CompareOrdinal(exact[i - 1].Sid, exact[i].Sid) < 0));
        }
    }
}
