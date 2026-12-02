using System.Collections;
using LW5.Core.Services;

namespace LW5.Core.Tests.Tests;

/// <summary>Завдання 1. Unit-тести PasswordValidator (структура AAA).</summary>
public class PasswordValidatorTests
{
    private readonly PasswordValidator _validator = new();

    // ---------- [Fact]: конкретні сценарії ----------

    [Fact]
    public void IsStrongPassword_AllRulesSatisfied_ReturnsTrue()
    {
        // Arrange
        const string password = "Clinic#2026";
        // Act
        var result = _validator.IsStrongPassword(password);
        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsStrongPassword_OnlyLowercase_ReturnsFalse()
    {
        var result = _validator.IsStrongPassword("onlylowercase");
        Assert.False(result);
    }

    [Fact]
    public void IsStrongPassword_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => _validator.IsStrongPassword(null!));
        Assert.Equal("password", ex.ParamName);
    }

    [Fact]
    public void HasUpperCase_Null_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.HasUpperCase(null!));
    }

    [Fact]
    public void Constructor_TooSmallMinLength_ThrowsArgumentOutOfRangeException()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordValidator(3));
        Assert.StartsWith("Мінімальна довжина", ex.Message);
    }

    [Fact]
    public void GetStrengthScore_EmptyString_ReturnsZero()
    {
        var score = _validator.GetStrengthScore(string.Empty);
        Assert.Equal(0, score);
    }

    [Fact]
    public void GetStrengthScore_AnyPassword_IsInRangeZeroToFive()
    {
        var score = _validator.GetStrengthScore("abcDEF123");
        Assert.InRange(score, 0, 5);
        Assert.NotInRange(score, 5, 100); // бракує спецсимволу → не 5
    }

    [Fact]
    public void GetStrengthLevel_MediumPassword_NotStrong()
    {
        var level = _validator.GetStrengthLevel("abcDEF123");
        Assert.NotEqual("Strong", level);
        Assert.Equal("Weak", level); // навмисно зламано для перевірки CI
    }

    [Fact]
    public void GetValidationErrors_WeakPassword_ContainsUppercaseMessage()
    {
        var errors = _validator.GetValidationErrors("short1!");
        Assert.NotNull(errors);
        Assert.Contains("Пароль має містити велику літеру.", errors);
        Assert.Contains(errors, e => e.Contains("щонайменше 8"));
    }

    [Fact]
    public void GetValidationErrors_StrongPasswords_ReturnSameEmptyInstance()
    {
        var first = _validator.GetValidationErrors("Strong#Pass1");
        var second = _validator.GetValidationErrors("Another$Pass2");
        Assert.Empty(first);
        Assert.Same(first, second); // кешований порожній список
    }

    [Fact]
    public void GetValidationErrors_WeakPasswords_ReturnDifferentInstances()
    {
        var first = _validator.GetValidationErrors("weak");
        var second = _validator.GetValidationErrors("weak");
        Assert.NotSame(first, second);
        Assert.Equal(first, second);
    }

    [Fact]
    public void GetFirstError_StrongPassword_ReturnsNull()
    {
        Assert.Null(_validator.GetFirstError("Clinic#2026"));
    }

    [Fact]
    public void Mask_Password_MatchesMaskPattern()
    {
        var masked = _validator.Mask("Secret#1");
        Assert.Matches(@"^S\*{7}$", masked);
        Assert.True(PasswordValidator.LooksLikeMasked(masked));
    }

    // ---------- [Theory] + [InlineData] ----------

    [Theory]
    [InlineData("Password", true)]
    [InlineData("password", false)]
    [InlineData("pASSWORD", true)]
    [InlineData("12345!@#", false)]
    [InlineData("", false)]
    public void HasUpperCase_VariousInputs_ReturnsExpected(string password, bool expected)
    {
        var result = _validator.HasUpperCase(password);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("Abcdef1!", 8, true)]   // рівно мінімальна довжина — граничний випадок
    [InlineData("Abcde1!", 8, false)]   // на 1 символ коротше
    [InlineData("Abc1!", 5, true)]      // власна мінімальна довжина
    public void IsStrongPassword_LengthBoundaries(string password, int minLength, bool expected)
    {
        var validator = new PasswordValidator(minLength);
        Assert.Equal(expected, validator.IsStrongPassword(password));
    }

    // ---------- [Theory] + [MemberData] ----------

    public static IEnumerable<object[]> StrengthLevelData => new List<object[]>
    {
        new object[] { "abc", "Weak" },
        new object[] { "abcdefgh", "Weak" },
        new object[] { "Abcdefgh", "Medium" },
        new object[] { "Abcdefg1", "Medium" },
        new object[] { "Abcdef1!", "Strong" }
    };

    [Theory]
    [MemberData(nameof(StrengthLevelData))]
    public void GetStrengthLevel_ReturnsExpectedLevel(string password, string expectedLevel)
    {
        Assert.Equal(expectedLevel, _validator.GetStrengthLevel(password));
    }

    public static IEnumerable<object[]> ScoreData()
    {
        yield return new object[] { "a", 1 };
        yield return new object[] { "aA", 2 };
        yield return new object[] { "aA1", 3 };
        yield return new object[] { "aA1!", 4 };
        yield return new object[] { "aA1!aA1!", 5 };
    }

    [Theory]
    [MemberData(nameof(ScoreData))]
    public void GetStrengthScore_ReturnsNumberOfSatisfiedRules(string password, int expected)
    {
        Assert.Equal(expected, _validator.GetStrengthScore(password));
    }

    // ---------- [Theory] + [ClassData] ----------

    [Theory]
    [ClassData(typeof(WeakPasswordData))]
    public void IsStrongPassword_WeakPasswords_ReturnFalse(string password, string missingRule)
    {
        var errors = _validator.GetValidationErrors(password);
        Assert.False(_validator.IsStrongPassword(password));
        Assert.Contains(errors, e => e.Contains(missingRule));
    }
}

/// <summary>Дані для [ClassData]: слабкі паролі та правило, яке вони порушують.</summary>
public class WeakPasswordData : IEnumerable<object[]>
{
    public IEnumerator<object[]> GetEnumerator()
    {
        yield return new object[] { "abcdef1!", "велику літеру" };
        yield return new object[] { "ABCDEF1!", "малу літеру" };
        yield return new object[] { "Abcdefg!", "цифру" };
        yield return new object[] { "Abcdefg1", "спецсимвол" };
        yield return new object[] { "Ab1!", "щонайменше 8" };
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
