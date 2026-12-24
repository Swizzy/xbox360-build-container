using System.Security.Cryptography;

namespace Xbox360Build.Sharing;

/// <summary>The SHA-256 of a content as it is, and without carriage returns.</summary>
/// <remarks>Git can change the line ends of a text file, which would hide a copied one.</remarks>
/// <param name="WithoutReturns">The same as <paramref name="Exact"/> if there are no carriage returns.</param>
internal sealed record ContentHashes(string Exact, string WithoutReturns)
{
    private const int BufferSize = 1 << 16;
    private const byte CarriageReturn = (byte)'\r';

    /// <summary>Reads the stream to its end. Gives null if it is empty.</summary>
    public static ContentHashes? Of(Stream content)
    {
        using var exact = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var withoutReturns = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        var kept = new byte[BufferSize];
        var isEmpty = true;
        int count;

        while ((count = content.Read(buffer)) > 0)
        {
            isEmpty = false;
            exact.AppendData(buffer, 0, count);

            var keptCount = 0;
            foreach (var value in buffer.AsSpan(0, count))
            {
                if (value != CarriageReturn)
                {
                    kept[keptCount++] = value;
                }
            }

            withoutReturns.AppendData(kept, 0, keptCount);
        }

        if (isEmpty)
        {
            return null;
        }

        var exactHash = Convert.ToHexString(exact.GetHashAndReset());
        var hashWithoutReturns = Convert.ToHexString(withoutReturns.GetHashAndReset());

        return new ContentHashes(exactHash, hashWithoutReturns);
    }

    public static ContentHashes? OfFile(string file)
    {
        using var stream = File.OpenRead(file);
        return Of(stream);
    }
}
