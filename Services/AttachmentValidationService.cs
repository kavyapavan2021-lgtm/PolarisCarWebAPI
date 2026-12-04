using System.Security.Cryptography;
using Car.Api.Domain;

namespace Car.Api.Services;

public sealed class AttachmentValidationService
{
    public const long MaxFileSizeBytes = 25L * 1024 * 1024;
    public const long MaxMultipartRequestBytes = MaxFileSizeBytes + (1L * 1024 * 1024);
    public const int MaxFilesPerCar = 20;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".heic", ".pdf", ".docx", ".xlsx", ".pptx", ".txt", ".csv"
    };

    public void Validate(CarCase car, string fileName, byte[] content)
    {
        if (car.Attachments.Count(attachment => !attachment.IsDeleted) >= MaxFilesPerCar)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment limit exceeded", "A CAR can contain at most 20 active attachments.");
        }

        if (content.LongLength > MaxFileSizeBytes)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment too large", "Upload attachment file should not be more than 25 MB.");
        }

        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment type blocked", "Only JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT and CSV files are allowed.");
        }

        if (!MatchesSignature(extension, content))
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment signature mismatch", "The uploaded file content does not match its extension.");
        }
    }

    public string ComputeSha256(byte[] content)
    {
        return Convert.ToHexString(SHA256.HashData(content));
    }

    private static bool MatchesSignature(string extension, byte[] content)
    {
        if (content.Length == 0)
        {
            return false;
        }

        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => HasPrefix(content, 0xFF, 0xD8, 0xFF),
            ".png" => HasPrefix(content, 0x89, 0x50, 0x4E, 0x47),
            ".pdf" => HasAsciiPrefix(content, "%PDF"),
            ".docx" or ".xlsx" or ".pptx" => HasPrefix(content, 0x50, 0x4B, 0x03, 0x04),
            ".txt" or ".csv" => content.All(b => b is 9 or 10 or 13 || (b >= 32 && b <= 126)),
            ".heic" => content.Length > 12 && System.Text.Encoding.ASCII.GetString(content, 4, 8).Contains("ftyp", StringComparison.Ordinal),
            _ => false
        };
    }

    private static bool HasPrefix(byte[] content, params byte[] prefix)
    {
        if (content.Length < prefix.Length)
        {
            return false;
        }

        for (var i = 0; i < prefix.Length; i++)
        {
            if (content[i] != prefix[i])
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasAsciiPrefix(byte[] content, string prefix)
    {
        return content.Length >= prefix.Length && System.Text.Encoding.ASCII.GetString(content, 0, prefix.Length) == prefix;
    }
}
