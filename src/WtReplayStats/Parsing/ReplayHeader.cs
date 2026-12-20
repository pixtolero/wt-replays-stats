using System.IO;
using System.Text;

namespace WtReplayStats.Parsing;

public sealed class ReplayHeader
{
    public const int HeaderLength = 1224;

    public uint Version { get; set; }
    public string Level { get; set; } = "";
    public string LevelSettings { get; set; } = "";
    public string BattleType { get; set; } = "";
    public string Environment { get; set; } = "";
    public string Visibility { get; set; } = "";
    public uint RezOffset { get; set; }
    public byte DifficultyRaw { get; set; }
    public uint SessionType { get; set; }
    public ulong SessionId { get; set; }
    public uint SettingsSize { get; set; }
    public string LocName { get; set; } = "";
    public uint StartTime { get; set; }
    public uint TimeLimitMin { get; set; }
    public uint ScoreLimit { get; set; }
    public string BattleClass { get; set; } = "";
    public string BattleKillStreak { get; set; } = "";

    /// <summary>Mode de jeu : arcade, realistic ou hardcore (octet de difficulté, 4 bits bas).</summary>
    public string Difficulty => (DifficultyRaw & 0x0F) switch
    {
        0 => "arcade",
        5 => "realistic",
        10 => "hardcore",
        var n => $"inconnu({n})",
    };

    public static ReplayHeader Parse(byte[] data)
    {
        if (data.Length < HeaderLength)
            throw new InvalidDataException("Fichier trop court pour un replay .wrpl");
        if (data[0] != 0xE5 || data[1] != 0xAC || data[2] != 0x00 || data[3] != 0x10)
            throw new InvalidDataException("Signature WRPL invalide");

        var h = new ReplayHeader
        {
            Version = BitConverter.ToUInt32(data, 4),
            Level = CString(data, 8, 128),
            LevelSettings = CString(data, 136, 260),
            BattleType = CString(data, 396, 128),
            Environment = CString(data, 524, 128),
            Visibility = CString(data, 652, 32),
            RezOffset = BitConverter.ToUInt32(data, 684),
            DifficultyRaw = data[688],
            // 0x2D8 : type de session (0x20 = bataille aléatoire). L'offset 724 (0x2D4) vaut 0
            // dans tous les replays, et 732 (0x2DC) démarre l'identifiant de session sur 8 octets.
            SessionType = BitConverter.ToUInt32(data, 728),
            SessionId = BitConverter.ToUInt64(data, 732),
            SettingsSize = BitConverter.ToUInt32(data, 748),
            LocName = CString(data, 780, 128),
            StartTime = BitConverter.ToUInt32(data, 908),
            TimeLimitMin = BitConverter.ToUInt32(data, 912),
            ScoreLimit = BitConverter.ToUInt32(data, 916),
            BattleClass = CString(data, 968, 128),
            BattleKillStreak = CString(data, 1096, 128),
        };
        return h;
    }

    internal static string CString(byte[] data, int offset, int maxLen)
    {
        int end = offset;
        int limit = Math.Min(offset + maxLen, data.Length);
        while (end < limit && data[end] != 0)
            end++;
        return Encoding.ASCII.GetString(data, offset, end - offset);
    }
}
