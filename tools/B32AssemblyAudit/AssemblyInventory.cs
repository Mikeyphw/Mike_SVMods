using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

namespace B32AssemblyAudit;

// Inspect managed PE metadata without loading the game assembly or executing its code.
internal sealed record AssemblyInventory(string Name, string Sha256, string[] Types, string[] Methods,
    Dictionary<string, string> Resources, Dictionary<string, string> EmbeddedText)
{
    public static AssemblyInventory Read(string path)
    {
        using var file = File.OpenRead(path);
        using var sha = SHA256.Create();
        var digest = Convert.ToHexString(sha.ComputeHash(file)).ToLowerInvariant();
        file.Position = 0;
        using var pe = new PEReader(file);
        var md = pe.GetMetadataReader();
        var name = md.GetString(md.GetAssemblyDefinition().Name);
        var types = new List<string>();
        var methods = new List<string>();
        var resources = new Dictionary<string, string>(StringComparer.Ordinal);
        var text = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var handle in md.TypeDefinitions)
        {
            var type = md.GetTypeDefinition(handle);
            var fullName = md.GetString(type.Namespace) + "." + md.GetString(type.Name);
            types.Add(fullName);
            foreach (var methodHandle in type.GetMethods())
            {
                var method = md.GetMethodDefinition(methodHandle);
                var methodName = md.GetString(method.Name);
                methods.Add(fullName + "::" + methodName);
                if (!fullName.EndsWith(".Generated.EmbeddedTextFiles", StringComparison.Ordinal) ||
                    methodName != ".cctor") continue;
                var strings = StringOperands(pe.GetMethodBody(method.RelativeVirtualAddress).GetILReader(), md);
                if (strings.Count % 2 != 0)
                    throw new InvalidDataException("Unexpected generated text initializer");
                for (int i = 0; i < strings.Count; i += 2)
                    text.Add(strings[i], Hash(Encoding.UTF8.GetBytes(strings[i + 1])));
            }
        }

        foreach (var handle in md.ManifestResources)
        {
            var resource = md.GetManifestResource(handle);
            // External linked resources cannot prove the bytes are inside the DLL.
            if (!resource.Implementation.IsNil) continue;
            var directory = pe.PEHeaders.CorHeader!.ResourcesDirectory;
            int offset = checked((int)resource.Offset);
            if (offset < 0 || offset > directory.Size - sizeof(int))
                throw new InvalidDataException("Invalid resource offset");
            var reader = pe.GetSectionData(directory.RelativeVirtualAddress).GetReader(offset, directory.Size - offset);
            int length = reader.ReadInt32();
            if (length < 0 || length > reader.RemainingBytes)
                throw new InvalidDataException("Invalid resource length");
            resources.Add(md.GetString(resource.Name), Hash(reader.ReadBytes(length)));
        }
        return new(name, digest, types.ToArray(), methods.ToArray(), resources, text);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static readonly Dictionary<ushort, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(OpCode))
        .Select(f => (OpCode)f.GetValue(null)!)
        .GroupBy(op => unchecked((ushort)op.Value))
        .ToDictionary(g => g.Key, g => g.First());

    private static List<string> StringOperands(BlobReader il, MetadataReader md)
    {
        var strings = new List<string>();
        while (il.RemainingBytes > 0)
        {
            ushort code = il.ReadByte();
            if (code == 0xfe) code = (ushort)(0xfe00 | il.ReadByte());
            var op = Codes[code];
            if (op.OperandType == OperandType.InlineString)
            {
                int token = il.ReadInt32();
                if ((token & unchecked((int)0xff000000)) != 0x70000000)
                    throw new InvalidDataException("Expected user string token");
                strings.Add(md.GetUserString(MetadataTokens.UserStringHandle(token & 0x00ffffff)));
                continue;
            }
            int size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI or OperandType.InlineBrTarget or OperandType.InlineField or
                    OperandType.InlineMethod or OperandType.InlineSig or OperandType.InlineTok or
                    OperandType.InlineType or OperandType.ShortInlineR => 4,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => checked(il.ReadInt32() * 4),
                _ => throw new InvalidDataException("Unsupported IL operand: " + op.OperandType)
            };
            if (size < 0 || size > il.RemainingBytes) throw new InvalidDataException("Truncated IL");
            il.Offset += size;
        }
        return strings;
    }
}
