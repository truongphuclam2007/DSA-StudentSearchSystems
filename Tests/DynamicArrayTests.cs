using System.Diagnostics;

// DynamicArray<T> chỉ hỗ trợ Add / đọc theo chỉ số / ToArray / From / duyệt (không có Update, Remove).
public class DynamicArrayTests
{
    // ===================== 1. Happy Path =====================

    [Fact]
    public void Add_ThenIndexer_ReturnsItemsInInsertionOrder()
    {
        var a = new DynamicArray<int>();
        a.Add(10); a.Add(20); a.Add(30);

        Assert.Equal(3, a.Count);
        Assert.Equal(10, a[0]);
        Assert.Equal(20, a[1]);
        Assert.Equal(30, a[2]);
    }

    [Fact]
    public void Enumerate_YieldsItemsInOrder()
    {
        var a = new DynamicArray<string>();
        foreach (var s in new[] { "a", "b", "c", "d", "e" }) a.Add(s);

        Assert.Equal(["a", "b", "c", "d", "e"], a);
    }

    [Fact]
    public void ToArray_ReturnsIndependentCopyOfExactLength()
    {
        var a = new DynamicArray<int>(16);
        a.Add(1); a.Add(2);

        int[] copy = a.ToArray();
        Assert.Equal([1, 2], copy);   // đúng Count, không lộ phần trống của mảng nội bộ

        copy[0] = 99;
        Assert.Equal(1, a[0]);        // sửa bản sao không ảnh hưởng mảng gốc
    }

    [Fact]
    public void From_CopiesSourceArray()
    {
        var source = new[] { TestData.S("SV01"), TestData.S("SV02"), TestData.S("SV03") };
        var a = DynamicArray<Student>.From(source);

        source[0] = TestData.S("SV99");   // sửa mảng nguồn sau khi tạo

        Assert.Equal(3, a.Count);
        Assert.Equal("SV01", a[0].Sid);
        Assert.Equal("SV03", a[2].Sid);
    }

    [Fact]
    public void From_ThenAdd_GrowsBeyondSourceLength()
    {
        var a = DynamicArray<int>.From([1, 2, 3]);
        a.Add(4);
        Assert.Equal([1, 2, 3, 4], a.ToArray());
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void Empty_HasZeroCount_EmptyArray_EmptyEnumeration()
    {
        var a = new DynamicArray<int>();
        Assert.Equal(0, a.Count);
        Assert.Empty(a.ToArray());
        Assert.Empty(a);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-1000)]
    [InlineData(int.MinValue)]
    public void Indexer_OnEmpty_Throws(int index)
    {
        var a = new DynamicArray<int>();
        Assert.Throws<ArgumentOutOfRangeException>(() => a[index]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_NonPositiveCapacity_StillWorks(int capacity)
    {
        var a = new DynamicArray<int>(capacity);
        for (int i = 0; i < 5; i++) a.Add(i);
        Assert.Equal([0, 1, 2, 3, 4], a.ToArray());
    }

    [Fact]
    public void SingleElement_FirstEqualsLast_OutOfRangeThrows()
    {
        var a = new DynamicArray<string>();
        a.Add("only");

        Assert.Equal(1, a.Count);
        Assert.Equal("only", a[0]);
        Assert.Equal("only", a[a.Count - 1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => a[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => a[-1]);
    }

    [Fact]
    public void TwoElements_FirstAndLast()
    {
        var a = new DynamicArray<int>(1);   // buộc resize ngay ở phần tử thứ 2
        a.Add(7); a.Add(8);

        Assert.Equal(2, a.Count);
        Assert.Equal(7, a[0]);
        Assert.Equal(8, a[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => a[2]);
    }

    [Fact]
    public void IndexBeyondCount_ButInsideCapacity_Throws()
    {
        var a = new DynamicArray<int>(100);
        a.Add(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => a[50]);   // ô có trong mảng nội bộ nhưng chưa dùng
    }

    [Fact]
    public void From_EmptyArray_ThenAdd()
    {
        var a = DynamicArray<int>.From([]);
        Assert.Equal(0, a.Count);
        a.Add(42);
        Assert.Equal([42], a.ToArray());
    }

    [Fact]
    public void NullAndEmptyStrings_AreStoredAsIs()
    {
        var a = new DynamicArray<string?>();
        a.Add(null); a.Add(""); a.Add("   ");

        Assert.Null(a[0]);
        Assert.Equal("", a[1]);
        Assert.Equal("   ", a[2]);
    }

    // ===================== 3. Duplicate =====================

    [Fact]
    public void DuplicateValues_AreAllKept()
    {
        var a = new DynamicArray<int>();
        for (int i = 0; i < 10; i++) a.Add(5);

        Assert.Equal(10, a.Count);
        Assert.All(a, x => Assert.Equal(5, x));
    }

    [Fact]
    public void SameReferenceAddedTwice_AppearsTwice()
    {
        var s = TestData.S("SV01");
        var a = new DynamicArray<Student>();
        a.Add(s); a.Add(s);

        Assert.Equal(2, a.Count);
        Assert.Same(a[0], a[1]);
    }

    [Fact]
    public void StudentsWithSameGpaAndName_KeepInsertionOrder()
    {
        var a = new DynamicArray<Student>();
        for (int i = 0; i < 5; i++) a.Add(TestData.S($"SV0{i}", "Lê Văn An", 3.5));

        Assert.Equal(["SV00", "SV01", "SV02", "SV03", "SV04"], a.Select(s => s.Sid));
    }

    // ===================== 4. Invariant & Stress =====================

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(16)]
    public void ResizeBoundaries_NoItemLostAtCapacityAndCapacityPlusOne(int capacity)
    {
        // Thêm đúng tới các mốc capacity, capacity+1, 2*capacity, 2*capacity+1 ... và kiểm tra lại toàn bộ.
        var a = new DynamicArray<int>(capacity);
        int total = capacity * 8 + 1;
        for (int i = 0; i < total; i++)
        {
            a.Add(i);
            Assert.Equal(i + 1, a.Count);
            Assert.Equal(i, a[i]);
        }
        for (int i = 0; i < total; i++) Assert.Equal(i, a[i]);
    }

    [Fact]
    public void Stress_100kInts_MatchesList()
    {
        var rnd = new Random(1);
        var a = new DynamicArray<int>(1);
        var expected = new List<int>();
        for (int i = 0; i < 100_000; i++)
        {
            int v = rnd.Next();
            a.Add(v);
            expected.Add(v);
        }

        Assert.Equal(expected.Count, a.Count);
        Assert.Equal(expected, a.ToArray());
        Assert.Equal(expected, a);   // qua enumerator
    }

    [Fact]
    public void Stress_20kRandomStudents_CorrectAndFast()
    {
        var students = TestData.RandomStudents(20_000, seed: 2);

        var sw = Stopwatch.StartNew();
        var a = new DynamicArray<Student>(1);
        foreach (var s in students) a.Add(s);
        sw.Stop();

        Assert.Equal(students.Count, a.Count);
        for (int i = 0; i < students.Count; i++) Assert.Same(students[i], a[i]);
        Assert.True(sw.ElapsedMilliseconds < 1000, $"Add 20k phần tử mất {sw.ElapsedMilliseconds} ms (resize phải là O(1) khấu hao).");
    }
}
