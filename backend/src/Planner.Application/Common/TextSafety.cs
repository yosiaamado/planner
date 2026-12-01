using System.Globalization;
using System.Text;

namespace Planner.Application.Common;

public static class TextSafety
{
    // Invisible characters (zero-width, bidi controls, tag characters) can smuggle instructions into text that is later pasted into an AI prompt.
    public static bool IsHidden(Rune rune) => Rune.GetUnicodeCategory(rune) is
        UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned;

    public static bool ContainsHidden(string? value)
    {
        if (value is null)
        {
            return false;
        }

        foreach (var rune in value.EnumerateRunes())
        {
            if (IsHidden(rune))
            {
                return true;
            }
        }

        return false;
    }
}
