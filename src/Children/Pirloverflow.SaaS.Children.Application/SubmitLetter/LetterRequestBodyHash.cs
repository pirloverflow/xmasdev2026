using System.Security.Cryptography;
using System.Text.Json;

namespace Pirloverflow.SaaS.Children.Application.SubmitLetter;

public static class LetterRequestBodyHash
{
    public static string Compute(string childName, string childEmail, string text)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new RequestBody(childName, childEmail, text));
        return Convert.ToHexString(SHA256.HashData(payload));
    }

    private sealed record RequestBody(string ChildName, string ChildEmail, string Text);
}
