namespace Mh3gSim.Core;

/// <summary>日本版 MH3G HD のキャラクターセーブから読み取った、検索に使える護石。</summary>
public sealed record CemuCharmInventory(List<Charm> Charms, int Skipped)
{
    private const int FileSize = 0x8A24;
    private const int RecordSize = 16;
    private static readonly byte[] HeaderPrefix = Convert.FromHexString("0000000000000000000000040000000000000014");
    // 中間の4バイトはスロットによって異なる識別値。
    private static readonly byte[] HeaderSuffix = Convert.FromHexString("0000000C00008A00000000000000002B");

    public static CemuCharmInventory Read(string path, IReadOnlyList<SkillSystem> systems)
    {
        using var stream = File.OpenRead(path);
        return Read(stream, systems);
    }

    public static CemuCharmInventory Read(Stream stream, IReadOnlyList<SkillSystem> systems)
    {
        if (stream.Length != FileSize)
            throw new InvalidDataException("日本版MH3G HDのキャラクターセーブ（user1～user3）を選んでください。");
        var bytes = new byte[FileSize];
        stream.ReadExactly(bytes);
        if (!bytes.AsSpan(0, 20).SequenceEqual(HeaderPrefix) || !bytes.AsSpan(24, 16).SequenceEqual(HeaderSuffix))
            throw new InvalidDataException("日本版MH3G HDのセーブ形式を認識できませんでした。");

        var skillNames = systems.ToDictionary(s => s.SaveId, s => s.System);
        var charms = new List<Charm>();
        var seen = new HashSet<(int, int, int, int, int)>();
        int skipped = 0;
        ReadEquipment(0x1150, 1000); // 装備BOX
        ReadEquipment(0x7A58, 7);    // 現在装備中の武器・防具・護石
        return new(charms, skipped);

        void ReadEquipment(int start, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var row = bytes.AsSpan(start + i * RecordSize, RecordSize);
                if (row[0] != 6) continue;
                int slots = row[1], p1 = (sbyte)row[5], p2 = (sbyte)row[7];
                int id1 = p1 == 0 ? 0 : row[4], id2 = p2 == 0 ? 0 : row[6];
                string? skill1 = p1 == 0 ? "" : skillNames.GetValueOrDefault(id1);
                string? skill2 = p2 == 0 ? "" : skillNames.GetValueOrDefault(id2);
                if (slots > 3 || skill1 == null || skill2 == null || (id1 != 0 && id1 == id2)
                    || (p1 == 0 && p2 == 0 && slots == 0))
                {
                    skipped++;
                    continue;
                }
                var key = id1 <= id2 ? (id1, p1, id2, p2, slots) : (id2, p2, id1, p1, slots);
                if (seen.Add(key))
                    charms.Add(new Charm { Skill1 = skill1, Points1 = p1, Skill2 = skill2, Points2 = p2, Slots = slots });
            }
        }
    }
}
