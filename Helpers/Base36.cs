namespace TARS_BACKEND.Helpers;

public static class Base36
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string Encode(long value)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Base36 only supports non-negative values.");
        }

        if (value == 0)
        {
            return "0";
        }

        var chars = new Stack<char>();
        while (value > 0)
        {
            chars.Push(Alphabet[(int)(value % 36)]);
            value /= 36;
        }

        return new string(chars.ToArray());
    }

    public static string EncodePadded(long value, int length)
    {
        return Encode(value).PadLeft(length, '0');
    }
}
