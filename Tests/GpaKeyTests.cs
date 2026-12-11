public class GpaKeyTests
{
    private static int Sign(int x) => Math.Sign(x);

    // ===================== 1. Happy Path =====================

    [Fact]
    public void Constructor_And_From_CopyFields()
    {
        var k = new GpaKey(3.5, "SV01");
        Assert.Equal(3.5, k.Gpa);
        Assert.Equal("SV01", k.Sid);

        var s = TestData.S("SV02", gpa: 2.75);
        var f = GpaKey.From(s);
        Assert.Equal(2.75, f.Gpa);
        Assert.Equal("SV02", f.Sid);
    }

    [Fact]
    public void CompareTo_GpaIsPrimaryKey()
    {
        Assert.True(new GpaKey(2.0, "Z").CompareTo(new GpaKey(3.0, "A")) < 0);
        Assert.True(new GpaKey(3.0, "A").CompareTo(new GpaKey(2.0, "Z")) > 0);
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void CompareTo_SameGpaSameSid_IsZero()
    {
        Assert.Equal(0, new GpaKey(3.0, "SV01").CompareTo(new GpaKey(3.0, "SV01")));
    }

    [Fact]
    public void BoundaryGpas_ZeroAndFour()
    {
        var zero = new GpaKey(0.0, "SV");
        var four = new GpaKey(4.0, "SV");
        Assert.True(zero.CompareTo(four) < 0);
        Assert.Equal(0, zero.CompareTo(GpaKey.From(TestData.S("SV", gpa: 0.0))));
        Assert.Equal(0, four.CompareTo(GpaKey.From(TestData.S("SV", gpa: 4.0))));
    }

    [Fact]
    public void NegativeZero_EqualsPositiveZero()
    {
        Assert.Equal(0, new GpaKey(-0.0, "SV").CompareTo(new GpaKey(0.0, "SV")));
    }

    [Fact]
    public void EmptySid_SortsBeforeOthers_DefaultKeyNullSidSortsFirst()
    {
        Assert.True(new GpaKey(3.0, "").CompareTo(new GpaKey(3.0, " ")) < 0);
        Assert.True(new GpaKey(3.0, " ").CompareTo(new GpaKey(3.0, "A")) < 0);
        Assert.True(default(GpaKey).CompareTo(new GpaKey(0.0, "")) < 0);   // Sid null < ""
    }

    [Fact]
    public void VeryCloseGpas_AreDistinct()
    {
        Assert.True(new GpaKey(3.45, "B").CompareTo(new GpaKey(3.46, "A")) < 0);
    }

    // ===================== 3. Duplicate =====================

    [Fact]
    public void SameGpa_TieBreakBySidOrdinal()
    {
        Assert.True(new GpaKey(3.5, "SV01").CompareTo(new GpaKey(3.5, "SV02")) < 0);
        Assert.True(new GpaKey(3.5, "SV10").CompareTo(new GpaKey(3.5, "SV2")) < 0);   // ordinal: '1' < '2'
        Assert.True(new GpaKey(3.5, "SV01").CompareTo(new GpaKey(3.5, "sv01")) < 0);  // hoa < thường
    }

    [Fact]
    public void ManyStudentsSameGpa_SortedBySid()
    {
        var keys = new[] { "SV05", "SV03", "SV01", "SV04", "SV02" }.Select(id => new GpaKey(3.0, id)).ToArray();
        MergeSort.Sort(keys, (a, b) => a.CompareTo(b));
        Assert.Equal(["SV01", "SV02", "SV03", "SV04", "SV05"], keys.Select(k => k.Sid));
    }

    // ===================== 4. Invariant =====================

    [Fact]
    public void CompareTo_IsAntisymmetricAndTransitive_OnRandomKeys()
    {
        var rnd = new Random(20);
        var keys = Enumerable.Range(0, 300)
            .Select(_ => new GpaKey(rnd.Next(0, 11) / 10.0, $"SV{rnd.Next(0, 30):D2}")).ToArray();

        foreach (var a in keys)
            foreach (var b in keys)
                Assert.Equal(Sign(a.CompareTo(b)), -Sign(b.CompareTo(a)));

        var sorted = keys.ToArray();
        MergeSort.Sort(sorted, (a, b) => a.CompareTo(b));
        for (int i = 1; i < sorted.Length; i++) Assert.True(sorted[i - 1].CompareTo(sorted[i]) <= 0);
        // Thứ tự khớp với LINQ (GPA tăng rồi Sid ordinal).
        var linq = keys.OrderBy(k => k.Gpa).ThenBy(k => k.Sid, StringComparer.Ordinal).ToArray();
        Assert.Equal(linq.Select(k => (k.Gpa, k.Sid)), sorted.Select(k => (k.Gpa, k.Sid)));
    }
}
