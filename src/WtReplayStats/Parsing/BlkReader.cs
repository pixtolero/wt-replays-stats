using System.IO;
using System.Text;

namespace WtReplayStats.Parsing;

public enum BlkKind { String, Int, Float, Bool, Long, Unsupported }

public readonly struct BlkValue
{
    public BlkKind Kind { get; }
    private readonly string _str;
    private readonly long _int;
    private readonly double _float;
    private readonly bool _bool;

    public BlkValue(BlkKind kind, string str = "", long i = 0, double f = 0, bool b = false)
    {
        Kind = kind; _str = str; _int = i; _float = f; _bool = b;
    }

    public string AsString => Kind == BlkKind.String ? _str : "";
    public long AsLong => Kind switch
    {
        BlkKind.Int or BlkKind.Long => _int,
        BlkKind.Float => (long)_float,
        BlkKind.Bool => _bool ? 1 : 0,
        _ => 0,
    };
    public double AsDouble => Kind switch
    {
        BlkKind.Int or BlkKind.Long => _int,
        BlkKind.Float => _float,
        BlkKind.Bool => _bool ? 1 : 0,
        _ => 0,
    };
    public bool AsBool => Kind == BlkKind.Bool ? _bool : AsLong != 0;
}

public sealed class BlkField
{
    public required string Name { get; init; }
    public required BlkValue Value { get; init; }
}

public sealed class BlkBlock
{
    public string Name { get; set; } = "root";
    public List<BlkField> Fields { get; } = new();
    public List<BlkBlock> Children { get; } = new();

    public BlkValue? Field(string name)
    {
        foreach (var f in Fields)
            if (f.Name == name)
                return f.Value;
        return null;
    }

    public string? String(string name)
    {
        var v = Field(name);
        if (v is null || v.Value.Kind == BlkKind.Unsupported) return null;
        return v.Value.AsString;
    }

    public long? Long(string name)
    {
        var v = Field(name);
        if (v is null || v.Value.Kind == BlkKind.Unsupported) return null;
        return v.Value.AsLong;
    }

    public double? Double(string name)
    {
        var v = Field(name);
        if (v is null || v.Value.Kind == BlkKind.Unsupported) return null;
        return v.Value.AsDouble;
    }

    public bool? Bool(string name)
    {
        var v = Field(name);
        if (v is null) return null;
        if (v.Value.Kind == BlkKind.Bool) return v.Value.AsBool;
        if (v.Value.Kind == BlkKind.Int) return v.Value.AsLong != 0;
        return null;
    }

    public BlkBlock? Child(string name)
    {
        foreach (var c in Children)
            if (c.Name == name)
                return c;
        return null;
    }

    public IEnumerable<BlkBlock> ChildrenNamed(string name) =>
        Children.Where(c => c.Name == name);

    public BlkBlock? FindDescendant(string name)
    {
        foreach (var c in Children)
        {
            if (c.Name == name) return c;
            var found = c.FindDescendant(name);
            if (found is not null) return found;
        }
        return null;
    }
}

/// <summary>
/// Lecteur pour les fichiers BLK binaires au format "FAT" (carte de noms intégrée),
/// tel qu'utilisé dans les replays War Thunder (blocs m_set et résultats).
/// </summary>
public static class BlkReader
{
    private const int MaxFileSize = 64 * 1024 * 1024;
    private const int MaxNames = 100_000;
    private const int MaxBlocks = 1_000_000;
    private const int MaxParams = 2_000_000;
    private const int MaxDepth = 256;

    public static BlkBlock ParseFat(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length > MaxFileSize)
            throw new InvalidDataException("Fichier BLK trop volumineux");
        if (data.Length == 0)
            throw new InvalidDataException("BLK vide");
        byte type = data[0];
        if (type != 0x01)
            throw new InvalidDataException($"Type de BLK non pris en charge : 0x{type:X2} (seul FAT=0x01 est géré)");

        int p = 1;
        ulong namesCount = Uleb(data, ref p);
        ulong namesDataSize = Uleb(data, ref p);
        if (namesCount > MaxNames || namesDataSize > int.MaxValue
            || p > data.Length || namesDataSize > (ulong)(data.Length - p))
            throw new InvalidDataException("Section de noms hors bornes ou trop volumineuse");
        var namesBlob = data.AsSpan(p, (int)namesDataSize).ToArray();
        p += (int)namesDataSize;

        var names = new List<string>();
        int start = 0;
        for (int i = 0; i < namesBlob.Length; i++)
        {
            if (namesBlob[i] == 0)
            {
                names.Add(Encoding.UTF8.GetString(namesBlob, start, i - start));
                start = i + 1;
            }
        }
        if (start < namesBlob.Length)
            names.Add(Encoding.UTF8.GetString(namesBlob, start, namesBlob.Length - start));

        ulong blocksCount = Uleb(data, ref p);
        ulong paramsCount = Uleb(data, ref p);
        ulong paramsDataSize = Uleb(data, ref p);
        if (blocksCount == 0 || blocksCount > MaxBlocks || paramsCount > MaxParams
            || paramsDataSize > int.MaxValue || p > data.Length
            || paramsDataSize > (ulong)(data.Length - p))
            throw new InvalidDataException("Comptages BLK invalides ou section de données hors bornes");
        byte[] paramsData = data.AsSpan(p, (int)paramsDataSize).ToArray();
        p += (int)paramsDataSize;

        int paramsInfoSize = checked((int)paramsCount * 8);
        if (p > data.Length || paramsInfoSize > data.Length - p)
            throw new InvalidDataException("Section d'infos de paramètres hors bornes");
        byte[] paramsInfo = data.AsSpan(p, paramsInfoSize).ToArray();
        p += paramsInfoSize;

        byte[] blockInfo = data.AsSpan(p).ToArray();

        string NameOf(ulong id) => id < (ulong)names.Count ? names[(int)id] : $"?{id}";

        // Les identifiants de blocs sont en base 1 (0 = racine), contrairement à ceux des paramètres.
        string BlockNameOf(ulong id) => id == 0
            ? "root"
            : (id - 1 < (ulong)names.Count ? names[(int)(id - 1)] : $"?{id - 1}");

        BlkField GetParam(int index)
        {
            if (index < 0 || index >= (int)paramsCount)
                throw new InvalidDataException("Index de paramètre hors bornes");
            int o = checked(index * 8);
            ulong nameId = paramsInfo[o] | ((ulong)paramsInfo[o + 1] << 8) | ((ulong)paramsInfo[o + 2] << 16);
            byte typeId = paramsInfo[o + 3];
            uint raw = (uint)(paramsInfo[o + 4] | (paramsInfo[o + 5] << 8) | (paramsInfo[o + 6] << 16) | (paramsInfo[o + 7] << 24));
            string name = NameOf(nameId);

            BlkValue value;
            switch (typeId)
            {
                case 0x01:
                {
                    uint off = raw;
                    if ((off & 0x80000000) != 0)
                    {
                        uint idx = off & 0x7FFFFFFF;
                        string s = idx < (uint)names.Count ? names[(int)idx] : "";
                        value = new BlkValue(BlkKind.String, s);
                        break;
                    }
                    if (off > (uint)paramsData.Length)
                        throw new InvalidDataException("Offset de chaîne hors bornes");
                    int stringOffset = (int)off;
                    int end = Array.IndexOf(paramsData, (byte)0, stringOffset);
                    if (end < 0) end = paramsData.Length;
                    string str = Encoding.UTF8.GetString(paramsData, stringOffset, end - stringOffset);
                    value = new BlkValue(BlkKind.String, str);
                    break;
                }
                case 0x02:
                    value = new BlkValue(BlkKind.Int, i: unchecked((int)raw));
                    break;
                case 0x03:
                {
                    float f = BitConverter.Int32BitsToSingle(unchecked((int)raw));
                    value = new BlkValue(BlkKind.Float, f: f);
                    break;
                }
                case 0x09:
                    value = new BlkValue(BlkKind.Bool, b: paramsInfo[o + 4] != 0);
                    break;
                default:
                    value = new BlkValue(BlkKind.Unsupported);
                    break;
            }

            return new BlkField { Name = name, Value = value };
        }

        var blocks = new List<(string Name, int FieldCount, int ChildCount, int FirstChild)>();
        int bp = 0;
        for (ulong i = 0; i < blocksCount; i++)
        {
            ulong nameId = Uleb(blockInfo, ref bp);
            ulong fieldCount = Uleb(blockInfo, ref bp);
            ulong childCount = Uleb(blockInfo, ref bp);
            if (fieldCount > int.MaxValue || childCount > int.MaxValue)
                throw new InvalidDataException("Comptage de champs ou d'enfants invalide");
            int firstChild = 0;
            if (childCount > 0)
            {
                ulong childStart = Uleb(blockInfo, ref bp);
                if (childStart > int.MaxValue)
                    throw new InvalidDataException("Index de bloc enfant invalide");
                firstChild = (int)childStart;
            }
            blocks.Add((BlockNameOf(nameId), (int)fieldCount, (int)childCount, firstChild));
        }

        var fieldStarts = new int[blocks.Count];
        int totalFields = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            fieldStarts[i] = totalFields;
            if (blocks[i].FieldCount > (int)paramsCount - totalFields)
                throw new InvalidDataException("Nombre de paramètres incohérent");
            totalFields += blocks[i].FieldCount;
            if (blocks[i].ChildCount > 0
                && (blocks[i].FirstChild < 0 || blocks[i].FirstChild > blocks.Count - blocks[i].ChildCount))
                throw new InvalidDataException("Plage de blocs enfants hors bornes");
        }
        if (totalFields != (int)paramsCount)
            throw new InvalidDataException("Nombre de paramètres incohérent");

        var visited = new bool[blocks.Count];
        BlkBlock Build(int index, int depth)
        {
            if (index < 0 || index >= blocks.Count)
                throw new InvalidDataException("Index de bloc hors bornes");
            if (depth > MaxDepth)
                throw new InvalidDataException("Profondeur maximale BLK dépassée");
            if (visited[index])
                throw new InvalidDataException("Cycle ou référence multiple dans les blocs BLK");
            visited[index] = true;

            var (name, fieldCount, childCount, firstChild) = blocks[index];
            var block = new BlkBlock { Name = name };
            int fieldStart = fieldStarts[index];
            for (int i = 0; i < fieldCount; i++)
                block.Fields.Add(GetParam(fieldStart + i));
            for (int i = 0; i < childCount; i++)
                block.Children.Add(Build(firstChild + i, depth + 1));
            return block;
        }

        return Build(0, 0);
    }

    private static ulong Uleb(byte[] data, ref int p)
    {
        ulong result = 0;
        for (int i = 0; i < 10; i++)
        {
            if (p >= data.Length)
                throw new InvalidDataException("ULEB128 tronqué");
            byte b = data[p++];
            if (i == 9 && (b & 0xFE) != 0)
                throw new InvalidDataException("ULEB128 dépasse 64 bits");
            result |= (ulong)(b & 0x7F) << (i * 7);
            if ((b & 0x80) == 0)
                return result;
        }
        throw new InvalidDataException("ULEB128 trop long");
    }
}
