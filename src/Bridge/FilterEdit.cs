using System.Globalization;

namespace Gfn;

public sealed record FilterEdit(int Index, bool Enabled, decimal? Min, decimal? Max)
{
    static bool Read(string? input, out decimal? bound)
    {
        bound = null;
        if (string.IsNullOrWhiteSpace(input)) return true;
        var text = input.Trim().Replace(',', '.');
        if (text.Length > 20 || !decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value)) return false;
        bound = value;
        return true;
    }

    public static bool TryCreate(Mod mod, bool enabled, string? low, string? high, out FilterEdit edit, out string? error)
    {
        edit = new(mod.Index, enabled, null, null);
        error = null;
        if (!mod.Editable) return true;
        if (!Read(low, out var min) || !Read(high, out var max))
            error = "Enter a number or leave the field blank.";
        else if (min > max)
            error = "Min cannot be greater than Max.";
        else
        {
            // The roll bounds describe this item, not the desired trade range.
            edit = new(mod.Index, enabled, min, max);
        }
        return error == null;
    }
}
