using System.Diagnostics;

public class MergeSortTests
{
    private static int Asc(int a, int b) => a.CompareTo(b);

    private static int ByGpaDescThenSid(Student a, Student b)
    {
        int c = b.Gpa.CompareTo(a.Gpa);
        return c != 0 ? c : string.CompareOrdinal(a.Sid, b.Sid);
    }

    // ===================== 1. Happy Path =====================

    [Fact]
    public void Sort_Ints_Ascending()
    {
        int[] a = [5, 3, 8, 1, 9, 2, 7];
        MergeSort.Sort(a, Asc);
        Assert.Equal([1, 2, 3, 5, 7, 8, 9], a);
    }

    [Fact]
    public void Sort_Ints_DescendingComparison()
    {
        int[] a = [5, 3, 8, 1, 9, 2, 7];
        MergeSort.Sort(a, (x, y) => y.CompareTo(x));
        Assert.Equal([9, 8, 7, 5, 3, 2, 1], a);
    }

    [Fact]
    public void Sort_Students_ByGpaDescThenSid()
    {
        Student[] a =
        [
            TestData.S("SV03", "Lê Văn C", 2.5),
            TestData.S("SV01", "Trần Văn A", 3.9),
            TestData.S("SV02", "Phạm Văn B", 3.1),
        ];
        MergeSort.Sort(a, ByGpaDescThenSid);
        Assert.Equal(["SV01", "SV02", "SV03"], a.Select(s => s.Sid));
    }

    [Fact]
    public void Sort_Strings_Ordinal()
    {
        string[] a = ["banana", "apple", "cherry", "Apple"];
        MergeSort.Sort(a, string.CompareOrdinal);
        Assert.Equal(["Apple", "apple", "banana", "cherry"], a);
    }

    [Fact]
    public void Sort_VietnameseNames_WithVietnameseCompare()
    {
        string[] a = ["Đức", "Dũng", "Ánh", "An", "Ân", "Bình"];
        MergeSort.Sort(a, VietnameseText.Compare);
        // a < â (chữ cái), "An" < "Ánh" vì n < n+h; d < đ.
        Assert.Equal(["An", "Ánh", "Ân", "Bình", "Dũng", "Đức"], a);
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void Sort_Empty_NoOp()
    {
        int[] a = [];
        MergeSort.Sort(a, Asc);
        Assert.Empty(a);
    }

    [Fact]
    public void Sort_SingleElement_NoComparisonCalled()
    {
        int[] a = [42];
        int calls = 0;
        MergeSort.Sort(a, (x, y) => { calls++; return x.CompareTo(y); });
        Assert.Equal([42], a);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 3)]
    public void Sort_TwoElements(int x, int y)
    {
        int[] a = [x, y];
        MergeSort.Sort(a, Asc);
        Assert.Equal([Math.Min(x, y), Math.Max(x, y)], a);
    }

    [Fact]
    public void Sort_ExtremeIntValues_NoOverflow()
    {
        int[] a = [0, int.MaxValue, -1, int.MinValue, 1];
        MergeSort.Sort(a, Asc);
        Assert.Equal([int.MinValue, -1, 0, 1, int.MaxValue], a);
    }

    [Fact]
    public void Sort_AlreadySorted_UsesOnlyNMinus1Comparisons()
    {
        // Nhánh tối ưu: nếu a[mid-1] <= a[mid] thì bỏ qua bước trộn, mỗi lần trộn chỉ tốn 1 phép so sánh.
        int n = 1024;
        int[] a = Enumerable.Range(0, n).ToArray();
        int calls = 0;
        MergeSort.Sort(a, (x, y) => { calls++; return x.CompareTo(y); });
        Assert.Equal(Enumerable.Range(0, n), a);
        Assert.Equal(n - 1, calls);
    }

    [Fact]
    public void Sort_ReverseSorted()
    {
        int[] a = Enumerable.Range(0, 1000).Reverse().ToArray();
        MergeSort.Sort(a, Asc);
        Assert.Equal(Enumerable.Range(0, 1000), a);
    }

    [Fact]
    public void Sort_MinAtEnd_MaxAtStart()
    {
        int[] a = [100, 5, 6, 7, 8, 1];
        MergeSort.Sort(a, Asc);
        Assert.Equal([1, 5, 6, 7, 8, 100], a);
    }

    [Fact]
    public void Sort_BoundaryGpas()
    {
        Student[] a =
        [
            TestData.S("SV2", gpa: 2.0), TestData.S("SV4", gpa: 4.0),
            TestData.S("SV0", gpa: 0.0), TestData.S("SV3", gpa: 3.99),
        ];
        MergeSort.Sort(a, ByGpaDescThenSid);
        Assert.Equal([4.0, 3.99, 2.0, 0.0], a.Select(s => s.Gpa));
    }

    [Fact]
    public void Sort_EmptyAndWhitespaceStrings_SortFirst()
    {
        string[] a = ["b", "   ", "", "a"];
        MergeSort.Sort(a, string.CompareOrdinal);
        Assert.Equal(["", "   ", "a", "b"], a);
    }

    // ===================== 3. Duplicate (tính ổn định) =====================

    [Fact]
    public void Sort_AllEqual_OrderUnchanged()
    {
        var students = Enumerable.Range(0, 50).Select(i => TestData.S($"SV{i:D2}", gpa: 3.5)).ToArray();
        var original = students.ToArray();
        MergeSort.Sort(students, (a, b) => a.Gpa.CompareTo(b.Gpa));
        for (int i = 0; i < students.Length; i++) Assert.Same(original[i], students[i]);
    }

    [Fact]
    public void Sort_IsStable_StudentsWithSameGpaKeepInputOrder()
    {
        Student[] a =
        [
            TestData.S("C", gpa: 3.0), TestData.S("A", gpa: 2.0), TestData.S("B", gpa: 3.0),
            TestData.S("D", gpa: 2.0), TestData.S("E", gpa: 3.0),
        ];
        MergeSort.Sort(a, (x, y) => x.Gpa.CompareTo(y.Gpa));   // chỉ so GPA
        Assert.Equal(["A", "D", "C", "B", "E"], a.Select(s => s.Sid));
    }

    [Fact]
    public void Sort_SameNameDifferentAccents_DeterministicOrder()
    {
        string[] a = ["Lê Văn An", "LÊ VĂN AN", "Le Van An"];
        MergeSort.Sort(a, VietnameseText.Compare);
        // Chữ cái: e < ê. Cùng chữ cái + thanh => so ordinal: 'Ê' (U+00CA) < 'ê' (U+00EA).
        Assert.Equal(["Le Van An", "LÊ VĂN AN", "Lê Văn An"], a);
    }

    // ===================== 4. Invariant & Stress =====================

    [Fact]
    public void AllSizes_1To128_MatchArraySort()
    {
        var rnd = new Random(3);
        for (int n = 1; n <= 128; n++)
        {
            int[] a = Enumerable.Range(0, n).Select(_ => rnd.Next(-20, 20)).ToArray();
            int[] expected = a.ToArray();
            Array.Sort(expected);
            MergeSort.Sort(a, Asc);
            Assert.Equal(expected, a);
        }
    }

    [Fact]
    public void Stress_100kRandomInts_MatchArraySort_WithinNLogNComparisons()
    {
        var rnd = new Random(4);
        int n = 100_000;
        int[] a = Enumerable.Range(0, n).Select(_ => rnd.Next()).ToArray();
        int[] expected = a.ToArray();
        Array.Sort(expected);

        long calls = 0;
        MergeSort.Sort(a, (x, y) => { calls++; return x.CompareTo(y); });

        Assert.Equal(expected, a);
        long bound = (long)n * (long)Math.Ceiling(Math.Log2(n));
        Assert.True(calls <= bound, $"{calls} phép so sánh > n·⌈log2 n⌉ = {bound}");
    }

    [Fact]
    public void Stress_50kStudents_StableAndMatchesLinq()
    {
        // OrderByDescending của LINQ là sắp xếp ổn định => dùng làm chuẩn so sánh.
        var students = TestData.RandomStudents(50_000, seed: 5).ToArray();
        var expected = students.OrderByDescending(s => s.Gpa).ToArray();

        var sw = Stopwatch.StartNew();
        MergeSort.Sort(students, (x, y) => y.Gpa.CompareTo(x.Gpa));
        sw.Stop();

        for (int i = 0; i < students.Length; i++) Assert.Same(expected[i], students[i]);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Sắp 50k sinh viên mất {sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Stress_20kStudents_ByVietnameseName_IsNonDecreasing()
    {
        var students = TestData.RandomStudents(20_000, seed: 6).ToArray();
        MergeSort.Sort(students, (a, b) => VietnameseText.CompareNames(a.HoTen, b.HoTen));
        for (int i = 1; i < students.Length; i++)
            Assert.True(VietnameseText.CompareNames(students[i - 1].HoTen, students[i].HoTen) <= 0);
    }
}
