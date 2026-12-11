using System.Diagnostics;
using System.Reflection;

public class OrderStatisticAvlTests
{
    // ---------- Bộ kiểm tra bất biến độc lập (không dựa vào IsBalanced() của chính cây) ----------
    // Duyệt mọi node qua reflection, tự tính chiều cao/kích thước rồi so với giá trị lưu trong node.

    private static readonly FieldInfo RootField =
        typeof(OrderStatisticAvl).GetField("_root", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static (int Height, int Size) VerifyNode(object? node, GpaKey? lo, GpaKey? hi, ref int nodes)
    {
        if (node == null) return (0, 0);
        var t = node.GetType();
        var key = (GpaKey)t.GetField("Key")!.GetValue(node)!;
        var value = (Student)t.GetField("Value")!.GetValue(node)!;
        var left = t.GetField("Left")!.GetValue(node);
        var right = t.GetField("Right")!.GetValue(node);
        int storedHeight = (int)t.GetField("Height")!.GetValue(node)!;
        int storedSize = (int)t.GetField("Size")!.GetValue(node)!;

        Assert.Equal(value.Gpa, key.Gpa);                  // khóa khớp với dữ liệu của sinh viên
        Assert.Equal(value.Sid, key.Sid);
        if (lo is { } l) Assert.True(key.CompareTo(l) > 0, "Vi phạm thứ tự BST (bên phải)");
        if (hi is { } h) Assert.True(key.CompareTo(h) < 0, "Vi phạm thứ tự BST (bên trái)");

        var (lh, ls) = VerifyNode(left, lo, key, ref nodes);
        var (rh, rs) = VerifyNode(right, key, hi, ref nodes);
        nodes++;

        int bf = lh - rh;
        Assert.InRange(bf, -1, 1);                          // balance factor
        Assert.Equal(1 + Math.Max(lh, rh), storedHeight);  // Height lưu đúng
        Assert.Equal(1 + ls + rs, storedSize);             // Size lưu đúng (order-statistic)
        return (storedHeight, storedSize);
    }

    private static void AssertInvariants(OrderStatisticAvl t)
    {
        int nodes = 0;
        var (height, size) = VerifyNode(RootField.GetValue(t), null, null, ref nodes);
        Assert.Equal(nodes, size);
        Assert.Equal(nodes, t.Count);
        Assert.Equal(height, t.Height);
        Assert.True(t.IsBalanced());
        // Chiều cao AVL: h < 1.4405·log2(n+2) − 0.3277
        Assert.True(height <= 1.4405 * Math.Log2(nodes + 2), $"Cây quá cao: h={height}, n={nodes}");
    }

    private static OrderStatisticAvl Build(IEnumerable<Student> students)
    {
        var t = new OrderStatisticAvl();
        foreach (var s in students) t.Insert(s);
        return t;
    }

    private static readonly Student[] Sample =
    [
        TestData.S("DH01", "Nguyễn Văn An", 3.45), TestData.S("DH02", "Trần Thị Bích", 3.80),
        TestData.S("DH03", "Lê Hoàng Anh", 2.95), TestData.S("DH04", "Phạm Minh Châu", 3.45),
        TestData.S("DH05", "Hoàng Đức Duy", 2.10), TestData.S("DH06", "Vũ Thị Hà", 3.92),
        TestData.S("DH07", "Đặng Quốc Huy", 1.85), TestData.S("DH08", "Ngô Thị Ngọc Anh", 4.00),
        TestData.S("DH09", "Trịnh Công Nam", 0.00), TestData.S("DH10", "Lâm Thảo Vy", 3.55),
    ];

    // ===================== 1. Happy Path =====================

    [Fact]
    public void Insert_CountAndBalanced()
    {
        var t = Build(Sample);
        Assert.Equal(10, t.Count);
        AssertInvariants(t);
    }

    [Fact]
    public void SelectKth_OneIsHighestGpa_CountIsLowest()
    {
        var t = Build(Sample);
        Assert.Equal("DH08", t.SelectKth(1).Sid);         // 4.00
        Assert.Equal("DH06", t.SelectKth(2).Sid);         // 3.92
        Assert.Equal("DH09", t.SelectKth(t.Count).Sid);   // 0.00
    }

    [Fact]
    public void TopK_ReturnsHighestInDescendingOrder()
    {
        var t = Build(Sample);
        Assert.Equal(["DH08", "DH06", "DH02"], t.TopK(3).Select(s => s.Sid));
    }

    [Fact]
    public void InOrderDescending_SortedByGpaDescThenSidDesc()
    {
        var t = Build(Sample);
        var expected = Sample.OrderByDescending(s => s.Gpa).ThenByDescending(s => s.Sid, StringComparer.Ordinal).Select(s => s.Sid);
        Assert.Equal(expected, t.InOrderDescending().Select(s => s.Sid));
    }

    [Fact]
    public void FindRange_And_CountInRange()
    {
        var t = Build(Sample);
        var r = t.FindRange(3.0, 3.6);
        Assert.Equal(["DH01", "DH04", "DH10"], r.Select(s => s.Sid));   // tăng theo (GPA, MSSV)
        Assert.Equal(3, t.CountInRange(3.0, 3.6));
    }

    [Fact]
    public void Remove_ByKey_ThenNotFound()
    {
        var t = Build(Sample);
        var victim = Sample[2];
        Assert.True(t.Remove(GpaKey.From(victim)));
        Assert.Equal(9, t.Count);
        Assert.Empty(t.FindExact(victim.Gpa));
        AssertInvariants(t);
    }

    [Fact]
    public void Update_Gpa_RemoveOldKeyInsertNew()
    {
        var t = Build(Sample);
        var old = Sample[8];                                 // DH09, 0.00
        Assert.True(t.Remove(GpaKey.From(old)));
        var updated = new Student(old.Sid, old.HoTen, 3.99);
        Assert.True(t.Insert(updated));

        Assert.Equal(10, t.Count);
        Assert.Equal("DH09", t.SelectKth(2).Sid);            // ngay sau 4.00
        Assert.Equal(0, t.CountInRange(0.0, 0.0));
        AssertInvariants(t);
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void Empty_Tree()
    {
        var t = new OrderStatisticAvl();
        Assert.Equal(0, t.Count);
        Assert.Equal(0, t.Height);
        Assert.True(t.IsBalanced());
        Assert.Throws<ArgumentOutOfRangeException>(() => t.SelectKth(1));
        Assert.Equal(0, t.TopK(5).Count);
        Assert.Equal(0, t.TopK(0).Count);
        Assert.Equal(0, t.InOrderDescending().Count);
        Assert.False(t.Remove(new GpaKey(3.0, "SV01")));
        Assert.Equal(0, t.CountInRange(0, 4));
        Assert.Equal(0, t.FindRange(0, 4).Count);
        Assert.Equal(0, t.FindExact(0).Count);
    }

    [Fact]
    public void TopK_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrderStatisticAvl().TopK(-1));
    }

    [Fact]
    public void SingleElement()
    {
        var s = TestData.S("SV01", gpa: 2.5);
        var t = Build([s]);
        Assert.Equal(1, t.Count);
        Assert.Equal(1, t.Height);
        Assert.Same(s, t.SelectKth(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.SelectKth(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.SelectKth(2));
        Assert.Equal([s], t.TopK(100));

        Assert.True(t.Remove(GpaKey.From(s)));
        Assert.Equal(0, t.Count);
        AssertInvariants(t);
    }

    [Fact]
    public void TwoElements_RemoveRootAndLeaf()
    {
        var lo = TestData.S("SV01", gpa: 1.0);
        var hi = TestData.S("SV02", gpa: 2.0);
        var t = Build([lo, hi]);
        Assert.Equal(2, t.Height);
        Assert.Same(hi, t.SelectKth(1));
        Assert.Same(lo, t.SelectKth(2));

        Assert.True(t.Remove(GpaKey.From(lo)));   // node gốc
        AssertInvariants(t);
        Assert.Same(hi, t.SelectKth(1));
    }

    [Fact]
    public void Remove_MinAndMax()
    {
        var t = Build(Sample);
        Assert.True(t.Remove(new GpaKey(0.00, "DH09")));   // nhỏ nhất
        Assert.True(t.Remove(new GpaKey(4.00, "DH08")));   // lớn nhất
        Assert.Equal("DH06", t.SelectKth(1).Sid);
        Assert.Equal("DH07", t.SelectKth(t.Count).Sid);
        AssertInvariants(t);
    }

    [Fact]
    public void Remove_NonExisting_KeyMismatch()
    {
        var t = Build(Sample);
        Assert.False(t.Remove(new GpaKey(3.45, "DH99")));   // đúng GPA, sai MSSV
        Assert.False(t.Remove(new GpaKey(3.46, "DH01")));   // đúng MSSV, sai GPA
        Assert.False(t.Remove(new GpaKey(9.0, "DH01")));    // ngoài mọi giá trị
        Assert.Equal(10, t.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public void SelectKth_OutOfRange_Throws(int k)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Build(Sample).SelectKth(k));
    }

    [Fact]
    public void BoundaryGpas_ZeroAndFour()
    {
        var t = Build(Sample);
        Assert.Equal(["DH09"], t.FindExact(0.0).Select(s => s.Sid));
        Assert.Equal(["DH08"], t.FindExact(4.0).Select(s => s.Sid));
        Assert.Equal(10, t.CountInRange(0.0, 4.0));
        Assert.Equal(1, t.CountInRange(4.0, 4.0));
        Assert.Equal(1, t.CountInRange(0.0, 0.0));
        Assert.Equal(10, t.CountInRange(-100, 100));   // ngoài biên vẫn đúng
    }

    [Fact]
    public void Range_LowGreaterThanHigh_IsEmpty()
    {
        var t = Build(Sample);
        Assert.Equal(0, t.CountInRange(3.5, 3.0));
        Assert.Equal(0, t.FindRange(3.5, 3.0).Count);
    }

    [Fact]
    public void Range_BoundsAreRoundedToTwoDecimals()
    {
        var t = Build(Sample);
        // 3.449 và 3.451 đều làm tròn về 3.45 => tìm đúng 2 sinh viên có GPA 3.45.
        Assert.Equal(2, t.CountInRange(3.449, 3.451));
        Assert.Equal(["DH01", "DH04"], t.FindRange(3.449, 3.451).Select(s => s.Sid));
        Assert.Equal(["DH01", "DH04"], t.FindExact(3.4501).Select(s => s.Sid));
    }

    [Fact]
    public void TopK_LargerThanCount_ReturnsAll()
    {
        var t = Build(Sample);
        Assert.Equal(10, t.TopK(1000).Count);
    }

    // ===================== 3. Duplicate (trùng GPA) =====================

    [Fact]
    public void ManyStudentsSameGpa_AllStored_OrderedBySid()
    {
        var same = Enumerable.Range(0, 50).Select(i => TestData.S($"SV{49 - i:D2}", gpa: 3.5)).ToList();
        var t = Build(same);

        Assert.Equal(50, t.Count);
        Assert.Equal(50, t.CountInRange(3.5, 3.5));
        Assert.Equal(Enumerable.Range(0, 50).Select(i => $"SV{i:D2}"), t.FindExact(3.5).Select(s => s.Sid));
        Assert.Equal("SV49", t.SelectKth(1).Sid);    // cùng GPA => MSSV lớn hơn xếp trước (giảm dần)
        Assert.Equal("SV00", t.SelectKth(50).Sid);
        AssertInvariants(t);
    }

    [Fact]
    public void SameGpa_RemoveMiddleOne_OthersRemain()
    {
        var same = Enumerable.Range(0, 9).Select(i => TestData.S($"SV{i}", gpa: 2.0)).ToList();
        var t = Build(same);
        Assert.True(t.Remove(new GpaKey(2.0, "SV4")));
        Assert.Equal(8, t.CountInRange(2.0, 2.0));
        Assert.DoesNotContain("SV4", t.FindExact(2.0).Select(s => s.Sid));
        AssertInvariants(t);
    }

    [Fact]
    public void Insert_SameKeyTwice_Rejected()
    {
        var s = TestData.S("SV01", gpa: 3.0);
        var t = new OrderStatisticAvl();
        Assert.True(t.Insert(s));
        Assert.False(t.Insert(s));                                   // cùng đối tượng
        Assert.False(t.Insert(TestData.S("SV01", "Khác Tên", 3.0))); // khác đối tượng, cùng (GPA, MSSV)
        Assert.Equal(1, t.Count);
    }

    [Fact]
    public void SameSidDifferentGpa_TreatedAsDifferentKeys()
    {
        // Cây không tự loại trùng MSSV – việc đó do StudentHashTable/StudentService đảm nhiệm.
        var t = new OrderStatisticAvl();
        Assert.True(t.Insert(TestData.S("SV01", gpa: 3.0)));
        Assert.True(t.Insert(TestData.S("SV01", gpa: 3.1)));
        Assert.Equal(2, t.Count);
    }

    [Fact]
    public void MixedDuplicateGpas_CountInRangeMatchesLinq()
    {
        var students = TestData.RandomStudents(2_000, seed: 30)
            .Select(s => new Student(s.Sid, s.HoTen, Math.Round(s.Gpa * 2) / 2)).ToList();   // chỉ 9 mức GPA
        var t = Build(students);
        foreach (double g in new[] { 0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0 })
        {
            Assert.Equal(students.Count(s => s.Gpa == g), t.CountInRange(g, g));
            Assert.Equal(students.Count(s => s.Gpa == g), t.FindExact(g).Count);
        }
        AssertInvariants(t);
    }

    // ===================== 4. Invariant & Stress =====================

    [Fact]
    public void SequentialInsert_Ascending_And_Descending_StaysBalanced()
    {
        var asc = Build(Enumerable.Range(0, 1000).Select(i => TestData.S($"SV{i:D4}", gpa: i / 250.0)));
        AssertInvariants(asc);
        var desc = Build(Enumerable.Range(0, 1000).Reverse().Select(i => TestData.S($"SV{i:D4}", gpa: i / 250.0)));
        AssertInvariants(desc);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RandomInsertDelete_InvariantsAndRankSelectMatchSortedList(int seed)
    {
        var rnd = new Random(seed);
        var t = new OrderStatisticAvl();
        var model = new List<Student>();   // giữ tăng dần theo GpaKey
        var cmp = Comparer<Student>.Create((a, b) => GpaKey.From(a).CompareTo(GpaKey.From(b)));
        var pool = TestData.RandomStudents(1_500, seed: 100 + seed);

        for (int op = 0; op < 4_000; op++)
        {
            if (rnd.Next(3) == 0 && model.Count > 0)
            {
                // Xóa: phần lớn xóa phần tử có thật, đôi khi xóa khóa không tồn tại.
                if (rnd.Next(10) == 0)
                    Assert.False(t.Remove(new GpaKey(rnd.Next(0, 401) / 100.0, "KHONG_CO")));
                else
                {
                    var victim = model[rnd.Next(model.Count)];
                    Assert.True(t.Remove(GpaKey.From(victim)));
                    model.Remove(victim);
                }
            }
            else
            {
                var s = pool[rnd.Next(pool.Count)];
                int pos = model.BinarySearch(s, cmp);
                Assert.Equal(pos < 0, t.Insert(s));   // đã có => Insert trả false
                if (pos < 0) model.Insert(~pos, s);
            }

            if (op % 50 == 0) AssertInvariants(t);
        }
        AssertInvariants(t);

        // Select: SelectKth(k) là phần tử lớn thứ k => model[Count - k].
        Assert.Equal(model.Count, t.Count);
        for (int k = 1; k <= model.Count; k++) Assert.Same(model[model.Count - k], t.SelectKth(k));

        // Rank: số phần tử có GPA ≤ g (CountInRange(0, g)) và số trong đoạn [a, b].
        for (int i = 0; i <= 400; i += 7)
        {
            double g = i / 100.0;
            Assert.Equal(model.Count(s => s.Gpa <= g), t.CountInRange(0, g));
            double hi = (i + 50) / 100.0;   // không dùng g + 0.5: 0.42 + 0.5 = 0.9199999... sẽ lệch cận
            Assert.Equal(model.Count(s => s.Gpa >= g && s.Gpa <= hi), t.CountInRange(g, hi));
        }

        Assert.Equal(model.AsEnumerable().Reverse(), t.InOrderDescending());
    }

    [Fact]
    public void Stress_100kStudents_InsertThenDeleteHalf()
    {
        var students = TestData.RandomStudents(100_000, seed: 40);
        var sw = Stopwatch.StartNew();
        var t = Build(students);
        for (int i = 0; i < students.Count; i += 2) Assert.True(t.Remove(GpaKey.From(students[i])));
        sw.Stop();

        var remaining = students.Where((_, i) => i % 2 == 1).ToList();
        AssertInvariants(t);
        Assert.Equal(remaining.Count, t.Count);

        var expectedTop = remaining.OrderByDescending(s => s.Gpa).ThenByDescending(s => s.Sid, StringComparer.Ordinal).Take(20);
        Assert.Equal(expectedTop, t.TopK(20));
        Assert.Equal(remaining.Count(s => s.Gpa >= 3.2 && s.Gpa <= 3.6), t.CountInRange(3.2, 3.6));
        Assert.Equal(remaining.Count(s => s.Gpa == 2.5), t.FindExact(2.5).Count);

        Assert.True(sw.ElapsedMilliseconds < 3000, $"100k insert + 50k delete mất {sw.ElapsedMilliseconds} ms");
    }
}
