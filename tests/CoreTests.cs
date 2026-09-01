using System;
using System.IO;
using System.Linq;
using System.Text;
using YuyeCardImporter;

internal static class CoreTests
{
    private static int Main(string[] args)
    {
        string sample = args.Length > 0 ? args[0] : @"E:\box\butter\rk\预备队";
        try
        {
            if (Directory.Exists(sample)) TestRealSamplePlan(sample);
            else Console.WriteLine("REAL_SAMPLE_PLAN_SKIPPED sample directory not available");
            TestTransactionalImport();
            Console.WriteLine("ALL_TESTS_PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("TEST_FAILED: " + ex);
            return 1;
        }
    }

    private static void TestRealSamplePlan(string sample)
    {
        ScanResult scan = SourceScanner.Scan(sample, null);
        Assert(scan.Items.Any(i => i.RelativePath.EndsWith(@"oddete\KK_398038.png") &&
            i.Kind == ImportFileKind.CharacterCard), "oddete 根目录角色卡未识别");
        Assert(scan.Items.Any(i => i.RelativePath.Contains(@"oddete\2026.07Odette\mods\") &&
            i.Kind == ImportFileKind.Zipmod), "oddete 嵌套 mods 未识别");
        Assert(scan.Items.Any(i => i.RelativePath.EndsWith(@"oddete\2026.07Odette\l.png") &&
            i.Kind == ImportFileKind.OtherTexture), "oddete 嵌套贴图未识别");

        string fakeRoot = Path.Combine(Path.GetTempPath(), "YuyePlanTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fakeRoot);
        try
        {
            ImportPlan plan = ImportPlanBuilder.Build(scan, new[] { "oddete" }, fakeRoot, "测试分类", false);
            Assert(plan.Mappings.Count(m => m.Item.Kind == ImportFileKind.CharacterCard) == 3,
                "oddete 应识别到 3 张角色卡");
            Assert(plan.Mappings.Count(m => m.Item.Kind == ImportFileKind.Zipmod) == 2,
                "oddete 应识别到 2 个 zipmod");
            Assert(plan.Mappings.Any(m => m.DestinationRelativePath.EndsWith(
                @"mods\测试分类\oddete\2026.07Odette\mods\[Lor]Yuanshen_Odette.zipmod")),
                "嵌套 mod 目标路径错误");
        }
        finally { Directory.Delete(fakeRoot, true); }
        Console.WriteLine("REAL_SAMPLE_PLAN_OK items=" + scan.Items.Count);
    }

    private static void TestTransactionalImport()
    {
        string root = Path.Combine(Path.GetTempPath(), "YuyeImportTest-" + Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "source");
        string game = Path.Combine(root, "game");
        Directory.CreateDirectory(Path.Combine(source, "角色A", "任意层", "female"));
        Directory.CreateDirectory(Path.Combine(source, "角色A", "另一层", "mods"));
        Directory.CreateDirectory(Path.Combine(game, "UserData"));
        Directory.CreateDirectory(Path.Combine(game, "BepInEx"));
        File.WriteAllBytes(Path.Combine(game, "KoikatsuSunshine.exe"), new byte[] { 0 });

        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        string card = Path.Combine(source, "角色A", "任意层", "female", "卡.png");
        File.WriteAllBytes(card, png.Concat(Encoding.ASCII.GetBytes("KoiKatuCharaSun")).ToArray());
        Directory.CreateDirectory(Path.Combine(source, "角色A", "另一张同名卡"));
        File.WriteAllBytes(Path.Combine(source, "角色A", "另一张同名卡", "卡.png"),
            png.Concat(Encoding.ASCII.GetBytes("KoiKatuCharaSun")).ToArray());
        File.WriteAllBytes(Path.Combine(source, "角色A", "另一层", "mods", "衣服.zipmod"), new byte[] { 1, 2, 3 });
        File.WriteAllBytes(Path.Combine(source, "角色A", "eye_L.png"), png);
        File.WriteAllBytes(Path.Combine(source, "角色A", "Face Overlays.png"), png);

        try
        {
            ScanResult scan = SourceScanner.Scan(source, null);
            ImportPlan plan = ImportPlanBuilder.Build(scan, new[] { "角色A" }, game, "新分类", false);
            ImportResult result = Importer.Execute(plan, null, null);
            Assert(!result.Cancelled && result.CopiedFiles == 5, "事务导入文件数错误");
            Assert(File.Exists(Path.Combine(game, "UserData", "chara", "female", "新分类",
                "卡.png")), "角色卡未平铺落位");
            Assert(File.Exists(Path.Combine(game, "UserData", "chara", "female", "新分类",
                "卡 (2).png")), "同名角色卡未安全编号");
            Assert(File.Exists(Path.Combine(game, "mods", "新分类", "角色A", "另一层", "mods",
                "衣服.zipmod")), "zipmod 未落位");
            Assert(File.Exists(Path.Combine(game, "UserData", "CardImportAssets", "新分类", "角色A",
                "眼睛贴图", "eye_L.png")), "眼睛贴图未独立归档");
            Assert(File.Exists(result.ManifestPath), "导入记录不存在");
            ImportPlan again = ImportPlanBuilder.Build(scan, new[] { "角色A" }, game, "新分类", false);
            Assert(again.EffectiveCategory == "新分类 (2)", "同名分类未自动避让");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("TRANSACTIONAL_IMPORT_OK");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
