using System.Text;

namespace Nutrition.Domain.Services;

public static class PaymentReferenceNormalizer
{
    public static string Normalize(string rawReference)
    {
        if (string.IsNullOrWhiteSpace(rawReference))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(rawReference.Length);
        foreach (var ch in rawReference.Trim())
        {
            if (ch is ' ' or '-' or '_' or '\t')
            {
                continue;
            }
            sb.Append(char.ToUpperInvariant(ch));
        }

        return sb.ToString();
    }
}
