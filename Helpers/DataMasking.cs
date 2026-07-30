namespace TARS_BACKEND.Helpers;

public static class DataMasking
{
    public static string MaskName(string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return value;
        }

        return string.Join(' ', parts.Select(MaskNamePart));
    }

    public static string MaskPhone(string value)
    {
        if (value.Length <= 7)
        {
            return "***";
        }

        return string.Concat(value.AsSpan(0, 4), "***", value.AsSpan(value.Length - 3));
    }

    private static string MaskNamePart(string part)
    {
        if (part.Length <= 1)
        {
            return part;
        }

        if (part.Length == 2)
        {
            return $"{part[0]}*";
        }

        return $"{part[0]}***{part[^1]}";
    }
}
