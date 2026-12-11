using System.Globalization;

public class StudentTests
{
    // ===================== 1. Happy Path =====================

    [Fact]
    public void Constructor_StoresNormalizedValues()
    {
        var s = new Student("SV01", "Nguyễn Văn An", 3.5);
        Assert.Equal("SV01", s.Sid);
        Assert.Equal("Nguyễn Văn An", s.HoTen);
        Assert.Equal(3.5, s.Gpa);
    }

    [Fact]
    public void ToString_Format()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal("SV01 | Lê An | 3.50", new Student("SV01", "Lê An", 3.5).ToString());
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    // ===================== 2. Edge Cases =====================

    [Fact]
    public void Validate_TrimsSid_AndCollapsesNameWhitespace()
    {
        var s = new Student("  SV01 ", "   Nguyễn \t  Văn\n An   ", 3.0);
        Assert.Equal("SV01", s.Sid);
        Assert.Equal("Nguyễn Văn An", s.HoTen);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(4.0)]
    public void Gpa_BoundariesAccepted(double gpa)
    {
        Assert.Equal(gpa, new Student("SV", "An", gpa).Gpa);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(4.01)]
    [InlineData(10.0)]    // thang 10 không được chấp nhận: hệ thống dùng thang 4
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Gpa_OutOfRange_Throws(double gpa)
    {
        var ex = Assert.Throws<ArgumentException>(() => new Student("SV", "An", gpa));
        Assert.Equal("gpa", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    [InlineData(null)]
    public void EmptySid_Throws(string? sid)
    {
        var ex = Assert.Throws<ArgumentException>(() => new Student(sid!, "An", 3.0));
        Assert.Equal("sid", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyName_Throws(string? name)
    {
        var ex = Assert.Throws<ArgumentException>(() => new Student("SV01", name!, 3.0));
        Assert.Equal("hoTen", ex.ParamName);
    }

    [Theory]
    [InlineData(3.456, 3.46)]
    [InlineData(3.454, 3.45)]
    [InlineData(0.125, 0.13)]   // 0.125 biểu diễn chính xác ở nhị phân => làm tròn ra xa 0
    [InlineData(3.999, 4.0)]
    [InlineData(0.001, 0.0)]
    public void Gpa_RoundedToTwoDecimals(double input, double expected)
    {
        Assert.Equal(expected, Student.RoundGpa(input));
        Assert.Equal(expected, new Student("SV", "An", input).Gpa);
    }
}
