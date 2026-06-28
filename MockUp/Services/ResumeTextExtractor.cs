using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace MockUp.Services;

/// <summary>
/// Pulls plain text out of an uploaded resume or cover letter so the AI prompt can use it.
/// Supports PDF, DOCX, and TXT. Returns empty string for unsupported or unreadable files
/// rather than throwing, since AI generation can still proceed without the resume text.
/// </summary>
public sealed class ResumeTextExtractor
{
    public string Extract(string fileName, byte[] data)
    {
        if (data is null || data.Length == 0)
        {
            return string.Empty;
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        try
        {
            return extension switch
            {
                ".pdf" => ExtractPdf(data),
                ".docx" => ExtractDocx(data),
                ".txt" => Encoding.UTF8.GetString(data),
                _ => string.Empty
            };
        }
        catch
        {
            // Fail open: a malformed file shouldn't crash the prep generation.
            return string.Empty;
        }
    }

    private static string ExtractPdf(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var document = PdfDocument.Open(stream);

        var sb = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            sb.AppendLine(page.Text);
        }
        return sb.ToString();
    }

    private static string ExtractDocx(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var document = WordprocessingDocument.Open(stream, false);

        var body = document.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var paragraph in body.Descendants<Paragraph>())
        {
            var text = paragraph.InnerText;
            if (!string.IsNullOrWhiteSpace(text))
            {
                sb.AppendLine(text);
            }
        }
        return sb.ToString();
    }
}
