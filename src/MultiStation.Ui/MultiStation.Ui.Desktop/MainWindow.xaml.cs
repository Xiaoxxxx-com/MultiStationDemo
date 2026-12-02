using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using MultiStation.Platform.Core.Production;
using MultiStation.Platform.Security;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

/// <summary>
/// 主窗口外壳：只负责标题栏、Logo、机种切换与生命周期；
/// 窗口主体由各机种独立的 UI 视图挂载，切换机种时整体替换。
/// </summary>
public partial class MainWindow : Window, IDisposable
{
    private static readonly string[] LogoExtensions = [".png", ".jpg", ".jpeg", ".bmp"];

    private static readonly Brush OrangeBrush = CreateBrush(0x9A, 0x67, 0x00);

    private static readonly Brush MutedBrush = CreateBrush(0x6B, 0x72, 0x80);

    private readonly ModelProfileStore _modelStore;
    private readonly ModelProfile _activeModel;
    private ModelProfile? _activeRecipe;
    private readonly string _configDirectory;
    private readonly IModelView _modelView;
    private readonly DispatcherTimer _clockTimer;
    private bool _closing;
    private readonly bool _loadingLanguage;

    public MainWindow(ModelProfile model)
    {
        InitializeComponent();
        Loc.LocalizeMenuItems(MainMenu);

        _modelStore = new ModelProfileStore();
        _activeModel = model;
        _configDirectory = AppConfigPaths.Root;

        TxtModelName.Text = model.Name;
        TxtModelLabel.Text = model.Kind == ModelKind.Flash ? Loc.T("当前配方") : Loc.T("当前机种");
        ApplyTitle();
        LoadStationName();
        ApplyFlashStationTitle(model);
        LoadLogo();

        // 语言下拉：按上次保存的选择初始化（初始化期间不触发切换逻辑）
        _loadingLanguage = true;
        CmbLanguage.SelectedIndex = Loc.Current switch
        {
            UiLanguage.Th => 1,
            UiLanguage.En => 2,
            _ => 0,
        };
        _loadingLanguage = false;

        // 每种机种挂载自己的 UI 视图
        if (model.Kind == ModelKind.Flash)
        {
            var flashView = new FlashModelView(model);
            flashView.RecipeChanged += OnRecipeChanged;
            _modelView = flashView;
            ModelHost.Content = _modelView;
            // 配方可能沿用上次选择，外壳标题按实际配方刷新
            ApplyRecipeHeader(flashView.ActiveRecipe);
        }
        else
        {
            _modelView = new TestModelView();
            ModelHost.Content = _modelView;
        }

        MainMenu.Visibility = model.Kind == ModelKind.Flash ? Visibility.Collapsed : Visibility.Visible;

        _clockTimer = new DispatcherTimer(
            TimeSpan.FromSeconds(1),
            DispatcherPriority.Background,
            OnClockTick,
            Dispatcher);
        _clockTimer.Start();
        OnClockTick(null, EventArgs.Empty);
    }

    /// <summary>当前挂载的通用测试视图；ECU 烧录机种为 null。</summary>
    internal TestModelView? TestView => ModelHost.Content as TestModelView;

    /// <summary>冒烟自检用：注入一个工位故障，验证报警中心链路。</summary>
    internal void TriggerSmokeFault() => TestView?.TriggerSmokeFault();

    internal void TriggerSmokeTest() => TestView?.TriggerSmokeTest();

    /// <summary>烧录配方切换后同步外壳的机种名、页面大标题与窗口标题。</summary>
    private void OnRecipeChanged(object? sender, ModelProfile recipe) => ApplyRecipeHeader(recipe);

    private void ApplyRecipeHeader(ModelProfile recipe)
    {
        _activeRecipe = recipe;
        TxtModelName.Text = recipe.Name;
        ApplyFlashStationTitle(recipe);
        ApplyTitle();
    }

    /// <summary>冒烟自检启动测试前的人工确认（T-07 同样适用于冒烟测试）。</summary>
    internal bool ConfirmSmokeTestStart() => TestView?.ConfirmSmokeTestStart() ?? false;

    private void OnClockTick(object? sender, EventArgs e)
    {
        TxtClock.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        PermissionBypass.Refresh();
        RefreshBypassState();
    }

    /// <summary>标题栏统一拼接账号、授权与当前机种信息。</summary>
    private void ApplyTitle()
    {
        var license = LicenseService.Evaluate();
        var title = Loc.F(
            "{0} · {1} · 授权剩余 {2} 天",
            Loc.T("多工位测试上位机 · MultiStation"),
            SessionContext.DisplayName,
            license.RemainingDays);
        if (SessionContext.IsDebugBypassSession)
        {
            title += Loc.T(" · 免登录调试");
        }

        if (!string.IsNullOrEmpty(_activeModel.Name))
        {
            title += Loc.F(" · 机种 {0}", _activeModel.Name);
        }

        if (_activeRecipe is not null && _activeRecipe.Name != _activeModel.Name)
        {
            title += Loc.F(" · 配方 {0}", _activeRecipe.Name);
        }

        Title = title;
    }

    /// <summary>切换界面语言：XAML 文案由绑定自动刷新，代码设置的文案在此重新赋值。</summary>
    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingLanguage)
        {
            return;
        }

        Loc.SetLanguage(CmbLanguage.SelectedIndex switch
        {
            1 => UiLanguage.Th,
            2 => UiLanguage.En,
            _ => UiLanguage.Zh,
        });
        RefreshLocalization();
    }

    /// <summary>语言切换后重新应用外壳中由代码设置的文案，并让当前机种视图同步刷新。</summary>
    internal void RefreshLocalization()
    {
        Loc.LocalizeMenuItems(MainMenu);
        TxtModelLabel.Text = _activeModel.Kind == ModelKind.Flash ? Loc.T("当前配方") : Loc.T("当前机种");
        LoadStationName();
        ApplyFlashStationTitle(_activeRecipe ?? _activeModel);
        ApplyTitle();
        RefreshBypassState();
        _modelView.RefreshLocalization();
    }

    private async void OnPreviousModel(object sender, RoutedEventArgs e) =>
        await SwitchRelativeModelAsync(-1);

    private async void OnNextModel(object sender, RoutedEventArgs e) =>
        await SwitchRelativeModelAsync(1);

    private async Task SwitchRelativeModelAsync(int delta)
    {
        if (!RequirePermission(PermissionKind.Configure))
        {
            return;
        }

        await RunModelSwitchAsync(() => ((App)Application.Current).SwitchModelRelativeAsync(delta));
    }

    /// <summary>机种切换：由 App 关闭当前窗口套件并打开新机种的窗口套件。</summary>
    private async void OnSwitchModel(object sender, RoutedEventArgs e)
    {
        if (!RequirePermission(PermissionKind.Configure))
        {
            return;
        }

        var dialog = new ModelSwitchWindow(_modelStore, _activeModel) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.SelectedModel is not { } selectedModel)
        {
            return;
        }

        await RunModelSwitchAsync(() => ((App)Application.Current).SwitchModelAsync(selectedModel));
    }

    private async Task RunModelSwitchAsync(Func<Task> switchAction)
    {
        SetModelSwitchButtons(false);
        try
        {
            await switchAction();
        }
        finally
        {
            if (!_closing)
            {
                SetModelSwitchButtons(true);
            }
        }
    }

    private void SetModelSwitchButtons(bool enabled)
    {
        BtnModelPrevious.IsEnabled = enabled;
        BtnModelNext.IsEnabled = enabled;
        BtnModelSwitch.IsEnabled = enabled;
    }

    private void OnOpenHistoryWindow(object sender, RoutedEventArgs e) => TestView?.OpenHistoryWindow();

    private void OnOpenAlarmsWindow(object sender, RoutedEventArgs e) => TestView?.OpenAlarmsWindow();

    /// <summary>权限校验：不满足时提示并拒绝执行，返回 false。调试屏蔽期内一律放行。</summary>
    private bool RequirePermission(PermissionKind permission)
    {
        if (SessionContext.Has(permission) || PermissionBypass.IsActive)
        {
            return true;
        }

        MessageBox.Show(
            this,
            Loc.F("当前账号「{0}」无此操作权限（需要 {1}）。", SessionContext.DisplayName, permission),
            Loc.T("权限不足"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return false;
    }

    /// <summary>调试屏蔽：仅管理员可用，用于临时跳过权限校验。</summary>
    private void OnOpenDebugBypass(object sender, RoutedEventArgs e)
    {
        if (SessionContext.Current?.Role != UserRole.Admin)
        {
            MessageBox.Show(
                this,
                Loc.F("调试屏蔽仅限管理员使用，当前账号「{0}」无权限。", SessionContext.DisplayName),
                Loc.T("权限不足"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var dialog = new DebugBypassWindow { Owner = this };
        dialog.ShowDialog();
        RefreshBypassState();
    }

    /// <summary>刷新顶部调试屏蔽状态：横幅、剩余时间与按钮文案。</summary>
    private void RefreshBypassState()
    {
        var text = PermissionBypass.StateText;
        TxtBypassState.Text = text ?? string.Empty;
        BtnDebugBypass.Content = text is null ? Loc.T("调试屏蔽") : Loc.T("屏蔽中");
        BtnDebugBypass.Foreground = text is null ? MutedBrush : OrangeBrush;

        BypassBanner.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        if (text is not null)
        {
            var loginNote = SessionContext.IsDebugBypassSession ? Loc.T("免登录、") : string.Empty;
            TxtBypassBanner.Text = Loc.F(
                "{0}：{1}权限校验已放行；原因：{2}。调试结束后请及时关闭。",
                text,
                loginNote,
                PermissionBypass.Reason);
        }
    }

    private void LoadStationName()
    {
        var name = Loc.T("MTCU老化测试");
        try
        {
            var path = Path.Combine(_configDirectory, "station-name.txt");
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    name = text;
                }
            }
        }
        catch
        {
            // 读取失败时使用默认工站名
        }

        TxtStationName.Text = name;
    }

    /// <summary>外部烧录机种（NP12/NP13）的页面大标题显示对应烧录标题。</summary>
    private void ApplyFlashStationTitle(ModelProfile model)
    {
        if (model.Kind == ModelKind.Flash && !string.IsNullOrWhiteSpace(model.FlashSequencePath))
        {
            TxtStationName.Text = Loc.F("{0} 烧录", model.Name);
        }
    }

    private void LoadLogo()
    {
        try
        {
            var file = Directory.EnumerateFiles(_configDirectory, "station-logo.*")
                .FirstOrDefault(path => LogoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()));
            if (file is null)
            {
                return;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(file);
            bitmap.EndInit();
            bitmap.Freeze();

            ImgLogo.Source = bitmap;
            TxtLogoHint.Visibility = Visibility.Collapsed;
        }
        catch
        {
            // 损坏的 Logo 文件不影响界面
        }
    }

    private void OnImportLogo(object sender, MouseButtonEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("选择工厂 Logo"),
            Filter = Loc.T("图片文件|*.png;*.jpg;*.jpeg;*.bmp"),
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_configDirectory);
            foreach (var old in Directory.EnumerateFiles(_configDirectory, "station-logo.*"))
            {
                File.Delete(old);
            }

            var target = Path.Combine(
                _configDirectory,
                "station-logo" + Path.GetExtension(dialog.FileName).ToLowerInvariant());
            File.Copy(dialog.FileName, target, true);
            LoadLogo();
            MessageBox.Show(
                this,
                Loc.F("已导入工厂 Logo：{0}", Path.GetFileName(dialog.FileName)),
                Loc.T("工厂 Logo"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                Loc.F("导入 Logo 失败：{0}", ex.Message),
                Loc.T("工厂 Logo"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>切换机种/关闭窗口前优雅停机：交给当前机种视图处理。</summary>
    public async Task ShutdownAsync()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _clockTimer.Stop();
        await _modelView.ShutdownAsync();
    }

    /// <summary>
    /// 适配 1080P 及高缩放屏幕：窗口尺寸限制在可用工作区内，
    /// 避免 125%/150% 缩放下窗口超出屏幕造成内容挤压或裁切。
    /// </summary>
    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var workArea = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, workArea.Width);
        MinHeight = Math.Min(MinHeight, workArea.Height);
        // 还原窗口时的尺寸也不超过工作区，避免高缩放屏幕下超出屏幕
        Width = Math.Min(Width, workArea.Width);
        Height = Math.Min(Height, workArea.Height);
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        e.Cancel = true;
        await ShutdownAsync();
        // 停机可能同步完成；待当前 Closing 事件返回后再关闭，避免重复进入关闭流程。
        _ = Dispatcher.BeginInvoke(Close);
    }

    /// <summary>释放资源：停止时钟并释放当前机种视图。</summary>
    public void Dispose()
    {
        _clockTimer.Stop();
        _modelView.Dispose();
        GC.SuppressFinalize(this);
    }

    private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
