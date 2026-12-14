// RaiderEdits <output .json>: writes the server's client table edits (RaiderEdits.Json) with LF line ends.
using RaiderAscendancyShared;

if (args.Length != 1) { Console.Error.WriteLine("usage: RaiderEdits <output.json>"); return 2; }
string output = Path.GetFullPath(args[0]);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
string json = RaiderEdits.Json().Replace("\r\n", "\n");
if (File.Exists(output) && File.ReadAllText(output) == json) { Console.WriteLine($"{output}: unchanged"); return 0; }
File.WriteAllText(output, json, new System.Text.UTF8Encoding(false));
Console.WriteLine($"{output}: written");
return 0;
