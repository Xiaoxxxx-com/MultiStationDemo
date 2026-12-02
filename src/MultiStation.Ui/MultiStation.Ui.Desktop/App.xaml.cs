﻿using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MultiStation.Platform.Core.Production;
using MultiStation.Platform.Security;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "MultiStationDemo.Desktop.SingleInstance";
    private static Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 启动阶段用显式关闭：登录/注册窗口是首个窗口，WPF 会把它当作 MainWindow，
        // 若沿用默认的 OnLastWindowClose 或 OnMainWindowClose，登录窗关闭会直接退出进程。
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // 启动即确定日志目录，把旧版 LocalAppData 日志迁到 SWConfig 同级的 Log
        _ = MultiStation.Platform.Core.Logging.AppLogPaths.Root;

        // 单实例校验：先占用命名互斥体，已存在实例时激活其主窗口并直接退出，避免重复打开
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            if (!ActivateExistingInstance())
            {
                MessageBox.Show(
                    Loc.T("多工位测试上位机已在运行，请勿重复打开。"),
                    Loc.T("多工位测试上位机"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            WriteCrashLog(args.Exception);
            args.Handled = true;
            Shutdown(1);
        };

        try
        {
            var isSmoke = e.Args.Contains("--smoke", StringComparer.OrdinalIgnoreCase);

            // 先把当前语言写入应用资源，后续窗口的 DynamicResource 才能取到文案
            Loc.ApplyResources();

            // 窗口标题在 XAML 里是固定中文，加载时按当前语言翻译一次
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is Window window)
                    {
                        window.Title = Loc.T(Loc.ToSource(window.Title));
                    }
                }));

            // 定时锁：授权过期、缺失或时钟回拨时锁定软件，不进入主界面
            var license = LicenseService.Evaluate();
            if (!license.IsUsable)
            {
                var locked = new LicenseWindow(license);
                MainWindow = locked;
                locked.ShowDialog();
                Shutdown();
                return;
            }

            // 登录密码已屏蔽：启动后直接以管理员身份进入，不再弹出登录/注册窗口
            SessionContext.Current = isSmoke
                ? new UserSession("smoke", UserRole.Admin, DateTimeOffset.Now)
                : new UserSession("操作员", UserRole.Admin, DateTimeOffset.Now);

            // 每次登录固定先进入 NP 系列烧录机种（NP12/NP13 已合并为其配方）
            var models = ModelStore.Load();
            var selected = models.FirstOrDefault(m => m.Kind == ModelKind.Flash && m.Name == ModelProfileStore.NpSeriesModelName)
                ?? models.FirstOrDefault(m => m.Kind == ModelKind.Flash && m.Name == "NP12")
                ?? models[0];
            if (isSmoke)
            {
                // 冒烟自检固定使用通用测试机种，避免被上次选中的烧录机种影响
                selected = models.FirstOrDefault(m => m.Kind == ModelKind.Test) ?? selected;
            }

            ShowModelShell(selected, persistSelection: false);

            if (isSmoke && ModelShell is MainWindow window)
            {
                // 冒烟自检同样遵守 T-07：启动测试前必须人工确认，未确认则只做界面自检
                var smokeTestConfirmed = window.ConfirmSmokeTestStart();

                // 冒烟模式：加载窗口并运行 5 秒后优雅停机，用于 CI / 自检
                var bindingLog = Path.Combine(Path.GetTempPath(), "multistation-binding.log");
                var listener = new TextWriterTraceListener(bindingLog);
                PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
                PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;

                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                var tick = 0;
                timer.Tick += (_, _) =>
                {
                    tick++;
                    var temp = Path.GetTempPath();

                    if (tick == 2)
                    {
                        window.TriggerSmokeFault();
                        if (smokeTestConfirmed)
                        {
                            window.TriggerSmokeTest();
                        }
                    }
                    else if (tick == 3)
                    {
                        CaptureWindow(window, Path.Combine(temp, "multistation-ui-monitor.png"));
                    }
                    else if (tick == 4)
                    {
                        if (window.TestView?.FindName("NavHistory") is RadioButton history)
                        {
                            history.IsChecked = true;
                        }
                    }
                    else if (tick == 5)
                    {
                        CaptureWindow(window, Path.Combine(temp, "multistation-ui-history.png"));
                        if (window.TestView?.FindName("NavAlarms") is RadioButton alarms)
                        {
                            alarms.IsChecked = true;
                        }
                    }
                    else if (tick == 6)
                    {
                        CaptureWindow(window, Path.Combine(temp, "multistation-ui-alarms.png"));
                    }
                    else if (tick >= 7)
                    {
                        timer.Stop();
                        if (window.TestView?.FindName("HistoryGrid") is DataGrid grid)
                        {
                            File.WriteAllText(
                                Path.Combine(temp, "multistation-smoke.txt"),
                                $"history items={grid.Items.Count} testStartConfirmed={smokeTestConfirmed}");
                        }

                        listener.Flush();
                        PresentationTraceSources.DataBindingSource.Listeners.Remove(listener);
                        listener.Dispose();
                        window.Close();
                    }
                };
                timer.Start();
            }
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex);
            Shutdown(1);
        }
    }

    private ModelProfileStore? _modelStore;
    private bool _isModelSwitching;

    /// <summary>机种配置存储：机种切换窗口与窗口套件切换共用。</summary>
    internal ModelProfileStore ModelStore => _modelStore ??= new ModelProfileStore();

    /// <summary>当前机种。</summary>
    internal ModelProfile? CurrentModel { get; private set; }

    /// <summary>当前机种对应的窗口套件主窗口。</summary>
    internal Window? ModelShell { get; private set; }

    /// <summary>按统一显示顺序选择相对机种，支持首尾循环；当前项缺失时回退 NP12。</summary>
    public static ModelProfile SelectRelativeModel(
        IReadOnlyList<ModelProfile> models,
        string? currentModelName,
        int delta)
    {
        var currentIndex = -1;
        for (var index = 0; index < models.Count; index++)
        {
            if (models[index].Name == currentModelName)
            {
                currentIndex = index;
                break;
            }
        }

        if (currentIndex < 0)
        {
            return models.FirstOrDefault(model => model.Kind == ModelKind.Flash
                    && model.Name == ModelProfileStore.NpSeriesModelName)
                ?? models[0];
        }

        var targetIndex = (currentIndex + delta) % models.Count;
        if (targetIndex < 0)
        {
            targetIndex += models.Count;
        }

        return models[targetIndex];
    }

    /// <summary>上一/下一机种共用入口，实际清理和窗口替换仍由 SwitchModelAsync 完成。</summary>
    internal async Task SwitchModelRelativeAsync(int delta)
    {
        if (_isModelSwitching)
        {
            return;
        }

        // 配方机种（NP12/NP13）不参与机种切换，只在烧录界面的「配方」里出现
        var switchable = ModelStore.Load().Where(model => !model.RecipeOnly).ToList();
        var target = SelectRelativeModel(switchable, CurrentModel?.Name, delta);
        await SwitchModelAsync(target);
    }

    /// <summary>
    /// 切换机种：关闭当前机种窗口，再重新打开外壳并挂载新机种的 UI 视图。
    /// </summary>
    internal async Task SwitchModelAsync(ModelProfile model)
    {
        if (_isModelSwitching)
        {
            return;
        }

        _isModelSwitching = true;
        try
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var previous = ModelShell;
            ModelShell = null;

            if (previous is MainWindow main)
            {
                // 测试线需要优雅停机（停投料 → 停调度器 → 停工位 → 停设备）后再关闭
                await main.ShutdownAsync();
                main.Close();
            }
            else
            {
                previous?.Close();
            }

            ShowModelShell(model, persistSelection: true);
        }
        finally
        {
            _isModelSwitching = false;
        }
    }

    /// <summary>按机种打开界面；ECU 烧录与通用机种共用同一套窗口，仅测试序列不同。</summary>
    private void ShowModelShell(ModelProfile model, bool persistSelection)
    {
        if (persistSelection)
        {
            ModelStore.SaveSelected(model.Name);
        }

        CurrentModel = model;
        ModelShell = new MainWindow(model);
        MainWindow = ModelShell;
        // 窗口套件就绪后恢复为「主窗口关闭即退出」
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        ModelShell.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _singleInstanceMutex?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // 当前线程未持有互斥体时忽略
        }

        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
        base.OnExit(e);
    }

    /// <summary>把已在运行实例的主窗口还原并置前，返回是否找到窗口。</summary>
    private static bool ActivateExistingInstance()
    {
        var processName = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
        if (string.IsNullOrEmpty(processName))
        {
            return false;
        }

        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || process.MainWindowHandle == IntPtr.Zero)
                {
                    continue;
                }

                ShowWindow(process.MainWindowHandle, 9); // SW_RESTORE
                SetForegroundWindow(process.MainWindowHandle);
                return true;
            }
        }

        return false;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hWnd);

    private static void CaptureWindow(Window window, string path)
    {
        var width = Math.Max(1, (int)window.ActualWidth);
        var height = Math.Max(1, (int)window.ActualHeight);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }


    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "multistation-desktop-crash.log");
            File.WriteAllText(path, exception.ToString());
        }
        catch (IOException)
        {
        }
    }
}
