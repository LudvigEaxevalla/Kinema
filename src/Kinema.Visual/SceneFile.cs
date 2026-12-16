using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Kinema.Visual;

/// <summary>Keeps a graph inside the .cs file it generated, as a comment at the end, so one file holds both and still runs anywhere.</summary>
public static class SceneFile
{
    const string Heading = "// ---- Visual graph for Kinema Studio. Delete these two lines to keep only the code. ----";
    const string Marker = "// kinema-graph ";

    /// <summary>Splits a saved file into its code and graph. <c>Edited</c> is true if the code was changed by hand after the graph made it.</summary>
    public static (string Code, Graph? Graph, bool Edited) Read(string text)
    {
        text = text.Replace("\r\n", "\n");
        int at = text.LastIndexOf(Marker, StringComparison.Ordinal);
        if (at < 0 || at > 0 && text[at - 1] != '\n') return (text, null, false);
        int end = text.IndexOf('\n', at); if (end < 0) end = text.Length;
        var parts = text[(at + Marker.Length)..end].Trim().Split(' ');
        int cut = text.LastIndexOf(Heading, at, StringComparison.Ordinal); if (cut < 0) cut = at;
        var rest = end < text.Length ? text[(end + 1)..] : "";
        var code = text[..cut].TrimEnd('\n') + "\n" + rest;
        try
        {
            if (parts.Length != 2) return (code, null, false);
            using var z = new DeflateStream(new MemoryStream(Convert.FromBase64String(parts[1])), CompressionMode.Decompress);
            var graph = Graph.FromJson(new StreamReader(z, Encoding.UTF8).ReadToEnd());
            return (code, graph, Hash(code) != parts[0]);
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or System.Text.Json.JsonException) { return (code, null, false); }
    }

    /// <summary>The text to save. <paramref name="madeByGraph"/> is the code the graph generated, which shows later whether the code was edited.</summary>
    public static string Write(string code, Graph? graph, string madeByGraph)
    {
        if (graph == null) return code;
        using var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, CompressionLevel.Optimal, true)) z.Write(Encoding.UTF8.GetBytes(graph.ToJson()));
        return code.TrimEnd('\n') + "\n\n" + Heading + "\n" + Marker + Hash(madeByGraph) + " " + Convert.ToBase64String(ms.ToArray()) + "\n";
    }

    static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Replace("\r\n", "\n").Trim())))[..12].ToLowerInvariant();
}
