namespace Fibra.Browser;

/// <summary>Binary data, such as a <see cref="File"/>. The rest is generated.</summary>
public partial class Blob
{
    /// <param name="type">What the content is, such as "image/png".</param>
    public static Blob Create(byte[] content, string type) => new(Js.Runtime.CreateBlob(content, type));
    /// <summary>Creates a Blob from text, encoded as UTF-8.</summary>
    public static Blob Create(string text, string type = "text/plain") => Create(System.Text.Encoding.UTF8.GetBytes(text), type);

    /// <summary>
    /// Reads all of it into memory, so check Size first. Read a large one in pieces: Slice(start, end).Bytes().
    /// Throws when the file was changed or deleted since it was chosen.
    /// </summary>
    public Task<byte[]> Bytes() => Js.Runtime.ReadBytesAsync(Handle);
}
