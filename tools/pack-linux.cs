// Packs a published Linux build: dotnet run tools/pack-linux.cs -- <published folder> <packaging folder> <icon.ico> <out.tar.gz>
// Written in C# because Windows' own tar can't mark files as executable.
using System.Formats.Tar;
using System.IO.Compression;

var (app, extras, ico, target) = (args[0], args[1], args[2], args[3]);
const UnixFileMode read = UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead | UnixFileMode.UserWrite, run = read | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
using var file = File.Create(target);
using var zip = new GZipStream(file, CompressionLevel.SmallestSize);
using var tar = new TarWriter(zip, TarEntryFormat.Pax);

void Add(string name, byte[] data, bool executable) => tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "kinema/" + name) { Mode = executable ? run : read, DataStream = new MemoryStream(data) });
// shell scripts must have Unix line endings, whatever the checkout did
foreach (var f in Directory.GetFiles(extras)) Add(Path.GetFileName(f), System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(f).Replace("\r\n", "\n")), f.EndsWith(".sh"));
Add("kinema.png", LargestPng(File.ReadAllBytes(ico)), false);
foreach (var f in Directory.GetFiles(app, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
{
    var name = Path.GetRelativePath(app, f).Replace('\\', '/');
    if (name.EndsWith(".pdb") || name.EndsWith(".dbg")) continue;
    Add("app/" + name, File.ReadAllBytes(f), name is "Kinema" or "createdump");
}
Console.WriteLine($"Packed {target}");

static byte[] LargestPng(byte[] ico)
{
    byte[] best = [];
    for (int i = 0; i < BitConverter.ToUInt16(ico, 4); i++)
    {
        int size = BitConverter.ToInt32(ico, 6 + i * 16 + 8), at = BitConverter.ToInt32(ico, 6 + i * 16 + 12);
        if (ico[at + 1] == 'P' && size > best.Length) best = ico[at..(at + size)];
    }
    return best.Length > 0 ? best : throw new Exception("The icon has no PNG image in it.");
}
