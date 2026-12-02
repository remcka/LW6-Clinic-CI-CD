using System.Text.RegularExpressions;

namespace LW5.Core.Services;

/// <summary>
/// Сервіс №12 (варіант 7 + 5), розроблений за TDD. Перевірка та нормалізація
/// українських мобільних номерів: +380XXXXXXXXX, 380XXXXXXXXX, 0XXXXXXXXX (допускаються пробіли, дефіси, дужки).
/// </summary>
public class PhoneValidator
{
    private static readonly Regex Separators = new(@"[\s\-\(\)]", RegexOptions.Compiled);
    private static readonly Regex CanonicalFormat = new(@"^\+380\d{9}$", RegexOptions.Compiled);

    private static readonly IReadOnlyDictionary<string, string> Operators = new Dictionary<string, string>
    {
        ["67"] = "Kyivstar", ["68"] = "Kyivstar", ["96"] = "Kyivstar", ["97"] = "Kyivstar", ["98"] = "Kyivstar",
        ["50"] = "Vodafone", ["66"] = "Vodafone", ["95"] = "Vodafone", ["99"] = "Vodafone",
        ["63"] = "lifecell", ["73"] = "lifecell", ["93"] = "lifecell"
    };

    /// <summary>Чи є рядок коректним номером (у будь-якому з підтримуваних форматів).</summary>
    public bool IsValidPhoneNumber(string phone)
    {
        ArgumentNullException.ThrowIfNull(phone);
        return TryNormalize(phone, out _);
    }

    /// <summary>Приводить номер до канонічного вигляду +380XXXXXXXXX або кидає FormatException.</summary>
    public string NormalizePhoneNumber(string phone)
    {
        ArgumentNullException.ThrowIfNull(phone);
        return TryNormalize(phone, out var normalized)
            ? normalized
            : throw new FormatException($"Номер '{phone}' не відповідає формату +380XXXXXXXXX.");
    }

    /// <summary>Мобільний оператор за кодом (Kyivstar / Vodafone / lifecell / Unknown).</summary>
    public string GetOperator(string phone)
    {
        var code = NormalizePhoneNumber(phone).Substring(4, 2);
        return Operators.TryGetValue(code, out var name) ? name : "Unknown";
    }

    private static bool TryNormalize(string phone, out string normalized)
    {
        var digits = Separators.Replace(phone.Trim(), string.Empty);
        normalized = digits switch
        {
            _ when digits.StartsWith("+380") => digits,
            _ when digits.StartsWith("380") => "+" + digits,
            _ when digits.StartsWith("0") && digits.Length == 10 => "+38" + digits,
            _ => digits
        };
        return CanonicalFormat.IsMatch(normalized);
    }
}
