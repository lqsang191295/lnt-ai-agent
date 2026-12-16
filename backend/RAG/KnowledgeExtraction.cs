using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

static class KnowledgeExtraction
{
    public const int FileLimit = 8 * 1024 * 1024;
    private const int ChunkSize = 900;
    private const int Overlap = 120;
    private const int MaxChunks = 420;

    public static bool Supported(string name) => Path.GetExtension(name).ToLowerInvariant() is ".pdf" or ".docx" or ".txt" or ".md";

    public static List<(string Location, string Text)> Read(IndexJob job)
    {
        try
        {
            var sections = Path.GetExtension(job.FileName).ToLowerInvariant() switch
            {
                ".pdf" => PdfPages(job.Content),
                ".docx" => WordSections(job.Content),
                _ => TextSections(ReadText(job.Content)),
            };
            var result = new List<(string, string)>();
            foreach (var (location, raw) in sections)
            {
                var text = Regex.Replace(raw.Replace("\0", ""), @"\s+", " ").Trim().Normalize();
                for (var start = 0; start < text.Length;)
                {
                    var end = Math.Min(text.Length, start + ChunkSize);
                    if (end < text.Length)
                    {
                        var boundary = text.LastIndexOf(' ', end, 200);
                        if (boundary > start) end = boundary;
                    }
                    result.Add((location, text[start..end].Trim()));
                    if (result.Count > MaxChunks)
                        throw new WorkflowException(422, "Tài liệu quá dài cho một lượt xử lý. Hãy tách thành các tệp nhỏ hơn.");
                    if (end == text.Length) break;
                    var next = text.IndexOf(' ', end - Overlap);
                    start = next >= 0 && next < end ? next + 1 : end;
                }
            }
            return result.Count > 0 ? result
                : throw new WorkflowException(422, "Tài liệu không có văn bản đọc được. PDF scan cần OCR trước khi tải lên.");
        }
        catch (Exception exception) when (exception is not WorkflowException and not OutOfMemoryException)
        {
            throw new WorkflowException(422, "Không đọc được tài liệu. Hãy kiểm tra định dạng, mật khẩu hoặc mã hóa tệp.");
        }
    }

    private static IEnumerable<(string, string)> PdfPages(byte[] content)
    {
        using var pdf = PdfDocument.Open(content);
        if (pdf.NumberOfPages > 200)
            throw new WorkflowException(422, "PDF vượt quá 200 trang. Hãy tách thành các tệp nhỏ hơn.");
        foreach (var page in pdf.GetPages())
            yield return ($"Trang {page.Number}", ContentOrderTextExtractor.GetText(page, true));
    }

    private static IEnumerable<(string, string)> WordSections(byte[] content)
    {
        using var archive = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
        var entry = archive.GetEntry("word/document.xml") ?? throw new InvalidDataException();
        if (entry.Length > 6_000_000) throw new InvalidDataException();
        using var xml = XmlReader.Create(entry.Open(), new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 6_000_000, CloseInput = true,
        });
        var word = XDocument.Load(xml);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var rows = word.Descendants(w + "p").Select(paragraph =>
            string.Concat(paragraph.Descendants(w + "t").Select(node => node.Value)));
        return TextSections(string.Join("\n", rows));
    }

    private static string ReadText(byte[] content)
    {
        using var input = new StreamReader(new MemoryStream(content), new UTF8Encoding(false, true),
            detectEncodingFromByteOrderMarks: true);
        return input.ReadToEnd();
    }

    private static IEnumerable<(string, string)> TextSections(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var content = new StringBuilder();
        var start = 1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (content.Length == 0) start = i + 1;
            if (!string.IsNullOrWhiteSpace(lines[i])) content.AppendLine(lines[i]);
            if (content.Length < 700 && i != lines.Length - 1) continue;
            if (content.Length == 0) continue;
            yield return ($"Đoạn {start}–{i + 1}", content.ToString());
            content.Clear();
        }
    }
}
