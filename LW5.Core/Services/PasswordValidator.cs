using System.Text.RegularExpressions;

namespace LW5.Core.Services;

/// <summary>
/// Варіант 7. Перевірка складності пароля.
/// Сильний пароль: довжина ≥ MinLength, є велика й мала літери, цифра та спецсимвол.
/// </summary>
public class PasswordValidator
{
    public const int DefaultMinLength = 8;
    private const string SpecialChars = "!@#$%^&*()-_=+[]{};:'\",.<>/?\\|`~";

    private static readonly IReadOnlyList<string> NoErrors = Array.Empty<string>();

    public int MinLength { get; }

    public PasswordValidator(int minLength = DefaultMinLength)
    {
        if (minLength < 4 || minLength > 128)
            throw new ArgumentOutOfRangeException(nameof(minLength), minLength,
                "Мінімальна довжина пароля має бути в діапазоні 4–128.");
        MinLength = minLength;
    }

    /// <summary>Пароль сильний, якщо виконано всі п'ять правил.</summary>
    public bool IsStrongPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return GetStrengthScore(password) == 5;
    }

    public bool HasUpperCase(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return password.Any(char.IsUpper);
    }

    public bool HasLowerCase(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return password.Any(char.IsLower);
    }

    public bool HasDigit(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return password.Any(char.IsDigit);
    }

    public bool HasSpecialCharacter(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return password.Any(c => SpecialChars.Contains(c));
    }

    /// <summary>Кількість виконаних правил: 0–5.</summary>
    public int GetStrengthScore(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var score = 0;
        if (password.Length >= MinLength) score++;
        if (HasUpperCase(password)) score++;
        if (HasLowerCase(password)) score++;
        if (HasDigit(password)) score++;
        if (HasSpecialCharacter(password)) score++;
        return score;
    }

    /// <summary>Weak (0–2), Medium (3–4), Strong (5).</summary>
    public string GetStrengthLevel(string password) => GetStrengthScore(password) switch
    {
        5 => "Strong",
        >= 3 => "Medium",
        _ => "Weak"
    };

    /// <summary>Перелік порушених правил. Для сильного пароля — спільний порожній список.</summary>
    public IReadOnlyList<string> GetValidationErrors(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var errors = new List<string>();
        if (password.Length < MinLength) errors.Add($"Пароль має містити щонайменше {MinLength} символів.");
        if (!HasUpperCase(password)) errors.Add("Пароль має містити велику літеру.");
        if (!HasLowerCase(password)) errors.Add("Пароль має містити малу літеру.");
        if (!HasDigit(password)) errors.Add("Пароль має містити цифру.");
        if (!HasSpecialCharacter(password)) errors.Add("Пароль має містити спецсимвол.");
        return errors.Count == 0 ? NoErrors : errors;
    }

    /// <summary>Перша помилка або null, якщо пароль сильний.</summary>
    public string? GetFirstError(string password) => GetValidationErrors(password).FirstOrDefault();

    /// <summary>Маскування пароля для логів: перший символ + зірочки.</summary>
    public string Mask(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length == 0) return string.Empty;
        return password[0] + new string('*', password.Length - 1);
    }

    public static bool LooksLikeMasked(string value) => Regex.IsMatch(value, @"^.\*+$");
}
