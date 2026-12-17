using System.Globalization;
using System.Text;

namespace Jellyfin.MovieRequests.Services;

internal static class MovieTitleMatcher
{
    public static bool AreEquivalent(string firstTitle, string secondTitle)
    {
        return string.Equals(Normalize(firstTitle), Normalize(secondTitle), StringComparison.Ordinal);
    }

    private static string Normalize(string title)
    {
        var normalized = title.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToUpperInvariant(character));
            }
        }

        return builder.ToString();
    }
}
