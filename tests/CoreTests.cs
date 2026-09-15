using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using YuyeCardImporter;

internal static class CoreTests
{
    private static int Main(string[] args)
    {
        string sample = args.Length > 0 ? args[0] : null;
        try
        {
            if (!String.IsNullOrWhiteSpace(sample) && Directory.Exists(sample))
                TestRealSamplePlan(sample);
            else
                Console.WriteLine("REAL_SAMPLE_PLAN_SKIPPED no sample directory supplied");
            TestTransactionalImport();
            TestFolderLayoutModes();
            TestModProfilesAndConflicts();
            TestCardSearch();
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
                @"mods\测试分类\[Lor]Yuanshen_Odette.zipmod")),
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
        Directory.CreateDirectory(Path.Combine(source, "角色A", "scene"));
        string looseMod = Path.Combine(source, "角色A", "另一层", "mods", "散装衣服");
        Directory.CreateDirectory(Path.Combine(looseMod, "abdata", "chara", "thumb"));
        Directory.CreateDirectory(Path.Combine(looseMod, "abdata", "list", "characustom"));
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
        CreateZipmod(Path.Combine(source, "角色A", "另一层", "mods", "有效包.zip"), "test.zip.extension");
        File.WriteAllText(Path.Combine(looseMod, "manifest.xml"),
            "<manifest schema-ver=\"1\"><guid>test.loose.mod</guid><name>散装衣服</name><version>1.0</version></manifest>");
        File.WriteAllBytes(Path.Combine(looseMod, "abdata", "chara", "clothes.unity3d"),
            new byte[] { 10, 20, 30, 40 });
        File.WriteAllBytes(Path.Combine(looseMod, "abdata", "chara", "thumb", "preview.png"), png);
        File.WriteAllText(Path.Combine(looseMod, "abdata", "list", "characustom", "clothes.csv"), "1,2,3");
        File.WriteAllBytes(Path.Combine(source, "角色A", "eye_L.png"), png);
        File.WriteAllBytes(Path.Combine(source, "角色A", "Face Overlays.png"), png);
        File.WriteAllBytes(Path.Combine(source, "角色A", "scene", "场景.png"),
            png.Concat(new byte[] { 7 }).Concat(Encoding.ASCII.GetBytes("1.0.4.2"))
                .Concat(new byte[] { 1, 2, 3, 4 }).ToArray());

        try
        {
            ScanResult scan = SourceScanner.Scan(source, null);
            Assert(scan.Items.Count(i => i.Kind == ImportFileKind.UnpackedZipmod) == 1,
                "manifest.xml + abdata 目录未识别为已解包 Mod");
            Assert(scan.Items.Count(i => i.Kind == ImportFileKind.SceneCard) == 1,
                "KKS 场景卡未识别");
            Assert(!scan.Items.Any(i => i.RelativePath.Contains(@"散装衣服\abdata")),
                "已解包 Mod 内部文件不应被重复识别为贴图或普通文件");
            ImportPlan plan = ImportPlanBuilder.Build(scan, new[] { "角色A" }, game, "新分类", false);
            ImportResult result = Importer.Execute(plan, null, null);
            Assert(scan.Items.Any(i => i.Kind == ImportFileKind.Zipmod &&
                i.RelativePath.EndsWith("有效包.zip")), "带 manifest 的 .zip 未识别为 Zipmod");
            Assert(!result.Cancelled && result.CopiedFiles == 8, "事务导入文件数错误");
            Assert(result.PackedZipmods == 1, "自动打包 Zipmod 数量错误");
            Assert(File.Exists(Path.Combine(game, "UserData", "chara", "female", "新分类",
                "卡.png")), "角色卡未平铺落位");
            Assert(File.Exists(Path.Combine(game, "UserData", "chara", "female", "新分类",
                "卡 (2).png")), "同名角色卡未安全编号");
            Assert(File.Exists(Path.Combine(game, "mods", "新分类",
                "衣服.zipmod")), "zipmod 未落位");
            Assert(File.Exists(Path.Combine(game, "mods", "新分类", "有效包.zip")),
                "以 .zip 分发的 Zipmod 未落位");
            string packedMod = Path.Combine(game, "mods", "新分类",
                "散装衣服.zipmod");
            Assert(File.Exists(packedMod), "已解包 Mod 未自动封装并落位");
            using (ZipArchive archive = ZipFile.OpenRead(packedMod))
            {
                Assert(archive.GetEntry("manifest.xml") != null, "自动打包结果根部缺少 manifest.xml");
                Assert(archive.GetEntry("abdata/chara/clothes.unity3d") != null,
                    "自动打包结果未保持 abdata 根结构");
                Assert(archive.GetEntry("角色A/另一层/mods/散装衣服/manifest.xml") == null,
                    "自动打包结果错误地套入了来源目录层级");
            }
            Assert(File.Exists(Path.Combine(game, "UserData", "CardImportAssets", "新分类", "角色A",
                "眼睛贴图", "eye_L.png")), "眼睛贴图未独立归档");
            Assert(File.Exists(Path.Combine(game, "UserData", "Studio", "scene", "新分类",
                "场景.png")), "场景卡未导入 Studio scene 分类");
            Assert(File.Exists(result.ManifestPath), "导入记录不存在");
            ImportPlan again = ImportPlanBuilder.Build(scan, new[] { "角色A" }, game, "新分类", false);
            Assert(again.EffectiveCategory == "新分类 (2)", "同名分类未自动避让");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("TRANSACTIONAL_IMPORT_OK");
    }

    private static void TestFolderLayoutModes()
    {
        string root = Path.Combine(Path.GetTempPath(), "YuyeLayoutTest-" + Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "source");
        string game = Path.Combine(root, "game");
        Directory.CreateDirectory(Path.Combine(source, "作者A", "套装一", "female"));
        Directory.CreateDirectory(Path.Combine(source, "作者A", "套装一", "mods", "散装A", "abdata"));
        Directory.CreateDirectory(Path.Combine(game, "UserData"));
        Directory.CreateDirectory(Path.Combine(game, "BepInEx"));
        File.WriteAllBytes(Path.Combine(game, "KoikatsuSunshine.exe"), new byte[] { 0 });
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        File.WriteAllBytes(Path.Combine(source, "作者A", "套装一", "female", "卡.png"),
            png.Concat(Encoding.ASCII.GetBytes("KoiKatuCharaSun")).ToArray());
        File.WriteAllText(Path.Combine(source, "作者A", "套装一", "mods", "散装A", "manifest.xml"),
            "<manifest><guid>layout.test</guid></manifest>");
        File.WriteAllBytes(Path.Combine(source, "作者A", "套装一", "mods", "散装A", "abdata", "a.unity3d"),
            new byte[] { 1 });
        try
        {
            ScanResult scan = SourceScanner.Scan(source, null);
            ImportPlan plan = ImportPlanBuilder.Build(scan, new[] { "作者A" }, game, "布局", false,
                true, true, false);
            Assert(plan.ImportModsDisabled, "停用导入选项未写入计划");
            Assert(plan.Mappings.Any(m => m.Item.Kind == ImportFileKind.CharacterCard &&
                m.DestinationRelativePath.EndsWith(@"UserData\chara\female\布局\卡.png")),
                "角色卡保留模式未剥离 female 包装层");
            Assert(plan.Mappings.Any(m => m.Item.Kind == ImportFileKind.UnpackedZipmod &&
                m.DestinationRelativePath.EndsWith(@"Mod仓库\布局\散装A.zipmod")),
                "Mod 汇总模式未平铺到停用仓库");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("FOLDER_LAYOUT_MODES_OK");
    }

    private static void TestModProfilesAndConflicts()
    {
        string root = Path.Combine(Path.GetTempPath(), "YuyeProfilesTest-" + Guid.NewGuid().ToString("N"));
        string active = Path.Combine(root, "mods", "启用组");
        string disabled = Path.Combine(root, "Mod仓库", "停用组");
        Directory.CreateDirectory(active);
        Directory.CreateDirectory(disabled);
        Directory.CreateDirectory(Path.Combine(root, "UserData", "CardImportAssets", "启用组"));
        Directory.CreateDirectory(Path.Combine(root, "UserData", "CardImportAssets", "停用组"));
        File.WriteAllText(Path.Combine(root, "UserData", "CardImportAssets", "启用组", "导入记录.txt"), "test");
        File.WriteAllText(Path.Combine(root, "UserData", "CardImportAssets", "停用组", "导入记录.txt"), "test");
        CreateZipmod(Path.Combine(active, "a.zipmod"), "same.guid");
        CreateZipmod(Path.Combine(disabled, "b.zipmod"), "same.guid");
        try
        {
            var states = ModProfileManager.GetCategories(root);
            Assert(states.Count == 2 && states.Count(s => s.IsEnabled) == 1, "受管 Mod 分类发现错误");
            ModConflictReport conflict = ModProfileManager.AnalyzeConflicts(root, new[] { "启用组", "停用组" });
            Assert(conflict.ConflictGroups == 1 && conflict.DuplicateArchives == 1,
                "重复 GUID 冲突检查错误");
            var modIndex = ModArchiveIndex.Build(root, null);
            Assert(modIndex.Count == 2 && modIndex.All(m => m.HasValidManifest), "Zipmod 清单索引错误");
            string dependencyCard = Path.Combine(root, "依赖卡.png");
            byte[] png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            File.WriteAllBytes(dependencyCard, png.Concat(Encoding.ASCII.GetBytes(
                "【KoiKatuCharaSun】 ModID same.guid Slot LocalSlot Property ModID missing.example Slot")).ToArray());
            CardDependencyReport dependencies = CardDependencyResolver.Resolve(dependencyCard, modIndex);
            Assert(dependencies.Found.Count == 2 && dependencies.MissingGuids.Contains("missing.example"),
                "角色卡 ModID 依赖匹配错误");
            ModArchiveItem activeMod = modIndex.First(m => !m.IsWarehouse);
            string disabledPath = ModArchiveIndex.ToggleIndividual(activeMod);
            Assert(disabledPath.EndsWith(".zi_mod") && File.Exists(disabledPath), "单包停用扩展名错误");
            activeMod.FullPath = disabledPath; activeMod.IsIndividuallyDisabled = true;
            string enabledPath = ModArchiveIndex.ToggleIndividual(activeMod);
            Assert(enabledPath.EndsWith(".zipmod") && File.Exists(enabledPath), "单包恢复扩展名错误");
            ModProfileManager.SaveProfile(root, "两组全开", new[] { "启用组", "停用组" });
            Assert(ModProfileManager.LoadProfile(root, "两组全开").Length == 2, "配置档保存读取错误");
            ModSwitchResult switched = ModProfileManager.Apply(root, new[] { "停用组" });
            Assert(switched.Enabled == 1 && switched.Disabled == 1, "分类切换计数错误");
            Assert(Directory.Exists(Path.Combine(root, "mods", "停用组")) &&
                Directory.Exists(Path.Combine(root, "Mod仓库", "启用组")), "分类未正确互换");
            Assert(ModProfileManager.LoadProfile(root, ModProfileManager.LastProfileName)
                .Contains("启用组"), "未自动保存切换前状态");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("MOD_PROFILES_OK");
    }

    private static void TestCardSearch()
    {
        string root = Path.Combine(Path.GetTempPath(), "YuyeSearchTest-" + Guid.NewGuid().ToString("N"));
        string category = Path.Combine(root, "UserData", "chara", "female", "原神合集");
        Directory.CreateDirectory(Path.Combine(category, "雷系"));
        string sceneCategory = Path.Combine(root, "UserData", "Studio", "scene", "测试场景");
        Directory.CreateDirectory(sceneCategory);
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        File.WriteAllBytes(Path.Combine(category, "雷系", "菲谢尔 夜装.png"),
            png.Concat(Encoding.ASCII.GetBytes("KoiKatuCharaSun")).ToArray());
        File.WriteAllBytes(Path.Combine(category, "普通贴图.png"), png);
        File.WriteAllBytes(Path.Combine(sceneCategory, "海边约会.png"),
            png.Concat(new byte[] { 7 }).Concat(Encoding.ASCII.GetBytes("1.0.4.2"))
                .Concat(new byte[] { 9, 8, 7 }).ToArray());
        try
        {
            var cards = CardSearchIndex.Build(root, null);
            Assert(cards.Count == 1 && cards[0].Category == "原神合集", "角色卡搜索索引错误");
            Assert(CardSearchIndex.Filter(cards, "菲谢尔 雷系").Count == 1,
                "多关键词名称和路径搜索错误");
            Assert(CardSearchIndex.Filter(cards, "KKS 原神").Count == 1,
                "格式和分类搜索错误");
            Assert(CardSearchIndex.Filter(cards, "不存在").Count == 0, "无匹配搜索错误");
            Assert(CardSearchIndex.Filter(cards, "原神", "仅名称", "角色卡").Count == 0,
                "仅名称搜索范围错误");
            Assert(CardSearchIndex.Filter(cards, "原神", "仅文件夹/分类", "角色卡").Count == 1,
                "仅文件夹搜索范围错误");
            var all = CardSearchIndex.BuildAll(root, null);
            Assert(all.Count == 2 && all.Count(c => c.AssetType == "场景卡") == 1,
                "角色卡与场景卡联合索引错误");
            Assert(CardSearchIndex.Filter(all, "海边", "仅名称", "场景卡").Count == 1,
                "场景卡类型与名称筛选错误");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("CARD_SEARCH_OK");
    }

    private static void CreateZipmod(string path, string guid)
    {
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            ZipArchiveEntry manifest = archive.CreateEntry("manifest.xml");
            using (StreamWriter writer = new StreamWriter(manifest.Open()))
                writer.Write("<manifest><guid>" + guid + "</guid></manifest>");
            archive.CreateEntry("abdata/test.unity3d");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
