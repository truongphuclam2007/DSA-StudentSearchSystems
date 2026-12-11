using System.Diagnostics;
using System.Reflection;

public class StudentHashTableTests
{
    // Hash(string, int) là internal: gọi qua reflection để kiểm tra va chạm trên đúng hàm băm thật.
    private static readonly Func<string, int, int> Hash =
        typeof(StudentHashTable).GetMethod("Hash", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<string, int, int>>();

    // Với h = h*31 + c: "Aa" và "BB" cho cùng giá trị 2112 trước khi lấy mod => va chạm ở MỌI capacity.
    // Ghép lại được 4 khóa cùng va chạm: AaAa, AaBB, BBAa, BBBB.
    private static readonly string[] Colliding = ["AaAa", "AaBB", "BBAa", "BBBB"];

    // ===================== 1. Happy Path =====================

    [Fact]
    public void Add_Find_Remove_Basic()
    {
        var t = new StudentHashTable();
        var a = TestData.S("SV01", "Nguyễn Văn An");
        var b = TestData.S("SV02", "Trần Thị Bích");

        Assert.True(t.Add(a));
        Assert.True(t.Add(b));
        Assert.Equal(2, t.Count);
        Assert.Same(a, t.Find("SV01"));
        Assert.Same(b, t.Find("SV02"));

        Assert.True(t.Remove("SV01"));
        Assert.Null(t.Find("SV01"));
        Assert.Same(b, t.Find("SV02"));
        Assert.Equal(1, t.Count);
    }

    [Fact]
    public void Update_RemoveThenAddNewObjectWithSameSid()
    {
        var t = new StudentHashTable();
        t.Add(TestData.S("SV01", "Tên Cũ", 2.0));

        Assert.True(t.Remove("SV01"));
        var updated = TestData.S("SV01", "Tên Mới", 3.5);
        Assert.True(t.Add(updated));

        Assert.Same(updated, t.Find("SV01"));
        Assert.Equal(1, t.Count);
    }

    [Fact]
    public void ToArray_ContainsEveryStudentExactlyOnce()
    {
        var t = new StudentHashTable();
        var students = Enumerable.Range(0, 50).Select(i => TestData.S($"SV{i:D3}")).ToList();
        foreach (var s in students) t.Add(s);

        var arr = t.ToArray();
        Assert.Equal(50, arr.Length);
        Assert.Equal(students.Select(s => s.Sid).Order(), arr.Select(s => s.Sid).Order());
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void Empty_FindNull_RemoveFalse_ToArrayEmpty()
    {
        var t = new StudentHashTable();
        Assert.Equal(0, t.Count);
        Assert.Equal(0.0, t.LoadFactor);
        Assert.Null(t.Find("SV01"));
        Assert.False(t.Remove("SV01"));
        Assert.Empty(t.ToArray());
    }

    [Fact]
    public void NullArguments()
    {
        var t = new StudentHashTable();
        Assert.Throws<ArgumentNullException>(() => t.Add(null!));
        Assert.Null(t.Find(null!));
        Assert.False(t.Remove(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void EmptyOrWhitespaceKey_NotFound(string key)
    {
        var t = new StudentHashTable();
        t.Add(TestData.S("SV01"));
        Assert.Null(t.Find(key));
        Assert.False(t.Remove(key));
        Assert.Equal(1, t.Count);
    }

    [Fact]
    public void SidIsTrimmedByStudent_TableItselfDoesNotTrim()
    {
        var t = new StudentHashTable();
        t.Add(new Student("  SV01  ", "Lê An", 3.0));   // Student cắt khoảng trắng => khóa "SV01"
        Assert.NotNull(t.Find("SV01"));
        Assert.Null(t.Find("  SV01  "));                // bảng băm so khớp chính xác; việc Trim thuộc về StudentService
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void NonPositiveCapacity_FallsBackToDefault(int cap)
    {
        var t = new StudentHashTable(cap);
        Assert.Equal(16, t.Capacity);
    }

    [Fact]
    public void CapacityOne_StillWorksThroughRehash()
    {
        var t = new StudentHashTable(1);
        for (int i = 0; i < 20; i++) Assert.True(t.Add(TestData.S($"SV{i}")));
        for (int i = 0; i < 20; i++) Assert.NotNull(t.Find($"SV{i}"));
        Assert.True(t.LoadFactor <= 0.75);
    }

    [Fact]
    public void SingleElement_RemoveMakesEmpty()
    {
        var t = new StudentHashTable();
        t.Add(TestData.S("SV01"));
        Assert.True(t.Remove("SV01"));
        Assert.Equal(0, t.Count);
        Assert.Empty(t.ToArray());
        Assert.False(t.Remove("SV01"));
    }

    [Fact]
    public void TwoElements_RemoveBoth()
    {
        var t = new StudentHashTable();
        t.Add(TestData.S("SV01"));
        t.Add(TestData.S("SV02"));
        Assert.True(t.Remove("SV02"));
        Assert.True(t.Remove("SV01"));
        Assert.Equal(0, t.Count);
    }

    [Fact]
    public void Remove_NonExisting_CountUnchanged()
    {
        var t = new StudentHashTable();
        t.Add(TestData.S("SV01"));
        Assert.False(t.Remove("SV99"));
        Assert.Equal(1, t.Count);
    }

    [Fact]
    public void Hash_EmptyString_IsZero_AndAlwaysInRange()
    {
        Assert.Equal(0, Hash("", 16));
        var rnd = new Random(10);
        foreach (int cap in new[] { 1, 2, 3, 16, 17, 1024, 1 << 20 })
            for (int i = 0; i < 200; i++)
            {
                string k = new string(Enumerable.Range(0, rnd.Next(1, 30)).Select(_ => (char)rnd.Next(1, char.MaxValue)).ToArray());
                int h = Hash(k, cap);
                Assert.InRange(h, 0, cap - 1);
            }
    }

    // ===================== 3. Duplicate & Collision =====================

    [Fact]
    public void Add_DuplicateSid_Rejected_KeepsFirstObject()
    {
        var t = new StudentHashTable();
        var first = TestData.S("SV01", "Người Thứ Nhất");
        Assert.True(t.Add(first));
        Assert.False(t.Add(TestData.S("SV01", "Người Thứ Hai")));
        Assert.Equal(1, t.Count);
        Assert.Same(first, t.Find("SV01"));
    }

    [Fact]
    public void Sid_IsCaseSensitive()
    {
        var t = new StudentHashTable();
        Assert.True(t.Add(TestData.S("SV01")));
        Assert.True(t.Add(TestData.S("sv01")));
        Assert.Equal(2, t.Count);
    }

    [Fact]
    public void CollidingKeys_HaveSameHashAtEveryCapacity()
    {
        foreach (int cap in new[] { 2, 16, 31, 64, 1000, 1 << 16 })
        {
            int h = Hash(Colliding[0], cap);
            Assert.All(Colliding, k => Assert.Equal(h, Hash(k, cap)));
        }
    }

    [Fact]
    public void Collision_AllFindable_CollisionCountIncrements()
    {
        var t = new StudentHashTable(64);
        foreach (var k in Colliding) Assert.True(t.Add(TestData.S(k)));

        Assert.Equal(64, t.Capacity);                 // không rehash => cả 4 nằm cùng 1 chuỗi
        Assert.Equal(3, t.CollisionCount);            // khóa đầu tiên không tính là va chạm
        foreach (var k in Colliding) Assert.Equal(k, t.Find(k)!.Sid);
    }

    [Fact]
    public void Collision_DuplicateInsideChain_Rejected()
    {
        var t = new StudentHashTable(64);
        foreach (var k in Colliding) t.Add(TestData.S(k));
        Assert.False(t.Add(TestData.S("AaBB")));      // trùng với phần tử nằm giữa chuỗi
        Assert.Equal(4, t.Count);
    }

    // Chuỗi được chèn vào đầu: thêm AaAa, AaBB, BBAa, BBBB => chuỗi BBBB -> BBAa -> AaBB -> AaAa.
    [Theory]
    [InlineData("AaBB")]   // giữa chuỗi
    [InlineData("BBAa")]   // giữa chuỗi
    [InlineData("BBBB")]   // đầu chuỗi
    [InlineData("AaAa")]   // cuối chuỗi
    public void Collision_RemoveAnyPositionInChain_OthersStillFound(string victim)
    {
        var t = new StudentHashTable(64);
        foreach (var k in Colliding) t.Add(TestData.S(k));

        Assert.True(t.Remove(victim));
        Assert.Null(t.Find(victim));
        Assert.Equal(3, t.Count);
        foreach (var k in Colliding.Where(k => k != victim)) Assert.NotNull(t.Find(k));
        Assert.False(t.Remove(victim));
    }

    [Fact]
    public void Collision_RemoveMiddleThenReAdd()
    {
        var t = new StudentHashTable(64);
        foreach (var k in Colliding) t.Add(TestData.S(k));
        Assert.True(t.Remove("AaBB"));
        Assert.True(t.Remove("BBAa"));
        var again = TestData.S("AaBB", "Thêm Lại");
        Assert.True(t.Add(again));
        Assert.Same(again, t.Find("AaBB"));
        Assert.NotNull(t.Find("AaAa"));
        Assert.NotNull(t.Find("BBBB"));
        Assert.Null(t.Find("BBAa"));
        Assert.Equal(3, t.Count);
    }

    [Fact]
    public void Collision_SurvivesRehash()
    {
        var t = new StudentHashTable(4);
        foreach (var k in Colliding) t.Add(TestData.S(k));   // 4/4 > 0.75 => đã rehash
        Assert.True(t.Capacity > 4);
        foreach (var k in Colliding) Assert.NotNull(t.Find(k));
        Assert.True(t.Remove("AaBB"));
        Assert.Equal(["AaAa", "BBAa", "BBBB"], t.ToArray().Select(s => s.Sid).Order());
    }

    [Fact]
    public void BruteForceCollisions_RemoveMiddle_WithRealHash()
    {
        // Tìm 5 MSSV dạng "SVxxxx" rơi vào cùng bucket ở capacity 1024 bằng chính hàm Hash thật.
        const int cap = 1024;
        var group = Enumerable.Range(0, 200_000).Select(i => $"SV{i}")
            .GroupBy(k => Hash(k, cap)).First(g => g.Count() >= 5).Take(5).ToArray();

        var t = new StudentHashTable(cap);
        foreach (var k in group) t.Add(TestData.S(k));
        Assert.Equal(4, t.CollisionCount);

        Assert.True(t.Remove(group[2]));
        Assert.Null(t.Find(group[2]));
        foreach (var k in group.Where((_, i) => i != 2)) Assert.NotNull(t.Find(k));
    }

    // ===================== 4. Invariant & Stress =====================

    [Fact]
    public void Rehash_DoublesCapacity_WhenLoadFactorExceeds075()
    {
        var t = new StudentHashTable(16);
        for (int i = 0; i < 12; i++) t.Add(TestData.S($"SV{i}"));
        Assert.Equal(16, t.Capacity);                // 12/16 = 0.75 chưa vượt
        t.Add(TestData.S("SV12"));
        Assert.Equal(32, t.Capacity);                // 13/16 > 0.75 => gấp đôi
        for (int i = 0; i <= 12; i++) Assert.NotNull(t.Find($"SV{i}"));
    }

    [Fact]
    public void Stress_100kStudents_RandomOps_MatchDictionary()
    {
        var rnd = new Random(11);
        var students = TestData.RandomStudents(100_000, seed: 12);
        var t = new StudentHashTable();
        var model = new Dictionary<string, Student>();

        var sw = Stopwatch.StartNew();
        foreach (var s in students)
        {
            Assert.True(t.Add(s));
            model[s.Sid] = s;
            Assert.True(t.LoadFactor <= 0.75);
        }
        // Xóa ngẫu nhiên khoảng 1/3, trong đó có cả khóa không tồn tại.
        for (int i = 0; i < 40_000; i++)
        {
            string sid = rnd.Next(4) == 0 ? $"NOPE{i}" : students[rnd.Next(students.Count)].Sid;
            Assert.Equal(model.Remove(sid), t.Remove(sid));
        }
        sw.Stop();

        Assert.Equal(model.Count, t.Count);
        foreach (var s in students)
        {
            var found = t.Find(s.Sid);
            if (model.ContainsKey(s.Sid)) Assert.Same(s, found);
            else Assert.Null(found);
        }
        Assert.Equal(model.Count, t.ToArray().Length);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"100k thêm + 40k xóa mất {sw.ElapsedMilliseconds} ms");
    }
}
