
namespace api.Services;

public static class TextChunker
{
    public static List<string> Split(
        string text,
        int chunkSize = 1800,
        int overlap = 250)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<string>();
        }

        if (chunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSize));
        }

        if (overlap < 0 || overlap >= chunkSize)
        {
            throw new ArgumentOutOfRangeException(nameof(overlap));
        }

        var chunks = new List<string>();
        var start = 0;
        var step = chunkSize - overlap;

        while (start < text.Length)
        {
            var length = Math.Min(chunkSize, text.Length - start);

            var chunk = text.Substring(start, length).Trim();

            if (!string.IsNullOrWhiteSpace(chunk))
            {
                chunks.Add(chunk);
            }

            if (start + length >= text.Length)
            {
                break;
            }

            start += step;
        }

        return chunks;
    }
}