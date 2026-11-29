using System.IO;
using System.Resources;
// args: out.resources name1 file1 name2 file2 ...
using var w = new ResourceWriter(args[0]);
for (int i = 1; i + 1 < args.Length; i += 2)
    w.AddResource(args[i], new MemoryStream(File.ReadAllBytes(args[i + 1])), closeAfterWrite: true);
w.Generate();
