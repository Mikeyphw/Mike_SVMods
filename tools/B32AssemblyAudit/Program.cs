using System.Text.Json;
using B32AssemblyAudit;

if (args.Length != 1)
    throw new ArgumentException("Usage: B32AssemblyAudit <compiled assembly>");
Console.WriteLine(JsonSerializer.Serialize(AssemblyInventory.Read(args[0])));
