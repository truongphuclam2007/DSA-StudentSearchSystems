using System.Text;

public class VietnameseTextTests
{
    private static string Nfd(string s) => s.Normalize(NormalizationForm.FormD);

    // ===================== 1. Happy Path =====================

    [Theory]
    [InlineData("Nguyễn Văn An", "nguyen van an")]
    [InlineData("Đặng Quốc Huy", "dang quoc huy")]
    [InlineData("ĐỖ GIA KHÁNH", "do gia khanh")]
    [InlineData("Trương Ưng Ơn", "truong ung on")]
    [InlineData("Lý Ngọc Mai", "ly ngoc mai")]
    public void Fold_RemovesDiacritics_Lowercases(string input, string expected)
    {
        Assert.Equal(expected, VietnameseText.Fold(input));
    }

    [Theory]
    [InlineData("Nguyễn Văn An", "nguyễn văn an")]
    [InlineData("ĐẶNG QUỐC HUY", "đặng quốc huy")]
    public void Clean_KeepsDiacritics_Lowercases(string input, string expected)
    {
        Assert.Equal(expected, VietnameseText.Clean(input));
    }

    [Fact]
    public void Compare_VietnameseAlphabetOrder()
    {
        string[] expected = ["a", "ă", "â", "b", "c", "d", "đ", "e", "ê", "g", "h", "i", "k", "l", "m", "n",
                             "o", "ô", "ơ", "p", "q", "r", "s", "t", "u", "ư", "v", "x", "y"];
        var shuffled = expected.Reverse().ToArray();
        MergeSort.Sort(shuffled, VietnameseText.Compare);
        Assert.Equal(expected, shuffled);
    }

    [Fact]
    public void Compare_ToneOrder_NgangHuyenHoiNgaSacNang()
    {
        string[] expected = ["ma", "mà", "mả", "mã", "má", "mạ"];
        var a = expected.Reverse().ToArray();
        MergeSort.Sort(a, VietnameseText.Compare);
        Assert.Equal(expected, a);
    }

    [Fact]
    public void Compare_LettersBeforeTones()
    {
        // Chữ cái quyết định trước, thanh điệu chỉ phân xử khi chữ cái giống hệt.
        Assert.True(VietnameseText.Compare("ám", "an") < 0);    // m < n dù "á" có dấu sắc
        Assert.True(VietnameseText.Compare("Anh", "Ánh") < 0);  // chữ cái bằng nhau => thanh ngang trước
        Assert.True(VietnameseText.Compare("ôn", "ộn") < 0);
        Assert.True(VietnameseText.Compare("ộn", "ơn") < 0);    // ô < ơ bất kể thanh
    }

    [Fact]
    public void CompareNames_GivenNameFirst_ThenFamilyAndMiddle()
    {
        Assert.True(VietnameseText.CompareNames("Trần Văn An", "Nguyễn Văn Bình") < 0);   // An < Bình
        Assert.True(VietnameseText.CompareNames("Lê Văn An", "Nguyễn Văn An") < 0);       // cùng tên => so họ
        Assert.True(VietnameseText.CompareNames("Lê Văn Anh", "Lê Văn Ánh") < 0);         // cùng chữ => thanh
    }

    // ===================== 2. Edge Cases =====================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n ")]
    public void FoldAndClean_EmptyOrWhitespace_ReturnEmpty(string? input)
    {
        Assert.Equal("", VietnameseText.Fold(input));
        Assert.Equal("", VietnameseText.Clean(input));
    }

    [Theory]
    [InlineData("  Nguyễn   Văn  An  ")]
    [InlineData("\tNguyễn\nVăn\r\nAn ")]
    [InlineData("Nguyễn Văn An")]
    public void ExtraWhitespace_TrimmedAndCollapsed(string input)
    {
        Assert.Equal("nguyen van an", VietnameseText.Fold(input));
        Assert.Equal("nguyễn văn an", VietnameseText.Clean(input));
    }

    [Fact]
    public void SingleCharacters()
    {
        Assert.Equal("d", VietnameseText.Fold("Đ"));
        Assert.Equal("d", VietnameseText.Fold("đ"));
        Assert.Equal("a", VietnameseText.Fold("Ặ"));
        Assert.Equal("ặ", VietnameseText.Clean("Ặ"));
    }

    [Theory]
    [InlineData("aàảãáạăằẳẵắặâầẩẫấậ", 'a')]
    [InlineData("AÀẢÃÁẠĂẰẲẴẮẶÂẦẨẪẤẬ", 'a')]
    [InlineData("eèẻẽéẹêềểễếệ", 'e')]
    [InlineData("iìỉĩíị", 'i')]
    [InlineData("oòỏõóọôồổỗốộơờởỡớợ", 'o')]
    [InlineData("uùủũúụưừửữứự", 'u')]
    [InlineData("yỳỷỹýỵ", 'y')]
    public void Fold_AllVowelVariants_CollapseToBaseLetter(string variants, char baseLetter)
    {
        Assert.Equal(new string(baseLetter, variants.Length), VietnameseText.Fold(variants));
    }

    [Fact]
    public void Compare_EqualStrings_IsZero_NullHandled()
    {
        Assert.Equal(0, VietnameseText.Compare("Nguyễn Văn An", "Nguyễn Văn An"));
        Assert.Equal(0, VietnameseText.Compare("", ""));
        Assert.Equal(0, VietnameseText.Compare(null, null));
        Assert.True(VietnameseText.Compare(null, "a") < 0);
        Assert.True(VietnameseText.Compare("", "a") < 0);
        Assert.Equal(0, VietnameseText.CompareNames(null, null));
        Assert.Equal(0, VietnameseText.CompareNames("Lê An", "Lê An"));
    }

    [Fact]
    public void Compare_ShorterPrefixFirst_SpaceAndDigitsBeforeLetters()
    {
        Assert.True(VietnameseText.Compare("an", "anh") < 0);
        Assert.True(VietnameseText.Compare("an b", "anb") < 0);   // khoảng trắng đứng trước chữ cái
        Assert.True(VietnameseText.Compare("a1", "ab") < 0);      // chữ số đứng trước chữ cái
        Assert.True(VietnameseText.Compare("a1", "a2") < 0);
    }

    [Fact]
    public void Compare_UnknownCharactersSortAfterVietnameseLetters()
    {
        Assert.True(VietnameseText.Compare("az", "a-") < 0);
        Assert.True(VietnameseText.Compare("ay", "aж") < 0);
    }

    [Fact]
    public void CompareNames_SingleWordNameBeforeLongerNameWithSameGivenName()
    {
        Assert.True(VietnameseText.CompareNames("An", "Văn An") < 0);
        Assert.True(VietnameseText.CompareNames(null, "") < 0);
    }

    // ===================== 3. Duplicate (dấu / không dấu / hoa thường) =====================

    [Fact]
    public void SameNameDifferentAccentAndCase_FoldEqual_CleanDiffersOnlyByAccent()
    {
        string[] variants = ["Lê Văn An", "LÊ VĂN AN", "lê văn an", "Le Van An", "LE VAN AN", "  lê  văn an "];
        Assert.All(variants, v => Assert.Equal("le van an", VietnameseText.Fold(v)));

        Assert.Equal(VietnameseText.Clean("Lê Văn An"), VietnameseText.Clean("LÊ VĂN AN"));
        Assert.Equal(VietnameseText.Clean("Lê Văn An"), VietnameseText.Clean("  lê  văn an "));
        Assert.NotEqual(VietnameseText.Clean("Lê Văn An"), VietnameseText.Clean("Le Van An"));
    }

    [Fact]
    public void SameNameDifferentCase_CompareIsNonZero_AndDeterministic()
    {
        // Không bao giờ trả 0 cho 2 chuỗi khác nhau => thứ tự ổn định, có thể dùng làm khóa sắp xếp.
        Assert.True(VietnameseText.Compare("An", "an") < 0);   // ordinal: 'A' < 'a'
        Assert.True(VietnameseText.Compare("an", "An") > 0);
        Assert.True(VietnameseText.Compare("Le Van An", "Lê Văn An") < 0);
        Assert.True(VietnameseText.Compare("LÊ VĂN AN", "Lê Văn An") < 0);
    }

    [Fact]
    public void ComposedAndDecomposedUnicode_AreEquivalent()
    {
        string nfc = "Nguyễn Thị Ngọc Ánh";
        string nfd = Nfd(nfc);
        Assert.NotEqual(nfc, nfd);   // đảm bảo thực sự là 2 chuỗi khác nhau ở mức mã
        Assert.Equal(VietnameseText.Fold(nfc), VietnameseText.Fold(nfd));
        Assert.Equal(VietnameseText.Clean(nfc), VietnameseText.Clean(nfd));
        Assert.Equal(nfc.ToLowerInvariant(), VietnameseText.Clean(nfd));   // Clean trả về dạng NFC
    }

    [Fact]
    public void CompareNames_CaseVariantsStayAdjacentWhenSorted()
    {
        string[] names = ["Nguyễn Văn An", "Trần Văn Bình", "NGUYỄN VĂN AN", "Lê Văn Cường", "Phạm An"];
        MergeSort.Sort(names, VietnameseText.CompareNames);
        // Nhóm tên "An" trước; trong nhóm so họ+đệm: "nguyễn văn" < "phạm". Hai biến thể hoa/thường đứng liền nhau,
        // phân xử cuối cùng bằng ordinal trên chuỗi gốc ('G' < 'g').
        Assert.Equal(["NGUYỄN VĂN AN", "Nguyễn Văn An", "Phạm An", "Trần Văn Bình", "Lê Văn Cường"], names);
    }

    [Fact]
    public void MakeKey_CompareKeys_ConsistentWithCompare()
    {
        string[] names = ["Lê Văn An", "Le Van An", "LÊ VĂN AN", "Lê Văn Ân", "Lê Văn Ăn", "Lê Văn Anh"];
        foreach (var a in names)
            foreach (var b in names)
                Assert.Equal(Math.Sign(VietnameseText.Compare(a, b)),
                             Math.Sign(VietnameseText.CompareKeys(VietnameseText.MakeKey(a), VietnameseText.MakeKey(b))));
    }

    // ===================== 4. Invariant & Stress =====================

    [Fact]
    public void Stress_10kRandomNames_NormalizationInvariants()
    {
        var rnd = new Random(60);
        for (int i = 0; i < 10_000; i++)
        {
            string name = TestData.RandomName(rnd);
            if (rnd.Next(2) == 0) name = name.ToUpperInvariant();
            if (rnd.Next(3) == 0) name = "  " + name.Replace(" ", "   ") + "\t";
            if (rnd.Next(2) == 0) name = Nfd(name);

            string fold = VietnameseText.Fold(name);
            string clean = VietnameseText.Clean(name);

            Assert.Equal(fold, VietnameseText.Fold(fold));            // idempotent
            Assert.Equal(clean, VietnameseText.Clean(clean));         // idempotent
            Assert.Equal(fold, VietnameseText.Fold(clean));           // Fold ∘ Clean = Fold
            Assert.Equal(fold, VietnameseText.Fold(Nfd(name)));       // không phụ thuộc NFC/NFD
            Assert.DoesNotContain("  ", fold);
            Assert.Equal(fold.Trim(), fold);
            Assert.All(fold, c => Assert.True(c == ' ' || (c >= 'a' && c <= 'z'), $"Ký tự lạ '{c}' trong \"{fold}\""));
        }
    }

    [Fact]
    public void Stress_10kRandomNames_CompareIsTotalOrder()
    {
        var rnd = new Random(61);
        var names = Enumerable.Range(0, 10_000).Select(_ =>
        {
            string n = TestData.RandomName(rnd);
            return rnd.Next(4) == 0 ? n.ToUpperInvariant() : n;
        }).ToArray();

        // Phản đối xứng trên các cặp ngẫu nhiên.
        for (int i = 0; i < 20_000; i++)
        {
            string a = names[rnd.Next(names.Length)], b = names[rnd.Next(names.Length)];
            Assert.Equal(Math.Sign(VietnameseText.Compare(a, b)), -Math.Sign(VietnameseText.Compare(b, a)));
            Assert.Equal(Math.Sign(VietnameseText.CompareNames(a, b)), -Math.Sign(VietnameseText.CompareNames(b, a)));
            Assert.Equal(a == b, VietnameseText.Compare(a, b) == 0);
        }

        // Thứ tự toàn phần => MergeSort (ổn định) và Array.Sort (không ổn định) phải cho cùng kết quả.
        var m = names.ToArray();
        var s = names.ToArray();
        MergeSort.Sort(m, VietnameseText.Compare);
        Array.Sort(s, VietnameseText.Compare);
        Assert.Equal(s, m);
        for (int i = 1; i < m.Length; i++) Assert.True(VietnameseText.Compare(m[i - 1], m[i]) <= 0);

        // CompareNames chính là so ordinal trên MakeNameKey.
        var byName = names.ToArray();
        MergeSort.Sort(byName, VietnameseText.CompareNames);
        for (int i = 1; i < byName.Length; i++)
            Assert.True(string.CompareOrdinal(VietnameseText.MakeNameKey(byName[i - 1]), VietnameseText.MakeNameKey(byName[i])) <= 0);
    }
}
