using Mh3gSim.Core;

internal static class CemuCharmTest
{
    public static int Run(GameData data, string? realSave)
    {
        // 装備BOXの端、装備中だけの護石、負のポイント、重複、装飾品・マイセットの混入を検査する。
        var bytes = new byte[0x8A24];
        Convert.FromHexString("0000000000000000000000040000000000000014EAA72B100000000C00008A00000000000000002B").CopyTo(bytes, 0);
        byte[] attack = [6, 2, 0, 4, 11, 6, 2, 251, 0, 5, 0, 0, 0, 0, 0, 0];
        byte[] guard = [6, 0, 0, 1, 37, 10, 0, 0];
        attack.CopyTo(bytes, 0x1150);
        attack.CopyTo(bytes, 0x1150 + 999 * 16);
        guard.CopyTo(bytes, 0x7A58 + 6 * 16);
        guard.CopyTo(bytes, 0x1150 + 1000 * 16);
        bytes[0x1150 + 1000 * 16 + 4] = 51;
        attack.CopyTo(bytes, 0x1160);
        bytes[0x1160 + 4] = 254; // 未知の系統
        var inventory = CemuCharmInventory.Read(new MemoryStream(bytes), data.SkillSystems);
        if (!CheckDiscovery(data, bytes)) return 1;
        if (inventory.Skipped != 1 || inventory.Charms.Count != 2
            || !inventory.Charms[0].SameContent(new() { Skill1 = "攻撃", Points1 = 6, Skill2 = "毒", Points2 = -5, Slots = 2 })
            || !inventory.Charms[1].SameContent(new() { Skill1 = "自動防御", Points1 = 10 })) return 1;

        var searcher = new SkillSearcher(data);
        var condition = new SearchCondition { Charms = inventory.Charms, Requirements = [new("自動防御", 10, "オートガード")],
            FixedArmors = data.Armors.Where(a => a.Name.StartsWith("レザー") && a.Rarity == 1).ToDictionary(a => a.Part) };
        var results = searcher.Search(condition, null, CancellationToken.None).Results;
        if (results.Count == 0 || results.Any(r => r.Charm != inventory.Charms[1])
            || searcher.Search(condition.WithCharms([inventory.Charms[0]]), null, CancellationToken.None).Results.Count != 0) return 1;
        Array.Clear(bytes, 40, bytes.Length - 40);
        if (CemuCharmInventory.Read(new MemoryStream(bytes), data.SkillSystems).Charms.Count != 0) return 1;
        bytes[39] = 0;
        foreach (var invalid in new[] { bytes, bytes[..64] })
        {
            try { CemuCharmInventory.Read(new MemoryStream(invalid), data.SkillSystems); return 1; }
            catch (InvalidDataException) { }
        }
        if (realSave != null)
        {
            var owned = CemuCharmInventory.Read(realSave, data.SkillSystems);
            var found = searcher.Search(condition with { Charms = owned.Charms, Requirements = [new("高速収集", 10, "高速収集")] },
                null, CancellationToken.None).Results;
            if (owned.Charms.Count > 0 && (found.Count == 0 || found.Any(r => !owned.Charms.Contains(r.Charm)))) return 1;
            Console.WriteLine($"所持護石 {owned.Charms.Count} 種類、判別不能 {owned.Skipped} 件、検索結果 {found.Count} 件");
        }
        Console.WriteLine("cemu-test: OK");
        return 0;
    }

    private static bool CheckDiscovery(GameData data, byte[] save)
    {
        var root = Directory.CreateTempSubdirectory("mh3g-discovery-");
        try
        {
            string AccountFolder(string mlc, string account) =>
                Directory.CreateDirectory(Path.Combine(mlc, "usr", "save", "00050000", "10104d00", "user", account)).FullName;
            var regular = Path.Combine(root.FullName, "Cemu");
            var portable = Directory.CreateDirectory(Path.Combine(root.FullName, "bundle", "portable")).FullName;
            var account = AccountFolder(Path.Combine(regular, "mlc01"), "80000001");
            var first = Path.Combine(account, "user1");
            File.WriteAllBytes(first, save);
            File.WriteAllBytes(Path.Combine(account, "user2"), new byte[save.Length]); // 同じサイズの別形式
            File.WriteAllBytes(Path.Combine(account, "user4"), save);
            File.WriteAllBytes(Path.Combine(AccountFolder(Path.Combine(regular, "mlc01"), "common"), "user3"), save);
            File.WriteAllText(Path.Combine(regular, "settings.xml"), "<broken");
            if (CemuSaveDiscovery.Find([regular], null, data.SkillSystems).Single().FilePath != first) return false;

            var custom = Path.Combine(root.FullName, "custom-mlc");
            var second = Path.Combine(AccountFolder(custom, "80000002"), "user3");
            File.WriteAllBytes(second, save);
            File.WriteAllBytes(Path.Combine(AccountFolder(Path.Combine(portable, "mlc01"), "80000001"), "user1"), save);
            foreach (var configured in new[] { Path.GetRelativePath(portable, custom), custom })
            {
                new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement("content",
                    new System.Xml.Linq.XElement("mlc_path", configured))).Save(Path.Combine(portable, "settings.xml"));
                var found = CemuSaveDiscovery.Find([regular, Path.GetDirectoryName(portable)!, portable], first, data.SkillSystems);
                if (!found.Select(s => s.FilePath).ToHashSet().SetEquals([first, second]) || found.Count != 2) return false;
            }
            var remembered = CemuSaveDiscovery.Find([], second, data.SkillSystems);
            return remembered.Count == 1 && remembered[0].FilePath == second &&
                CemuSaveDiscovery.Find([], Path.Combine(account, "missing"), data.SkillSystems).Count == 0;
        }
        finally { root.Delete(recursive: true); }
    }
}
