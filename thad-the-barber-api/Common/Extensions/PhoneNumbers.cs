namespace ThadTheBarber.Api.Common.Extensions;

public static class PhoneNumbers
{
    /// <summary>
    /// The 10 digits of a US number however it is written (<c>(555) 010-0142</c>, <c>+1 555.010.0142</c>), or null when
    /// there aren't exactly 10 once a leading country code 1 is dropped.
    /// </summary>
    public static string? ToTenDigits(string? phone)
    {
        string digits = new([.. (phone ?? string.Empty).Where(char.IsAsciiDigit)]);
        if (digits.Length == 11 && digits[0] == '1')
        {
            digits = digits[1..];
        }

        return digits.Length == 10 ? digits : null;
    }

    public static string? ToE164(string? phone)
    {
        string? digits = ToTenDigits(phone);
        if (digits is null)
        {
            return null;
        }

        return "+1" + digits;
    }
}
