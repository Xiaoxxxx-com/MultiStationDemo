using System.IO;
using MultiStation.Platform.Core.Execution;
using MultiStation.Platform.Core.Production;
using MultiStation.Ui.Desktop;

namespace MultiStation.Ui.UnitTests;

/// <summary>机种配置的单元测试：默认机种、JSON 持久化与当前机种记录。</summary>
internal static class ModelTests
{
    public static void Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "multistation-models-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ModelProfileStore(directory);
            var defaults = store.Load();

            var model = new ModelProfile
            {
                Name = "MTCU-A",
                FirmwarePath = @"D:\firmware\a.bin",
                CanMode = "fd",
                BaudRate = 500_000,
                DataBaudRate = 2_000_000,
                RequestId = 0x7E1,
                ResponseId = 0x7E9,
                MemoryAddress = 0x0801_0000,
                SecurityLevel = 0x11,
                Fingerprint = "MTCU-A",
                EraseMemory = false,
                HalTestEnabled = true,
                HalTestCount = 50,
                Remark = "机种切换测试",
            };

            store.Save([model]);
            store.SaveSelected(model.Name);

            var reloaded = new ModelProfileStore(directory);
            var models = reloaded.Load();
            var loaded = models.Single(m => m.Name == model.Name);
            var defaultOrder = string.Join(" > ", defaults.Select(m => m.Name));
            var migratedOrder = string.Join(" > ", models.Select(m => m.Name));
            var repeatedOrder = string.Join(" > ", reloaded.Load().Select(m => m.Name));

            Program.Check("MB-01",
                defaults.Count == 5
                    && defaultOrder == "NP系列控制器程序烧录 > NP12 > NP13 > ECU 烧录 > 通用机种"
                    && migratedOrder == "NP系列控制器程序烧录 > ECU 烧录 > NP12 > NP13 > MTCU-A"
                    && repeatedOrder == migratedOrder
                    && models.Any(m => m.Kind == ModelKind.Flash)
                    && loaded.Name == model.Name
                    && loaded.FirmwarePath == model.FirmwarePath
                    && loaded.IsCanFd
                    && loaded.RequestId == 0x7E1
                    && loaded.ResponseId == 0x7E9
                    && loaded.MemoryAddress == 0x0801_0000
                    && loaded.SecurityLevel == 0x11
                    && !loaded.EraseMemory
                    && loaded.HalTestEnabled && loaded.HalTestCount == 50
                    && reloaded.LoadSelected() == model.Name,
                $"defaults={defaults.Count} models={models.Count} name={loaded.Name} " +
                $"request=0x{loaded.RequestId:X3} address=0x{loaded.MemoryAddress:X8}");

            var np12 = models.Single(m => m.Name == "NP12");
            var np13 = models.Single(m => m.Name == "NP13");
            Program.Check("MB-03",
                np12.RequestId == 0x180FF7A2 && np12.ResponseId == 0x180FF7AA
                    && np12.CcuRequestId == 0x07E4 && np12.CcuResponseId == 0x07EC
                    && np13.RequestId == np12.RequestId && np13.ResponseId == np12.ResponseId
                    && np13.CcuRequestId == np12.CcuRequestId
                    && np13.CcuResponseId == np12.CcuResponseId
                    && !np12.IsCanFd && !np13.IsCanFd
                    && np12.BaudRate == 500_000 && np13.BaudRate == 500_000
                    && Path.GetFileName(np12.FlashSequencePath) == "NP12.xlsx"
                    && Path.GetFileName(Path.GetDirectoryName(np12.FlashSequencePath)!) == "Script"
                    && Path.GetFileName(np12.FactoryDataPath) == "FlashConfig.ini"
                    && Path.GetFileName(np12.FlashBatchPath) == "NP12.bat"
                    && Path.GetFileName(np13.FlashSequencePath) == "NP13.xlsx"
                    && Path.GetFileName(Path.GetDirectoryName(np13.FlashSequencePath)!) == "Script"
                    && Path.GetFileName(np13.FactoryDataPath) == "FlashConfig.ini"
                    && Path.GetFileName(np13.FlashBatchPath) == "NP13.bat",
                $"NP12/NP13 main=0x{np12.RequestId:X8}/0x{np12.ResponseId:X8} " +
                $"ccu=0x{np12.CcuRequestId:X3}/0x{np12.CcuResponseId:X3}");

            Program.Check("MB-05",
                np12.PowerVoltage == 12 && np13.PowerVoltage == 24
                    && np12.PowerCurrentLimit > 0 && np13.PowerCurrentLimit > 0
                    && string.IsNullOrEmpty(np12.PowerSupplyPort)
                    && np12.PowerSerialSettings == "9600,8,N,1"
                    && np12.PowerChannel == 1 && np13.PowerChannel == 1
                    && np12.BatSuccessExitCodes == "0,2"
                    && np13.BatSuccessExitCodes == "0,2",
                $"np12={np12.PowerVoltage}V np13={np13.PowerVoltage}V " +
                $"current={np12.PowerCurrentLimit}A port={np12.PowerSupplyPort ?? "-"} " +
                $"serial={np12.PowerSerialSettings} channel=CH{np12.PowerChannel}");

            Program.Check("MB-06",
                !string.IsNullOrWhiteSpace(np12.ReportDirectory)
                    && np12.ReportFileNamePattern == "{Model}_{ShellCode}_{Verdict}.csv"
                    && np13.ReportFileNamePattern == np12.ReportFileNamePattern,
                $"reportDir={np12.ReportDirectory} pattern={np12.ReportFileNamePattern}");

            // CFG-01 运行期改配置能热加载：保存后重新读取（开始测试/单步时按此刷新）必须拿到新值
            var hotDirectory = Path.Combine(
                Path.GetTempPath(), "multistation-hot-" + Guid.NewGuid().ToString("N"));
            try
            {
                new ModelProfileStore(hotDirectory).Save(
                    [model with { UdsRetryCount = 5, UdsRequestIntervalMs = 80 }]);
                var hot = new ModelProfileStore(hotDirectory).Load().First(m => m.Name == model.Name);
                new ModelProfileStore(hotDirectory).Save(
                    [hot with { UdsRetryCount = 2, UdsRequestIntervalMs = 40 }]);
                var again = new ModelProfileStore(hotDirectory).Load().First(m => m.Name == model.Name);
                Program.Check("CFG-01",
                    hot.UdsRetryCount == 5 && hot.UdsRequestIntervalMs == 80
                        && again.UdsRetryCount == 2 && again.UdsRequestIntervalMs == 40,
                    $"保存后=重试{hot.UdsRetryCount}次/间隔{hot.UdsRequestIntervalMs}ms " +
                    $"再次改后=重试{again.UdsRetryCount}次/间隔{again.UdsRequestIntervalMs}ms");
            }
            finally
            {
                if (Directory.Exists(hotDirectory))
                {
                    Directory.Delete(hotDirectory, true);
                }
            }

            // MB-10 首次在新电脑运行：默认脚本路径必须落到实际存在的 Script 文件
            var freshDirectory = Path.Combine(
                Path.GetTempPath(), "multistation-fresh-" + Guid.NewGuid().ToString("N"));
            try
            {
                var fresh = new ModelProfileStore(freshDirectory).Load();
                var freshNp12 = fresh.Single(m => m.Name == "NP12");
                var freshNp13 = fresh.Single(m => m.Name == "NP13");
                Program.Check("MB-10",
                    File.Exists(freshNp12.FlashSequencePath) && File.Exists(freshNp13.FlashSequencePath),
                    $"np12={freshNp12.FlashSequencePath} np13={freshNp13.FlashSequencePath}");
            }
            finally
            {
                try
                {
                    Directory.Delete(freshDirectory, recursive: true);
                }
                catch (IOException)
                {
                    // 临时目录清理失败不影响测试结论
                }
            }

            // NP12 / NP13 已合并为「NP系列控制器程序烧录」的两个配方，不参与机种切换
            var switchable = defaults.Where(m => !m.RecipeOnly).ToList();
            Program.Check("MB-04",
                switchable.Count == 3
                    && defaults.Single(m => m.Name == "NP12").RecipeOnly
                    && defaults.Single(m => m.Name == "NP13").RecipeOnly
                    && !defaults.Single(m => m.Name == ModelProfileStore.NpSeriesModelName).RecipeOnly
                    && App.SelectRelativeModel(switchable, ModelProfileStore.NpSeriesModelName, 1).Name == "ECU 烧录"
                    && App.SelectRelativeModel(switchable, ModelProfileStore.NpSeriesModelName, -1).Name == "通用机种"
                    && App.SelectRelativeModel(switchable, "通用机种", 1).Name == ModelProfileStore.NpSeriesModelName
                    && App.SelectRelativeModel(switchable, "ECU 烧录", -1).Name == ModelProfileStore.NpSeriesModelName
                    && App.SelectRelativeModel([.. models.Where(m => !m.RecipeOnly)], "ECU 烧录", 1).Name == "MTCU-A"
                    && App.SelectRelativeModel(switchable, "已删除机种", 1).Name == ModelProfileStore.NpSeriesModelName,
                "NP 系列首页、机种双向导航、首尾循环、自定义机种及缺失回退");

            // MB-07 配置迁移到其他电脑：旧用户桌面的 E3Flash 路径自动重定位到当前桌面
            var staleRoot = @"C:\Users\80040\Desktop\E3Flash";
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var portableDirectory = Path.Combine(
                Path.GetTempPath(), "multistation-portable-" + Guid.NewGuid().ToString("N"));
            try
            {
                var portableStore = new ModelProfileStore(portableDirectory);
                portableStore.Save(
                [
                    new ModelProfile
                    {
                        Name = "迁移烧录",
                        Kind = ModelKind.Flash,
                        FlashSequencePath = Path.Combine(staleRoot, "Config", "stale-model.csv"),
                        FlashBatchPath = Path.Combine(staleRoot, "stale-model.bat"),
                        ReportDirectory = Path.Combine(staleRoot, "Report"),
                    },
                ]);
                var migrated = new ModelProfileStore(portableDirectory).Load()
                    .Single(m => m.Name == "迁移烧录");
                Program.Check("MB-07",
                    migrated.FlashSequencePath
                        == Path.Combine(desktop, "E3Flash", "Config", "stale-model.csv")
                        && migrated.FlashBatchPath == Path.Combine(desktop, "E3Flash", "stale-model.bat")
                        && migrated.ReportDirectory == Path.Combine(desktop, "E3Flash", "Report"),
                    $"sequence={migrated.FlashSequencePath} batch={migrated.FlashBatchPath} " +
                    $"report={migrated.ReportDirectory}");
            }
            finally
            {
                try
                {
                    Directory.Delete(portableDirectory, recursive: true);
                }
                catch (IOException)
                {
                    // 临时目录清理失败不影响测试结论
                }
            }

            // MB-09 旧配置 NP12/NP13 成功退出码为 0 时一次性升级为 0,2
            var legacyDirectory = Path.Combine(
                Path.GetTempPath(), "multistation-batexit-" + Guid.NewGuid().ToString("N"));
            try
            {
                new ModelProfileStore(legacyDirectory).Save(
                [
                    new ModelProfile
                    {
                        Name = "NP12",
                        Kind = ModelKind.Flash,
                        FlashSequencePath = Path.Combine(legacyDirectory, "NP12.csv"),
                        BatSuccessExitCodes = "0",
                    },
                    new ModelProfile
                    {
                        Name = "NP13",
                        Kind = ModelKind.Flash,
                        FlashSequencePath = Path.Combine(legacyDirectory, "NP13.csv"),
                        BatSuccessExitCodes = "0",
                    },
                ]);
                var upgraded = new ModelProfileStore(legacyDirectory).Load();
                Program.Check("MB-09",
                    upgraded.Single(m => m.Name == "NP12").BatSuccessExitCodes == "0,2"
                        && upgraded.Single(m => m.Name == "NP13").BatSuccessExitCodes == "0,2",
                    "旧配置 0 已升级为 0,2");
            }
            finally
            {
                try
                {
                    Directory.Delete(legacyDirectory, recursive: true);
                }
                catch (IOException)
                {
                    // 临时目录清理失败不影响测试结论
                }
            }

            // MB-08 Bat 成功退出码：AutoLoader 刷写成功后返回 2 时按成功处理
            var exitBat = Path.Combine(directory, "exit2.bat");
            File.WriteAllText(exitBat, "@echo off\r\nexit /b 2\r\n");
            var accepted = BatRunner.RunAsync(
                    exitBat, null, null, 10_000, CancellationToken.None, "0,2")
                .GetAwaiter().GetResult();
            var strict = BatRunner.RunAsync(
                    exitBat, null, null, 10_000, CancellationToken.None, "0")
                .GetAwaiter().GetResult();
            Program.Check("MB-08",
                accepted.Passed && accepted.ExitCode == 2 && !strict.Passed,
                $"accepted={accepted.Passed}/{accepted.Message} strict={strict.Passed}/{strict.Message}");

            // MB-11 壳体码识别产品：默认第 11~18 位为标识段，起始位 / 长度 / 映射均可自定义
            var np12Code = "9000000381TEG91011A2609230140";
            var np13Code = "9000000381TEG17711A2609230140";
            var customRules = new ShellCodeRules
            {
                SegmentStart = 3,
                SegmentLength = 4,
                Rules = [new ShellCodeRule { Segment = "1234", RecipeName = "NP12" }],
            };
            Program.Check("MB-11",
                ShellCodeRecipeResolver.ResolveRecipeName(np12Code) == "NP12"
                    && ShellCodeRecipeResolver.ResolveRecipeName(np13Code) == "NP13"
                    && ShellCodeRecipeResolver.ResolveRecipeName(np12Code.ToLowerInvariant()) == "NP12"
                    && ShellCodeRecipeResolver.ResolveRecipeName("8000017198") is null
                    && ShellCodeRecipeResolver.ResolveRecipeName("-") is null
                    && ShellCodeRecipeResolver.ResolveRecipeName(null) is null
                    && customRules.Resolve("0012349999") == "NP12"
                    && customRules.Resolve("1234") is null,
                $"np12={ShellCodeRecipeResolver.ResolveRecipeName(np12Code)} " +
                $"np13={ShellCodeRecipeResolver.ResolveRecipeName(np13Code)} " +
                $"custom={customRules.Resolve("0012349999")}");

            // MB-12 两产品统计持久化：关闭程序后仍能读回，重置后清零
            var statsDirectory = Path.Combine(
                Path.GetTempPath(), "multistation-stats-" + Guid.NewGuid().ToString("N"));
            try
            {
                var stats = ProductTestStats.Load(statsDirectory);
                stats.Add("NP12", 3, 1);
                stats.Add("NP13", 2, 1);
                stats.Save();

                var reloadedStats = ProductTestStats.Load(statsDirectory);
                var np12Stats = reloadedStats.Get("NP12");
                var np13Stats = reloadedStats.Get("NP13");
                reloadedStats.Reset();
                reloadedStats.Save();

                var clearedStats = ProductTestStats.Load(statsDirectory);
                Program.Check("MB-12",
                    np12Stats.Pass == 3 && np12Stats.Ng == 1 && np12Stats.Total == 4
                        && np13Stats.Pass == 2 && np13Stats.Ng == 1 && np13Stats.Total == 3
                        && File.Exists(Path.Combine(statsDirectory, ProductTestStats.FileName))
                        && clearedStats.Get("NP12").Total == 0
                        && clearedStats.Get("NP13").Total == 0,
                    $"np12={np12Stats.Pass}/{np12Stats.Ng} np13={np13Stats.Pass}/{np13Stats.Ng} " +
                    $"cleared={clearedStats.Get("NP12").Total}/{clearedStats.Get("NP13").Total}");
            }
            finally
            {
                try
                {
                    Directory.Delete(statsDirectory, recursive: true);
                }
                catch (IOException)
                {
                    // 临时目录清理失败不影响测试结论
                }
            }

            // MB-02 ECU 烧录机种使用独立测试序列（与通用序列不同，全部来自 UDS 烧录流程）
            var flashRows = FlashSequenceData.Rows;
            var commonRows = TestSequenceData.Rows;
            Program.Check("MB-02",
                flashRows.Length > 0
                    && flashRows.Any(row => row.Code == "FLASH_EXT_SESSION")
                    && flashRows.Any(row => row.Command.Contains("COM=UDS", StringComparison.Ordinal))
                    && !commonRows.Any(row => row.Code == "FLASH_EXT_SESSION"),
                $"flashRows={flashRows.Length} commonRows={commonRows.Length}");
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // 临时目录清理失败不影响测试结论
            }
        }
    }
}
