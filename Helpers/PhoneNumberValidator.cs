using System.Text.RegularExpressions;

namespace TARS_BACKEND.Helpers;

public static partial class PhoneNumberValidator
{
    public static bool IsVietnamesePhoneNumber(string value)
    {
        return VietnamesePhoneRegex().IsMatch(value);
    }

    [GeneratedRegex(@"^(0|\+84)(3|5|7|8|9)\d{8}$")]
    private static partial Regex VietnamesePhoneRegex();
}
