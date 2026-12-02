using LW5.Core.Services;

namespace LW5.Core.Tests.Tests;

/// <summary>Завдання 3. Тести PhoneValidator, написані до коду (TDD).</summary>
public class PhoneValidatorTests
{
    private readonly PhoneValidator _validator = new();

    // ---------- Цикл 1: базовий формат +380XXXXXXXXX ----------

    [Fact]
    public void IsValidPhoneNumber_CanonicalFormat_ReturnsTrue()
    {
        Assert.True(_validator.IsValidPhoneNumber("+380671234567"));
    }

    [Theory]
    [InlineData("+38067123456")]     // 8 цифр після коду
    [InlineData("+3806712345678")]   // 10 цифр
    [InlineData("+48671234567")]     // не Україна
    [InlineData("+380ABCDEFGHI")]
    public void IsValidPhoneNumber_WrongFormat_ReturnsFalse(string phone)
    {
        Assert.False(_validator.IsValidPhoneNumber(phone));
    }

    [Fact]
    public void IsValidPhoneNumber_Null_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.IsValidPhoneNumber(null!));
    }

    // ---------- Цикл 2: локальні формати, роздільники, порожній рядок ----------

    [Theory]
    [InlineData("0671234567")]
    [InlineData("380671234567")]
    [InlineData("+38 (067) 123-45-67")]
    [InlineData("  067 123 45 67  ")]
    public void IsValidPhoneNumber_LocalAndFormattedNumbers_ReturnsTrue(string phone)
    {
        Assert.True(_validator.IsValidPhoneNumber(phone));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("67123")]
    public void IsValidPhoneNumber_EmptyOrTooShort_ReturnsFalse(string phone)
    {
        Assert.False(_validator.IsValidPhoneNumber(phone));
    }

    // ---------- Цикл 3: нормалізація + FormatException ----------

    [Theory]
    [InlineData("0671234567", "+380671234567")]
    [InlineData("+38 (050) 765-43-21", "+380507654321")]
    [InlineData("380931112233", "+380931112233")]
    public void NormalizePhoneNumber_ValidInput_ReturnsCanonicalFormat(string input, string expected)
    {
        Assert.Equal(expected, _validator.NormalizePhoneNumber(input));
    }

    [Fact]
    public void NormalizePhoneNumber_InvalidInput_ThrowsFormatException()
    {
        var ex = Assert.Throws<FormatException>(() => _validator.NormalizePhoneNumber("12345"));
        Assert.Contains("+380XXXXXXXXX", ex.Message);
    }

    // ---------- Цикл 4: визначення оператора ----------

    [Theory]
    [InlineData("+380671234567", "Kyivstar")]
    [InlineData("050 765 43 21", "Vodafone")]
    [InlineData("0931112233", "lifecell")]
    [InlineData("+380441234567", "Unknown")]
    public void GetOperator_KnownAndUnknownCodes_ReturnsOperatorName(string phone, string expected)
    {
        Assert.Equal(expected, _validator.GetOperator(phone));
    }

    [Fact]
    public void GetOperator_InvalidNumber_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => _validator.GetOperator("not a phone"));
    }
}
