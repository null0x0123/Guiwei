using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Guiwei
{
    public class MainWindow : System.Windows.Window
    {
        private enum ButtonKind
        {
            Primary,
            AccentOutline,
            Secondary,
            Ghost,
            Danger,
            DangerSolid
        }

        private enum BadgeKind
        {
            Neutral,
            Accent,
            Mint,
            Warn,
            Danger
        }

        internal sealed class Palette
        {
            public SolidColorBrush Bg;
            public SolidColorBrush SideBg;
            public SolidColorBrush SideBorder;
            public SolidColorBrush CardBg;
            public SolidColorBrush CardBorder;
            public SolidColorBrush SoftBg;
            public SolidColorBrush SoftBorder;
            public SolidColorBrush TextPrimary;
            public SolidColorBrush TextSecondary;
            public SolidColorBrush TextMuted;
            public SolidColorBrush Accent;
            public SolidColorBrush AccentHover;
            public SolidColorBrush AccentPressed;
            public SolidColorBrush AccentDeep;
            public SolidColorBrush AccentSoft;
            public SolidColorBrush AccentSoftHover;
            public SolidColorBrush AccentSoftBorder;
            public SolidColorBrush Mint;
            public SolidColorBrush MintSoft;
            public SolidColorBrush MintBorder;
            public SolidColorBrush BannerBg;
            public SolidColorBrush BannerBorder;
            public SolidColorBrush PreviewBg;
            public SolidColorBrush InputBg;
            public SolidColorBrush InputBorder;
            public SolidColorBrush InputHoverBorder;
            public SolidColorBrush PressedBg;
            public SolidColorBrush SelectedNavBg;
            public SolidColorBrush NavHoverBg;
            public SolidColorBrush SwitchOff;
            public SolidColorBrush SwitchHover;
            public SolidColorBrush ChipNeutralBg;
            public SolidColorBrush ChipNeutralBorder;
            public SolidColorBrush ChipNeutralText;
            public SolidColorBrush ChipWarnBg;
            public SolidColorBrush ChipWarnBorder;
            public SolidColorBrush ChipWarnText;
            public SolidColorBrush Danger;
            public SolidColorBrush DangerBorder;
            public SolidColorBrush DangerHoverBg;
            public SolidColorBrush DangerSoftBg;
            public SolidColorBrush DangerSolidBg;
            public SolidColorBrush DangerSolidHover;
            public SolidColorBrush DangerSolidPressed;
            public SolidColorBrush Scrim;
            public SolidColorBrush ToastBg;
            public SolidColorBrush ToastText;
            public SolidColorBrush LogoA;
            public SolidColorBrush LogoB;
            public SolidColorBrush LogoC;

            public static SolidColorBrush Hex(string hex)
            {
                SolidColorBrush b = (SolidColorBrush)new BrushConverter().ConvertFromInvariantString(hex);
                b.Freeze();
                return b;
            }

            public static Palette Create(bool dark)
            {
                return Create(dark, Options.AccentTeal);
            }

            public static Palette Create(bool dark, int accentIndex)
            {
                Palette p = new Palette();
                if (!dark)
                {
                    p.Bg = Hex("#F4F6F9");
                    p.SideBg = Hex("#F9FAFC");
                    p.SideBorder = Hex("#E3E9F0");
                    p.CardBg = Hex("#FFFFFF");
                    p.CardBorder = Hex("#E0E7EF");
                    p.SoftBg = Hex("#F7F9FB");
                    p.SoftBorder = Hex("#E7EDF3");
                    p.TextPrimary = Hex("#182C44");
                    p.TextSecondary = Hex("#526578");
                    p.TextMuted = Hex("#7B8B9D");
                    p.Accent = Hex("#08796A");
                    p.AccentHover = Hex("#06695C");
                    p.AccentPressed = Hex("#055A4F");
                    p.AccentDeep = Hex("#075E54");
                    p.AccentSoft = Hex("#E3F3EF");
                    p.AccentSoftHover = Hex("#D2EBE4");
                    p.AccentSoftBorder = Hex("#BEE0D7");
                    p.Mint = Hex("#3FC1A5");
                    p.MintSoft = Hex("#E5F7F1");
                    p.MintBorder = Hex("#C3E8DB");
                    p.BannerBg = Hex("#E7F5F1");
                    p.BannerBorder = Hex("#C5E6DC");
                    p.PreviewBg = Hex("#EDF2F6");
                    p.InputBg = Hex("#FFFFFF");
                    p.InputBorder = Hex("#C9D5E0");
                    p.InputHoverBorder = Hex("#A9BACB");
                    p.PressedBg = Hex("#E8EEF4");
                    p.SelectedNavBg = Hex("#E4F3EF");
                    p.NavHoverBg = Hex("#EEF3F7");
                    p.SwitchOff = Hex("#C4D0DC");
                    p.SwitchHover = Hex("#B1C0CF");
                    p.ChipNeutralBg = Hex("#EEF2F6");
                    p.ChipNeutralBorder = Hex("#E0E7EF");
                    p.ChipNeutralText = Hex("#586B7E");
                    p.ChipWarnBg = Hex("#FBF2E4");
                    p.ChipWarnBorder = Hex("#F0DDC0");
                    p.ChipWarnText = Hex("#955A12");
                    p.Danger = Hex("#B93F38");
                    p.DangerBorder = Hex("#EAC7C4");
                    p.DangerHoverBg = Hex("#FBEFEE");
                    p.DangerSoftBg = Hex("#F7E3E1");
                    p.DangerSolidBg = Hex("#BE423B");
                    p.DangerSolidHover = Hex("#A83731");
                    p.DangerSolidPressed = Hex("#91302A");
                    p.Scrim = Hex("#8010243A");
                    p.ToastBg = Hex("#17293E");
                    p.ToastText = Hex("#FFFFFF");
                    p.LogoA = Hex("#B4C6D7");
                    p.LogoB = Hex("#809AB4");
                    p.LogoC = Hex("#4F6E8C");
                }
                else
                {
                    p.Bg = Hex("#10111E");
                    p.SideBg = Hex("#141523");
                    p.SideBorder = Hex("#292B40");
                    p.CardBg = Hex("#1A1C2E");
                    p.CardBorder = Hex("#303249");
                    p.SoftBg = Hex("#17192A");
                    p.SoftBorder = Hex("#32364E");
                    p.TextPrimary = Hex("#F5F5FF");
                    p.TextSecondary = Hex("#BBC0D8");
                    p.TextMuted = Hex("#A1A7C4");
                    p.Accent = Hex("#0C7C6E");
                    p.AccentHover = Hex("#0E7F70");
                    p.AccentPressed = Hex("#0A6A5E");
                    p.AccentDeep = Hex("#72DFC9");
                    p.AccentSoft = Hex("#153A35");
                    p.AccentSoftHover = Hex("#1A4640");
                    p.AccentSoftBorder = Hex("#24564E");
                    p.Mint = Hex("#4FD0B6");
                    p.MintSoft = Hex("#14332E");
                    p.MintBorder = Hex("#23514A");
                    p.BannerBg = Hex("#132E2A");
                    p.BannerBorder = Hex("#245049");
                    p.PreviewBg = Hex("#10111E");
                    p.InputBg = Hex("#111322");
                    p.InputBorder = Hex("#393C55");
                    p.InputHoverBorder = Hex("#3F5468");
                    p.PressedBg = Hex("#10111E");
                    p.SelectedNavBg = Hex("#153A35");
                    p.NavHoverBg = Hex("#22243B");
                    p.SwitchOff = Hex("#3B4857");
                    p.SwitchHover = Hex("#4A5A6C");
                    p.ChipNeutralBg = Hex("#202C38");
                    p.ChipNeutralBorder = Hex("#2B3A49");
                    p.ChipNeutralText = Hex("#BBC0D8");
                    p.ChipWarnBg = Hex("#342A1A");
                    p.ChipWarnBorder = Hex("#594626");
                    p.ChipWarnText = Hex("#F0B45C");
                    p.Danger = Hex("#E88A82");
                    p.DangerBorder = Hex("#5A3336");
                    p.DangerHoverBg = Hex("#3A2224");
                    p.DangerSoftBg = Hex("#2E1E20");
                    p.DangerSolidBg = Hex("#C14B43");
                    p.DangerSolidHover = Hex("#D25B52");
                    p.DangerSolidPressed = Hex("#A93C35");
                    p.Scrim = Hex("#A6000000");
                    p.ToastBg = Hex("#24313F");
                    p.ToastText = Hex("#F5F5FF");
                    p.LogoA = Hex("#3A5169");
                    p.LogoB = Hex("#566F8B");
                    p.LogoC = Hex("#738FAB");
                }
                ApplyAccent(p, dark, Options.NormalizeAccent(accentIndex));
                if (dark && accentIndex==Options.AccentViolet)
                {
                    p.AccentDeep=Hex("#BAB4FF"); p.AccentSoft=Hex("#282742");
                    p.SelectedNavBg=Hex("#2A294B"); p.AccentSoftBorder=Hex("#514C82");
                    p.AccentSoftHover=Hex("#363257"); p.Mint=Hex("#73E1CA");
                    p.MintSoft=Hex("#173435"); p.MintBorder=Hex("#22504E");
                    p.BannerBg=Hex("#211F39"); p.BannerBorder=Hex("#39355E");
                }
                return p;
            }

            private static void ApplyAccent(Palette p, bool dark, int accent)
            {
                if (accent == Options.AccentTeal)
                {
                    return;
                }
                if (!dark)
                {
                    switch (accent)
                    {
                        case Options.AccentIndigo:
                            p.Accent = Hex("#4338CA");
                            p.AccentHover = Hex("#3730A3");
                            p.AccentPressed = Hex("#312E81");
                            p.AccentDeep = Hex("#3730A3");
                            p.AccentSoft = Hex("#EEF0FF");
                            p.AccentSoftHover = Hex("#E0E4FF");
                            p.AccentSoftBorder = Hex("#C7CEFF");
                            p.Mint = Hex("#5B63D3");
                            p.MintSoft = Hex("#EEF0FF");
                            p.MintBorder = Hex("#C7CEFF");
                            p.BannerBg = Hex("#EEF0FF");
                            p.BannerBorder = Hex("#CDD3FF");
                            p.SelectedNavBg = Hex("#E9ECFF");
                            break;
                        case Options.AccentViolet:
                            p.Accent = Hex("#7C3AED");
                            p.AccentHover = Hex("#6D28D9");
                            p.AccentPressed = Hex("#5B21B6");
                            p.AccentDeep = Hex("#5B21B6");
                            p.AccentSoft = Hex("#F3ECFF");
                            p.AccentSoftHover = Hex("#E8DBFF");
                            p.AccentSoftBorder = Hex("#D6C2FF");
                            p.Mint = Hex("#8B5CF6");
                            p.MintSoft = Hex("#F3ECFF");
                            p.MintBorder = Hex("#D9C7FF");
                            p.BannerBg = Hex("#F4EEFF");
                            p.BannerBorder = Hex("#DCCBFF");
                            p.SelectedNavBg = Hex("#EEE4FF");
                            break;
                        case Options.AccentAmber:
                            p.Accent = Hex("#B45309");
                            p.AccentHover = Hex("#9A4508");
                            p.AccentPressed = Hex("#78350F");
                            p.AccentDeep = Hex("#92400E");
                            p.AccentSoft = Hex("#FFF4E3");
                            p.AccentSoftHover = Hex("#FFE9C7");
                            p.AccentSoftBorder = Hex("#F5D39A");
                            p.Mint = Hex("#B7791F");
                            p.MintSoft = Hex("#FFF4E3");
                            p.MintBorder = Hex("#F3D29B");
                            p.BannerBg = Hex("#FFF5E6");
                            p.BannerBorder = Hex("#F3D8A8");
                            p.SelectedNavBg = Hex("#FDF0DB");
                            break;
                        case Options.AccentRose:
                            p.Accent = Hex("#BE185D");
                            p.AccentHover = Hex("#9D174D");
                            p.AccentPressed = Hex("#831843");
                            p.AccentDeep = Hex("#9D174D");
                            p.AccentSoft = Hex("#FFEAF2");
                            p.AccentSoftHover = Hex("#FFD8E8");
                            p.AccentSoftBorder = Hex("#F5B8D1");
                            p.Mint = Hex("#D4528E");
                            p.MintSoft = Hex("#FFEAF2");
                            p.MintBorder = Hex("#F5BBD3");
                            p.BannerBg = Hex("#FFF0F6");
                            p.BannerBorder = Hex("#F5C6DA");
                            p.SelectedNavBg = Hex("#FDE4EF");
                            break;
                    }
                }
                else
                {
                    switch (accent)
                    {
                        case Options.AccentIndigo:
                            p.Accent = Hex("#4F46E5");
                            p.AccentHover = Hex("#5B52EA");
                            p.AccentPressed = Hex("#4338CA");
                            p.AccentDeep = Hex("#A5B4FC");
                            p.AccentSoft = Hex("#1E2145");
                            p.AccentSoftHover = Hex("#262A57");
                            p.AccentSoftBorder = Hex("#3A3F7A");
                            p.Mint = Hex("#818CF8");
                            p.MintSoft = Hex("#1C1F42");
                            p.MintBorder = Hex("#343A73");
                            p.BannerBg = Hex("#1B1E3D");
                            p.BannerBorder = Hex("#343A73");
                            p.SelectedNavBg = Hex("#1E2148");
                            break;
                        case Options.AccentViolet:
                            p.Accent = Hex("#6D28D9");
                            p.AccentHover = Hex("#7C3AED");
                            p.AccentPressed = Hex("#5B21B6");
                            p.AccentDeep = Hex("#C4B5FD");
                            p.AccentSoft = Hex("#2A1E45");
                            p.AccentSoftHover = Hex("#332555");
                            p.AccentSoftBorder = Hex("#4C3A78");
                            p.Mint = Hex("#B39BFA");
                            p.MintSoft = Hex("#241B3D");
                            p.MintBorder = Hex("#47386F");
                            p.BannerBg = Hex("#221938");
                            p.BannerBorder = Hex("#46376C");
                            p.SelectedNavBg = Hex("#2A1F45");
                            break;
                        case Options.AccentAmber:
                            p.Accent = Hex("#AD4E07");
                            p.AccentHover = Hex("#B95608");
                            p.AccentPressed = Hex("#92400E");
                            p.AccentDeep = Hex("#FCD34D");
                            p.AccentSoft = Hex("#3A2A14");
                            p.AccentSoftHover = Hex("#46331A");
                            p.AccentSoftBorder = Hex("#664A22");
                            p.Mint = Hex("#F4B44E");
                            p.MintSoft = Hex("#352612");
                            p.MintBorder = Hex("#5B4320");
                            p.BannerBg = Hex("#302410");
                            p.BannerBorder = Hex("#5A4320");
                            p.SelectedNavBg = Hex("#352713");
                            break;
                        case Options.AccentRose:
                            p.Accent = Hex("#BE185D");
                            p.AccentHover = Hex("#D42A6E");
                            p.AccentPressed = Hex("#9D174D");
                            p.AccentDeep = Hex("#F9A8D4");
                            p.AccentSoft = Hex("#3B1D2C");
                            p.AccentSoftHover = Hex("#482436");
                            p.AccentSoftBorder = Hex("#6E3A55");
                            p.Mint = Hex("#F472B6");
                            p.MintSoft = Hex("#331725");
                            p.MintBorder = Hex("#5D3047");
                            p.BannerBg = Hex("#2E1721");
                            p.BannerBorder = Hex("#5A2E42");
                            p.SelectedNavBg = Hex("#35202C");
                            break;
                    }
                }
            }
        }

        private readonly Controller _ctl;
        private readonly PreviewIcons _icons;
        private bool _dark;
        private int _accent;
        private Palette _c;
        private readonly FontFamily _font = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
        private readonly Dictionary<ButtonKind, Style> _buttonStyles = new Dictionary<ButtonKind, Style>();
        private Style _switchStyle;
        private Style _textBoxStyle;
        private Style _comboBoxStyle;

        private Grid _rootGrid;
        private Grid _shellGrid;
        private Border _sidebar;
        private Border[] _navItems;
        private Border[] _navBars;
        private TextBlock[] _navTexts;
        private Canvas[] _navIcons;
        private TextBlock _statusText;
        private Border _demoBadge;
        private TextBlock _titleText;
        private TextBlock _subtitleText;
        private TextBlock _pageIndexText;
        private ScrollViewer _contentScroll;
        private StackPanel[] _pages;
        private StackPanel _ovPanel;
        private StackPanel _hiPanel;
        private StackPanel _moPanel;
        private StackPanel _setPanel;
        
        private Border _toast;
        private TextBlock _toastText;
        private DispatcherTimer _toastTimer;
        private Grid _overlay;
        private TextBlock _dialogTitle;
        private TextBlock _dialogMessage;
        private Button _dialogOk;
        private Button _dialogCancel;
        private Action _dialogAction;
        private Action _dialogAfterClose;
        private bool _exiting;
        private int _page;
        private bool _loadingSettings;
        private bool _settingsDirty;
        private DispatcherTimer _editDelay;
        private bool _pendingChoice;
        private bool _committing;
        private TextBlock _saveHint;
        private CheckBox _startupSwitch;
        private CheckBox _pauseSwitch;
        private TextBox _pollBox;
        private TextBox _stableBox;
        private TextBox _hotkeyBox;
        private ComboBox _motionCombo;
        private AliasOptions _alias = new AliasOptions();
        private CommandAlias _aliasStore;
        private CheckBox _commandSwitch, _instantSwitch;
        private TextBox _commandName, _undoName, _saveName;
        private TextBlock _commandHint;
        private WrapPanel _restoreExamples, _undoExamples, _saveExamples;
        private ComboBox _appearanceCombo;
        private ComboBox _accentCombo;
        private bool _previewShowAll;
        private string _previewScreenId = "";
        private Window _largePreviewWindow, _motionWindow;

        public MainWindow(Controller ctl)
        {
            _ctl = ctl;
            if (ctl != null && !ctl.Demo)
            {
                _icons = new PreviewIcons(Dispatcher);
                IsVisibleChanged += delegate { _icons.Request(IsVisible ? _ctl.Live : null); };
                _aliasStore = new CommandAlias(System.Reflection.Assembly.GetExecutingAssembly().Location);
                try { _alias = _aliasStore.Load(); }
                catch (Exception ex) { ctl.Status = ex.Message; }
            }
            ResolveAppearance(ctl, out _dark, out _accent);
            _c = Palette.Create(_dark, _accent);
            InitializeWindow();
            BuildStyles();
            BuildRoot();
            ShowPage(0);
            if (ctl != null && !ctl.Demo)
            {
                ctl.Changed += RefreshWhenVisible;
                Closed += delegate { ctl.Changed -= RefreshWhenVisible; };
            }
        }

        private void RefreshWhenVisible()
        {
            if (IsVisible) RefreshData();
        }

        internal bool IsDarkTheme
        {
            get { return _dark; }
        }

        internal int AccentIndex
        {
            get { return _accent; }
        }

        internal Palette ThemePalette
        {
            get { return _c; }
        }

        private static void ResolveAppearance(Controller ctl, out bool dark, out int accent)
        {
            Options opt = (ctl != null && ctl.Data != null) ? ctl.Data.Settings : null;
            int appearance = opt != null ? Options.NormalizeAppearance(opt.Appearance) : Options.AppearanceSystem;
            accent = opt != null ? Options.NormalizeAccent(opt.Accent) : Options.AccentTeal;
            if (appearance == Options.AppearanceDark)
            {
                dark = true;
            }
            else if (appearance == Options.AppearanceLight)
            {
                dark = false;
            }
            else
            {
                dark = DetectDarkTheme();
            }
        }

        public void RefreshData()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RefreshData));
                return;
            }
            try
            {
                RefreshDataCore(false);
            }
            catch (Exception ex)
            {
                if (_statusText != null)
                {
                    _statusText.Text = "界面刷新出错。" + ErrorMessage(ex);
                    _statusText.ToolTip = _statusText.Text;
                }
            }
        }

        public void ShowPage(int index)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(delegate { ShowPage(index); }));
                return;
            }
            if (_pages == null) return;
            if (index < 0) index = 0;
            if (index > 3) index = 3;
            if (_page==3 && _settingsDirty) CommitSettings(true);
            if (_page==3) SaveAlias();
            _page = index;
            if (_overlay != null && _overlay.Visibility == Visibility.Visible)
            {
                HideDialog();
            }
            UpdateHeader();
            UpdateNavVisuals();
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visibility = (i == _page) ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_page == 3)
            {
                _settingsDirty = false;
                ApplySettingsToUi();
            }
            try
            {
                RefreshDataCore(true);
            }
            catch (Exception ex)
            {
                if (_statusText != null)
                {
                    _statusText.Text = "界面刷新出错。" + ErrorMessage(ex);
                    _statusText.ToolTip = _statusText.Text;
                }
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            bool shuttingDown = Application.Current != null && Application.Current.Dispatcher != null && Application.Current.Dispatcher.HasShutdownStarted;
            if (!_exiting && !shuttingDown)
            {
                CommitSettings(true);
                SaveAlias();
                if (_motionWindow != null) _motionWindow.Close();
                e.Cancel = true;
                Hide();
            }
            base.OnClosing(e);
        }

        private static bool DetectDarkTheme()
        {
            try
            {
                object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                if (value is int)
                {
                    return ((int)value) == 0;
                }
            }
            catch
            {
            }
            return false;
        }

        private void InitializeWindow()
        {
            Title = "归位";
            FontFamily = _font;
            FontSize = 13;
            Background = _c.Bg;
            Foreground = _c.TextPrimary;
            MinWidth = 740;
            MinHeight = 500;
            Width = Math.Min(1200,Math.Max(740,SystemParameters.WorkArea.Width-40));
            double maxHeight = SystemParameters.WorkArea.Height - 40;
            if (maxHeight < 300) maxHeight = 300;
            Height = Math.Min(800, maxHeight);
            if (MinHeight > Height) MinHeight = Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            PreviewKeyDown += OnWindowPreviewKeyDown;
        }

        private void BuildStyles()
        {
            foreach (ButtonKind kind in Enum.GetValues(typeof(ButtonKind)))
            {
                _buttonStyles[kind] = CreateButtonStyle(kind);
            }
            _switchStyle = CreateSwitchStyle();
            _textBoxStyle = CreateTextBoxStyle();
            _comboBoxStyle = CreateComboBoxStyle();
        }

        private Style CreateButtonStyle(ButtonKind kind)
        {
            Brush bg;
            Brush border;
            Brush fg;
            Brush hoverBg;
            Brush hoverBorder;
            Brush pressBg;
            Brush pressBorder;
            switch (kind)
            {
                case ButtonKind.Primary:
                    bg = _c.Accent;
                    border = _c.Accent;
                    fg = Brushes.White;
                    hoverBg = _c.AccentHover;
                    hoverBorder = _c.AccentHover;
                    pressBg = _c.AccentPressed;
                    pressBorder = _c.AccentPressed;
                    if (_dark && _accent==Options.AccentViolet) {
                        bg=border=_c.AccentDeep; fg=_c.Bg;
                        hoverBg=hoverBorder=Palette.Hex("#CEC9FF"); pressBg=pressBorder=Palette.Hex("#9B92EB");
                    }
                    break;
                case ButtonKind.AccentOutline:
                    bg = _c.CardBg;
                    border = _c.Accent;
                    fg = _c.AccentDeep;
                    hoverBg = _c.AccentSoft;
                    hoverBorder = _c.Accent;
                    pressBg = _c.AccentSoftHover;
                    pressBorder = _c.Accent;
                    break;
                case ButtonKind.Secondary:
                    bg = _c.CardBg;
                    border = _c.InputBorder;
                    fg = _c.TextPrimary;
                    hoverBg = _c.SoftBg;
                    hoverBorder = _c.InputHoverBorder;
                    pressBg = _c.PressedBg;
                    pressBorder = _c.InputHoverBorder;
                    break;
                case ButtonKind.Ghost:
                    bg = Brushes.Transparent;
                    border = Brushes.Transparent;
                    fg = _c.TextSecondary;
                    hoverBg = _c.NavHoverBg;
                    hoverBorder = Brushes.Transparent;
                    pressBg = _c.PressedBg;
                    pressBorder = Brushes.Transparent;
                    break;
                case ButtonKind.Danger:
                    bg = _c.CardBg;
                    border = _c.DangerBorder;
                    fg = _c.Danger;
                    hoverBg = _c.DangerHoverBg;
                    hoverBorder = _c.Danger;
                    pressBg = _c.DangerSoftBg;
                    pressBorder = _c.Danger;
                    break;
                default:
                    bg = _c.DangerSolidBg;
                    border = _c.DangerSolidBg;
                    fg = Brushes.White;
                    hoverBg = _c.DangerSolidHover;
                    hoverBorder = _c.DangerSolidHover;
                    pressBg = _c.DangerSolidPressed;
                    pressBorder = _c.DangerSolidPressed;
                    break;
            }

            Style s = new Style(typeof(Button));
            s.Setters.Add(new Setter(Control.BackgroundProperty, bg));
            s.Setters.Add(new Setter(Control.BorderBrushProperty, border));
            s.Setters.Add(new Setter(Control.ForegroundProperty, fg));
            s.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bd.SetValue(Border.SnapsToDevicePixelsProperty, true);
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.MarginProperty, new Thickness(0));
            cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
            bd.AppendChild(cp);
            template.VisualTree = bd;
            s.Setters.Add(new Setter(Control.TemplateProperty, template));

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.BackgroundProperty, hoverBg));
            hover.Setters.Add(new Setter(Control.BorderBrushProperty, hoverBorder));
            s.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(Control.BackgroundProperty, pressBg));
            pressed.Setters.Add(new Setter(Control.BorderBrushProperty, pressBorder));
            s.Triggers.Add(pressed);

            Trigger disabled = new Trigger();
            disabled.Property = UIElement.IsEnabledProperty;
            disabled.Value = false;
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
            s.Triggers.Add(disabled);

            return s;
        }

        private Style CreateSwitchStyle()
        {
            Style s = new Style(typeof(CheckBox));
            s.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            root.SetValue(FrameworkElement.WidthProperty, 44.0);
            root.SetValue(FrameworkElement.HeightProperty, 24.0);
            root.SetValue(Panel.BackgroundProperty, Brushes.Transparent);

            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border));
            track.Name = "track";
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            track.SetValue(Border.BackgroundProperty, _c.SwitchOff);
            track.SetValue(Border.BorderThicknessProperty, new Thickness(0));

            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Border));
            thumb.Name = "thumb";
            thumb.SetValue(FrameworkElement.WidthProperty, 18.0);
            thumb.SetValue(FrameworkElement.HeightProperty, 18.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            thumb.SetValue(Border.BackgroundProperty, Brushes.White);
            thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 0, 0));

            root.AppendChild(track);
            root.AppendChild(thumb);
            template.VisualTree = root;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Border.BackgroundProperty, _c.SwitchHover, "track"));
            template.Triggers.Add(hover);

            Trigger check = new Trigger();
            check.Property = ToggleButton.IsCheckedProperty;
            check.Value = true;
            check.Setters.Add(new Setter(Border.BackgroundProperty, _c.Accent, "track"));
            check.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(23, 0, 0, 0), "thumb"));
            template.Triggers.Add(check);

            Trigger disabled = new Trigger();
            disabled.Property = UIElement.IsEnabledProperty;
            disabled.Value = false;
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
            template.Triggers.Add(disabled);

            s.Setters.Add(new Setter(Control.TemplateProperty, template));
            return s;
        }

        private Style CreateTextBoxStyle()
        {
            Style s = new Style(typeof(TextBox));
            s.Setters.Add(new Setter(Control.BackgroundProperty, _c.InputBg));
            s.Setters.Add(new Setter(Control.ForegroundProperty, _c.TextPrimary));
            s.Setters.Add(new Setter(Control.BorderBrushProperty, _c.InputBorder));
            s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            s.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            s.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            s.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, _c.TextPrimary));
            s.Setters.Add(new Setter(TextBoxBase.SelectionBrushProperty, _c.Accent));
            s.Setters.Add(new Setter(TextBoxBase.SelectionOpacityProperty, 0.28));

            ControlTemplate template = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bd.SetValue(Border.SnapsToDevicePixelsProperty, true);
            FrameworkElementFactory sv = new FrameworkElementFactory(typeof(ScrollViewer));
            sv.Name = "PART_ContentHost";
            sv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            sv.SetValue(FrameworkElement.FocusableProperty, false);
            sv.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(sv);
            template.VisualTree = bd;
            s.Setters.Add(new Setter(Control.TemplateProperty, template));

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.BorderBrushProperty, _c.InputHoverBorder));
            s.Triggers.Add(hover);

            Trigger focus = new Trigger();
            focus.Property = UIElement.IsKeyboardFocusWithinProperty;
            focus.Value = true;
            focus.Setters.Add(new Setter(Control.BorderBrushProperty, _c.Accent));
            s.Triggers.Add(focus);

            return s;
        }

        private Style CreateComboBoxStyle()
        {
            Style s = new Style(typeof(ComboBox));
            s.Setters.Add(new Setter(Control.BackgroundProperty, _c.InputBg));
            s.Setters.Add(new Setter(Control.ForegroundProperty, _c.TextPrimary));
            s.Setters.Add(new Setter(Control.BorderBrushProperty, _c.InputBorder));
            s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
            s.Setters.Add(new Setter(Control.FontFamilyProperty, _font));
            s.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
            s.Setters.Add(new Setter(Control.MinHeightProperty, 36.0));
            s.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            s.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            // Native ComboBox chrome has a fixed light fill on several Windows themes.
            const string comboTemplate = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
  <Grid>
    <Border Name='box' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'/>
    <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' VerticalAlignment='Center' Margin='13,0,29,0' IsHitTestVisible='False'/>
    <Path Data='M0,0 L4,4 L8,0' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,13,0'/>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <Popup Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
      <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='9' Padding='4' Margin='0,3' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}'>
        <ScrollViewer MaxHeight='280' CanContentScroll='True'><ItemsPresenter/></ScrollViewer>
      </Border>
    </Popup>
  </Grid>
  <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate>";
            const string rowTemplate = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBoxItem'>
              <Border Name='row' Background='Transparent' Padding='10,7' CornerRadius='6'><ContentPresenter/></Border>
              <ControlTemplate.Triggers>
              <Trigger Property='IsSelected' Value='True'><Setter TargetName='row' Property='Background' Value='#387979F0'/></Trigger>
              <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='#528787EF'/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate>";
            var rowStyle=new Style(typeof(ComboBoxItem));
            rowStyle.Setters.Add(new Setter(Control.ForegroundProperty,_c.TextPrimary));
            rowStyle.Setters.Add(new Setter(Control.TemplateProperty,System.Windows.Markup.XamlReader.Parse(rowTemplate)));
            s.Setters.Add(new Setter(ItemsControl.ItemContainerStyleProperty,rowStyle));
            s.Setters.Add(new Setter(Control.TemplateProperty,System.Windows.Markup.XamlReader.Parse(comboTemplate)));
            return s;
        }

        private Button MakeButton(string text, ButtonKind kind, bool small, RoutedEventHandler onClick)
        {
            Button b = new Button();
            b.Content = text;
            b.FontFamily = _font;
            b.FontSize = small ? 13.0 : 14.0;
            b.FontWeight = FontWeights.SemiBold;
            b.Padding = small ? new Thickness(12, 5, 12, 5) : new Thickness(16, 8, 16, 8);
            b.MinHeight = small ? 34 : 42;
            b.BorderThickness = new Thickness(1);
            b.FocusVisualStyle = null;
            b.Cursor = Cursors.Hand;
            b.Style = _buttonStyles[kind];
            if (onClick != null) b.Click += onClick;
            return b;
        }

        private CheckBox MakeSwitch(bool initial, RoutedEventHandler onClick)
        {
            CheckBox cb = new CheckBox();
            cb.IsChecked = initial;
            cb.Style = _switchStyle;
            cb.Cursor = Cursors.Hand;
            cb.VerticalAlignment = VerticalAlignment.Center;
            cb.HorizontalAlignment = HorizontalAlignment.Right;
            cb.FocusVisualStyle = null;
            if (onClick != null) cb.Click += onClick;
            return cb;
        }

        private TextBox MakeTextBox(string text, double width, bool center, TextChangedEventHandler onChanged)
        {
            TextBox tb = new TextBox();
            tb.Text = text;
            tb.Width = width;
            tb.MinHeight = 36;
            tb.FontFamily = _font;
            tb.FontSize = 13;
            tb.Style = _textBoxStyle;
            tb.MaxLength = 48;
            if (center) tb.TextAlignment = TextAlignment.Center;
            if (onChanged != null) {
                tb.TextChanged += onChanged;
                tb.LostKeyboardFocus += delegate { if(_settingsDirty)CommitSettings(true); };
                tb.KeyDown += delegate(object sender,KeyEventArgs e) {
                    if(e.Key==Key.Enter){CommitSettings(true);e.Handled=true;}
                };
            }
            return tb;
        }

        // Window construction

        private void BuildRoot()
        {
            _rootGrid = new Grid();

            _shellGrid = new Grid();
            _shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(204) });
            _shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border side = BuildSidebar();
            Grid.SetColumn(side, 0);
            _shellGrid.Children.Add(side);

            Grid main = new Grid();
            Grid.SetColumn(main, 1);
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid header = new Grid();
            
            header.Margin = new Thickness(34, 46, 34, 5);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titles = new StackPanel();
            _titleText = MakeText("概览", 27, _c.TextPrimary, FontWeights.Bold, 0);
            _subtitleText = MakeText("", 12.5, _c.TextSecondary, FontWeights.Normal, 19);
            _subtitleText.Margin = new Thickness(0, 5, 0, 0);
            _subtitleText.TextWrapping = TextWrapping.Wrap;
            titles.Children.Add(_titleText);
            titles.Children.Add(_subtitleText);
            header.Children.Add(titles);

            _pageIndexText = MakeText("01 / 04", 11.5, _c.TextMuted, FontWeights.Normal, 0);
            _pageIndexText.Margin = new Thickness(14, 10, 0, 0);
            _pageIndexText.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(_pageIndexText, 1);
            _pageIndexText.Visibility=Visibility.Collapsed;
            header.Children.Add(_pageIndexText);
            main.Children.Add(header);

            _contentScroll = new ScrollViewer();
            const string scrollStyle=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
                <Setter Property='Width' Value='12'/><Setter Property='Template'><Setter.Value>
                <ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='3,2' CornerRadius='3' Background='#77838CA8'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
                </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
            _contentScroll.Resources[typeof(ScrollBar)] = System.Windows.Markup.XamlReader.Parse(scrollStyle);
            _contentScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _contentScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _contentScroll.Padding = new Thickness(34, 8, 34, 16);
            _contentScroll.Focusable = false;
            _contentScroll.CanContentScroll = false;

            Grid pagesHost = new Grid();
            _pages = new StackPanel[4];
            for (int i = 0; i < 4; i++)
            {
                _pages[i] = new StackPanel();
                _pages[i].Visibility = Visibility.Collapsed;
                pagesHost.Children.Add(_pages[i]);
            }
            _contentScroll.Content = pagesHost;
            Grid.SetRow(_contentScroll, 1);
            main.Children.Add(_contentScroll);

            _shellGrid.Children.Add(main);
            _rootGrid.Children.Add(_shellGrid);

            Grid toastHost = new Grid();
            toastHost.VerticalAlignment = VerticalAlignment.Bottom;
            toastHost.HorizontalAlignment = HorizontalAlignment.Center;
            toastHost.Margin = new Thickness(0, 0, 0, 24);
            toastHost.IsHitTestVisible = false;
            _toast = new Border();
            _toast.Background = _c.ToastBg;
            _toast.CornerRadius = new CornerRadius(10);
            _toast.Padding = new Thickness(14, 9, 14, 9);
            _toast.Visibility = Visibility.Collapsed;
            _toastText = MakeText("", 12.5, _c.ToastText, FontWeights.SemiBold, 0);
            _toast.Child = _toastText;
            toastHost.Children.Add(_toast);
            _rootGrid.Children.Add(toastHost);

            _overlay = BuildOverlay();
            _rootGrid.Children.Add(_overlay);

            Content = Caption.Frame(this, _rootGrid, _c.Bg, _c.TextPrimary,true);

            _ovPanel = _pages[0];
            _hiPanel = _pages[1];
            _moPanel = _pages[2];
            _setPanel = _pages[3];
            BuildSettings();
        }

        private Border BuildSidebar()
        {
            Border side = new Border();
            side.Background = _c.SideBg;
            side.BorderBrush = _c.SideBorder;
            side.BorderThickness = new Thickness(0, 0, 1, 0);
            side.Padding = new Thickness(16, 28, 16, 22);

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            Emblem logo = new Emblem(42);
            logo.Margin=new Thickness(9,0,0,0);
            brand.Children.Add(logo);
            StackPanel brandText = new StackPanel();
            brandText.Margin = new Thickness(10, 0, 0, 0);
            brandText.VerticalAlignment = VerticalAlignment.Center;
            brandText.Children.Add(MakeText("归位", 23, _c.TextPrimary, FontWeights.Bold, 0));

            
            brand.Children.Add(brandText);
            g.Children.Add(brand);

            StackPanel nav = new StackPanel();
            nav.Margin = new Thickness(0, 26, 0, 0);
            

            string[] names = new string[] { "桌面", "历史记录", "显示器", "设置" };
            _navItems = new Border[4];
            _navBars = new Border[4];
            _navTexts = new TextBlock[4];
            _navIcons = new Canvas[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Border item = new Border();
                item.Height = 49;
                item.CornerRadius = new CornerRadius(10);
                item.Background = Brushes.Transparent;
                item.Margin = new Thickness(0, 0, 0, 4);
                item.Cursor = Cursors.Hand;

                Grid ig = new Grid();
                ig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
                ig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(51) });
                ig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border bar = new Border();
                bar.Width = 3;
                bar.Height = 18;
                bar.CornerRadius = new CornerRadius(1.5);
                bar.Background = Brushes.Transparent;
                bar.HorizontalAlignment = HorizontalAlignment.Left;
                bar.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(bar, 0);
                ig.Children.Add(bar);

                Canvas icon = CreateNavIcon(i, _c.TextMuted);
                icon.HorizontalAlignment = HorizontalAlignment.Center;
                icon.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(icon, 1);
                ig.Children.Add(icon);

                TextBlock label = MakeText(names[i], 15, _c.TextSecondary, FontWeights.Normal, 0);
                label.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(label, 2);
                ig.Children.Add(label);

                item.Child = ig;
                item.MouseEnter += delegate
                {
                    if (_page != idx) item.Background = _c.NavHoverBg;
                };
                item.MouseLeave += delegate
                {
                    if (_page != idx) item.Background = Brushes.Transparent;
                };
                item.MouseLeftButtonUp += delegate
                {
                    ShowPage(idx);
                };

                _navItems[i] = item;
                _navBars[i] = bar;
                _navTexts[i] = label;
                _navIcons[i] = icon;
                nav.Children.Add(item);
            }
            Grid.SetRow(nav, 1);
            g.Children.Add(nav);

            StackPanel bottom = new StackPanel();
            Border statusCard = new Border();
            statusCard.Background = _c.CardBg;
            statusCard.BorderBrush = _c.CardBorder;
            statusCard.BorderThickness = new Thickness(1);
            statusCard.CornerRadius = new CornerRadius(12);
            statusCard.Padding = new Thickness(12, 10, 12, 12);

            StackPanel ss = new StackPanel();
            Grid sh = new Grid();
            sh.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sh.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel shLeft = new StackPanel();
            shLeft.Orientation = Orientation.Horizontal;
            shLeft.VerticalAlignment = VerticalAlignment.Center;
            Ellipse dot = new Ellipse();
            dot.Width = 7;
            dot.Height = 7;
            dot.Fill = _c.Mint;
            dot.Margin = new Thickness(0, 0, 6, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            shLeft.Children.Add(dot);
            TextBlock statusLabel = MakeText("运行状态", 10.5, _c.TextMuted, FontWeights.SemiBold, 0);
            statusLabel.VerticalAlignment = VerticalAlignment.Center;
            shLeft.Children.Add(statusLabel);
            sh.Children.Add(shLeft);
            _demoBadge = MakeBadge("演示", BadgeKind.Mint);
            _demoBadge.Visibility = Visibility.Collapsed;
            Grid.SetColumn(_demoBadge, 1);
            sh.Children.Add(_demoBadge);
            ss.Children.Add(sh);

            _statusText = MakeText("就绪", 11.5, _c.TextPrimary, FontWeights.Normal, 17);
            _statusText.TextWrapping = TextWrapping.Wrap;
            _statusText.Margin = new Thickness(0, 7, 0, 0);
            _statusText.MaxHeight = 54;
            _statusText.TextTrimming = TextTrimming.CharacterEllipsis;
            ss.Children.Add(_statusText);
            statusCard.Child = ss;
            bottom.Children.Add(statusCard);

            TextBlock localNote = MakeText("本地运行 · 数据仅存于本机", 10, _c.TextMuted, FontWeights.Normal, 0);
            localNote.HorizontalAlignment = HorizontalAlignment.Center;
            localNote.Margin = new Thickness(0, 10, 0, 0);
            bottom.Children.Add(localNote);
            Grid.SetRow(bottom, 2);
            g.Children.Add(bottom);

            side.Child = g;
            _sidebar = side;
            return side;
        }

        private Canvas CreateNavIcon(int index, Brush brush)
        {
            Canvas c = new Canvas();
            c.Width = 18;
            c.Height = 18;
            c.Background = Brushes.Transparent;
            if (index == 0)
            {
                Path p = new Path();
                p.Data = Geometry.Parse("M2.5,2.5 H7.6 V7.6 H2.5 Z M10.4,2.5 H15.5 V7.6 H10.4 Z M2.5,10.4 H7.6 V15.5 H2.5 Z M10.4,10.4 H15.5 V15.5 H10.4 Z");
                p.Stroke = brush;
                p.StrokeThickness = 1.6;
                p.StrokeLineJoin = PenLineJoin.Round;
                p.StrokeStartLineCap = PenLineCap.Round;
                p.StrokeEndLineCap = PenLineCap.Round;
                c.Children.Add(p);
            }
            else if (index == 1)
            {
                Ellipse ring = new Ellipse();
                ring.Width = 14.4;
                ring.Height = 14.4;
                ring.Stroke = brush;
                ring.StrokeThickness = 1.6;
                Canvas.SetLeft(ring, 1.8);
                Canvas.SetTop(ring, 1.8);
                c.Children.Add(ring);

                Path p = new Path();
                p.Data = Geometry.Parse("M9,5.2 V9.2 L11.7,10.8");
                p.Stroke = brush;
                p.StrokeThickness = 1.6;
                p.StrokeLineJoin = PenLineJoin.Round;
                p.StrokeStartLineCap = PenLineCap.Round;
                p.StrokeEndLineCap = PenLineCap.Round;
                c.Children.Add(p);
            }
            else if (index == 2)
            {
                Path p = new Path();
                p.Data = Geometry.Parse("M1.8,3.2 H10.4 V9.6 H1.8 Z M6.1,9.6 V12.2 M3.7,12.2 H8.5 M11.6,6.4 H17.2 V12.8 H11.6 Z M14.4,12.8 V15.4 M12.7,15.4 H16.1");
                p.Stroke = brush;
                p.StrokeThickness = 1.55;
                p.StrokeLineJoin = PenLineJoin.Round;
                p.StrokeStartLineCap = PenLineCap.Round;
                p.StrokeEndLineCap = PenLineCap.Round;
                c.Children.Add(p);
            }
            else
            {
                Path lines = new Path();
                lines.Data = Geometry.Parse("M2,4.6 H16 M2,9 H16 M2,13.4 H16");
                lines.Stroke = brush;
                lines.StrokeThickness = 1.5;
                lines.StrokeStartLineCap = PenLineCap.Round;
                lines.StrokeEndLineCap = PenLineCap.Round;
                c.Children.Add(lines);

                Ellipse k1 = new Ellipse();
                k1.Width = 4;
                k1.Height = 4;
                k1.Fill = brush;
                Canvas.SetLeft(k1, 9.2);
                Canvas.SetTop(k1, 2.6);
                c.Children.Add(k1);

                Ellipse k2 = new Ellipse();
                k2.Width = 4;
                k2.Height = 4;
                k2.Fill = brush;
                Canvas.SetLeft(k2, 4.2);
                Canvas.SetTop(k2, 7);
                c.Children.Add(k2);

                Ellipse k3 = new Ellipse();
                k3.Width = 4;
                k3.Height = 4;
                k3.Fill = brush;
                Canvas.SetLeft(k3, 11.2);
                Canvas.SetTop(k3, 11.4);
                c.Children.Add(k3);
            }
            return c;
        }

        private static void PaintIcon(Canvas icon, Brush brush)
        {
            if (icon == null) return;
            foreach (UIElement u in icon.Children)
            {
                Path p = u as Path;
                if (p != null)
                {
                    if (p.Stroke != null) p.Stroke = brush;
                    if (p.Fill != null) p.Fill = brush;
                }
                Ellipse e = u as Ellipse;
                if (e != null)
                {
                    if (e.Stroke != null) e.Stroke = brush;
                    if (e.Fill != null) e.Fill = brush;
                }
            }
        }

        private Grid BuildOverlay()
        {
            Grid ov = new Grid();
            ov.Background = _c.Scrim;
            ov.Visibility = Visibility.Collapsed;

            Border card = new Border();
            card.Width = 408;
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Background = _c.CardBg;
            card.BorderBrush = _c.CardBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(16);
            card.Padding = new Thickness(22, 20, 22, 20);

            StackPanel sp = new StackPanel();
            _dialogTitle = MakeText("", 16, _c.TextPrimary, FontWeights.Bold, 0);
            _dialogTitle.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(_dialogTitle);
            _dialogMessage = MakeText("", 12.5, _c.TextSecondary, FontWeights.Normal, 20);
            _dialogMessage.TextWrapping = TextWrapping.Wrap;
            _dialogMessage.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(_dialogMessage);

            StackPanel btns = new StackPanel();
            btns.Orientation = Orientation.Horizontal;
            btns.HorizontalAlignment = HorizontalAlignment.Right;
            btns.Margin = new Thickness(0, 18, 0, 0);
            _dialogCancel = MakeButton("取消", ButtonKind.Secondary, false, OnDialogCancelClick);
            _dialogOk = MakeButton("确认", ButtonKind.Primary, false, OnDialogOkClick);
            _dialogOk.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(_dialogCancel);
            btns.Children.Add(_dialogOk);
            sp.Children.Add(btns);

            card.Child = sp;
            ov.Children.Add(card);
            return ov;
        }

        // Style helpers

        private TextBlock MakeText(string text, double size, Brush fg, FontWeight weight, double lineHeight)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = size;
            t.Foreground = fg;
            t.FontFamily = _font;
            t.FontWeight = weight;
            if (lineHeight > 0)
            {
                t.LineHeight = lineHeight;
                t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            }
            return t;
        }

        private Border MakeCard(UIElement child, Thickness padding, double radius, double marginBottom)
        {
            Border b = new Border();
            b.Background = _c.CardBg;
            b.BorderBrush = _c.CardBorder;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(radius);
            b.Padding = padding;
            b.Margin = new Thickness(0, 0, 0, marginBottom);
            if (child != null) b.Child = child;
            return b;
        }

        private Border MakeSeparator()
        {
            Border b = new Border();
            b.Height = 1;
            b.Background = _c.SoftBorder;
            return b;
        }

        private Border MakeBadge(string text, BadgeKind kind)
        {
            Brush bg;
            Brush border;
            Brush fg;
            switch (kind)
            {
                case BadgeKind.Accent:
                    bg = _c.AccentSoft;
                    border = _c.AccentSoftBorder;
                    fg = _c.AccentDeep;
                    break;
                case BadgeKind.Mint:
                    bg = _c.MintSoft;
                    border = _c.MintBorder;
                    fg = _c.AccentDeep;
                    break;
                case BadgeKind.Warn:
                    bg = _c.ChipWarnBg;
                    border = _c.ChipWarnBorder;
                    fg = _c.ChipWarnText;
                    break;
                case BadgeKind.Danger:
                    bg = _c.DangerHoverBg;
                    border = _c.DangerBorder;
                    fg = _c.Danger;
                    break;
                default:
                    bg = _c.ChipNeutralBg;
                    border = _c.ChipNeutralBorder;
                    fg = _c.ChipNeutralText;
                    break;
            }
            Border b = new Border();
            b.CornerRadius = new CornerRadius(7);
            b.Background = bg;
            b.BorderBrush = border;
            b.BorderThickness = new Thickness(1);
            b.Padding = new Thickness(8, 2, 8, 2);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Child = MakeText(text, 10.5, fg, FontWeights.SemiBold, 0);
            return b;
        }

        private FrameworkElement MakeGlyph(string geometry, double size, Brush brush, double thickness)
        {
            Canvas canvas = new Canvas();
            canvas.Width = 24;
            canvas.Height = 24;
            Path p = new Path();
            p.Data = Geometry.Parse(geometry);
            p.Stroke = brush;
            p.StrokeThickness = thickness;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            canvas.Children.Add(p);
            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Child = canvas;
            vb.Stretch = Stretch.Uniform;
            vb.HorizontalAlignment = HorizontalAlignment.Center;
            vb.VerticalAlignment = VerticalAlignment.Center;
            return vb;
        }

        private static void AttachRoundedClip(FrameworkElement element, double radius)
        {
            element.SizeChanged += delegate(object sender, SizeChangedEventArgs e)
            {
                if (e.NewSize.Width > 0 && e.NewSize.Height > 0)
                {
                    element.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), radius, radius);
                }
            };
        }

        private FrameworkElement BuildLayoutPreview(Layout data, double height, double radius)
        {
            return BuildLayoutPreview(data, height, radius, null, false);
        }

        private FrameworkElement BuildLayoutPreview(Layout data, double height, double radius,
            string focusScreenId, bool showScreenLabels)
        {
            Border frame = new Border();
            frame.CornerRadius = new CornerRadius(radius);
            frame.Background = _c.PreviewBg;
            frame.BorderBrush = _c.SoftBorder;
            frame.BorderThickness = new Thickness(1);
            frame.Height = height;
            frame.HorizontalAlignment = HorizontalAlignment.Stretch;
            frame.ClipToBounds = true;

            List<Display> validScreens = LayoutView.ValidScreens(data);
            bool hasScreens = validScreens.Count > 0;
            if (hasScreens)
            {
                LayoutView view = new LayoutView(data, _dark, focusScreenId, showScreenLabels);
                view.UseIcons(_icons);
                view.Height = height - 2;
                view.HorizontalAlignment = HorizontalAlignment.Stretch;
                view.VerticalAlignment = VerticalAlignment.Center;
                AttachRoundedClip(view, Math.Max(0, radius - 1));
                frame.Child = view;
            }
            else
            {
                StackPanel empty = new StackPanel();
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.VerticalAlignment = VerticalAlignment.Center;
                Border iconCircle = new Border();
                iconCircle.Width = 46;
                iconCircle.Height = 46;
                iconCircle.CornerRadius = new CornerRadius(23);
                iconCircle.Background = _c.AccentSoft;
                iconCircle.HorizontalAlignment = HorizontalAlignment.Center;
                iconCircle.Child = MakeGlyph("M2.8,4.5 H14.2 V12.6 H2.8 Z M8.5,12.6 V16.2 M5.3,16.2 H11.7 M16.2,8.2 H21.2 V15.4 H16.2 Z M18.7,15.4 V18.6 M17,18.6 H20.4", 24, _c.AccentDeep, 1.7);
                empty.Children.Add(iconCircle);
                TextBlock t1 = MakeText("尚未读取当前桌面布局", 12.5, _c.TextSecondary, FontWeights.SemiBold, 0);
                t1.HorizontalAlignment = HorizontalAlignment.Center;
                t1.Margin = new Thickness(0, 10, 0, 0);
                empty.Children.Add(t1);
                TextBlock t2 = MakeText("点击「刷新」重新读取当前桌面图标位置，不会移动图标", 11, _c.TextMuted, FontWeights.Normal, 0);
                t2.HorizontalAlignment = HorizontalAlignment.Center;
                t2.Margin = new Thickness(0, 4, 0, 0);
                empty.Children.Add(t2);
                frame.Child = empty;
            }
            return frame;
        }

        private static Display FindDisplay(List<Display> screens, string screenId)
        {
            if (screens == null)
            {
                return null;
            }
            for (int i = 0; i < screens.Count; i++)
            {
                Display d = screens[i];
                if (d != null && string.Equals(d.Id ?? "", screenId ?? "", StringComparison.Ordinal))
                {
                    return d;
                }
            }
            return null;
        }

        private string ResolvePreviewFocus(Layout live, List<Display> screens)
        {
            if (screens == null || screens.Count == 0)
            {
                _previewScreenId = "";
                return "";
            }
            if (!string.IsNullOrEmpty(_previewScreenId))
            {
                Display found = FindDisplay(screens, _previewScreenId);
                if (found != null)
                {
                    return found.Id ?? "";
                }
                _previewScreenId = "";
            }
            string fallback = LayoutView.DefaultFocusScreenId(live);
            return fallback ?? "";
        }

        private void OnEnlargePreviewClick(object sender, RoutedEventArgs e)
        {
            if (_ctl == null)
            {
                return;
            }
            if (_largePreviewWindow != null)
            {
                try
                {
                    _largePreviewWindow.Activate();
                    return;
                }
                catch (Exception)
                {
                    _largePreviewWindow = null;
                }
            }
            List<Display> screens = LayoutView.ValidScreens(_ctl.Live);
            string focusId = ResolvePreviewFocus(_ctl.Live, screens);
            bool showAll = _previewShowAll || screens.Count == 0;
            Window window = CreateLargePreviewWindow(showAll, focusId);
            _largePreviewWindow = window;
            window.Closed += delegate
            {
                if (object.ReferenceEquals(_largePreviewWindow, window))
                {
                    _largePreviewWindow = null;
                }
            };
            if (IsVisible)
            {
                try
                {
                    window.Owner = this;
                }
                catch (Exception)
                {
                }
            }
            window.Show();
        }

        public Window CreateLargePreviewWindow(bool initialShowAll, string initialFocusId)
        {
            Layout live = _ctl != null ? _ctl.Live : null;
            List<Display> screens = LayoutView.ValidScreens(live);
            bool currentAll = screens.Count == 0 || initialShowAll;
            string currentId = initialFocusId ?? "";
            if (!currentAll && FindDisplay(screens, currentId) == null)
            {
                currentId = LayoutView.DefaultFocusScreenId(live);
            }

            Window window = new Window();
            window.Title = "桌面预览 - 归位";
            window.FontFamily = _font;
            window.FontSize = 13;
            window.Background = _c.Bg;
            window.Foreground = _c.TextPrimary;
            window.MinWidth = 640;
            window.MinHeight = 420;
            double workW = SystemParameters.WorkArea.Width;
            double workH = SystemParameters.WorkArea.Height;
            double w = Math.Min(1320.0, Math.Max(760.0, workW - 80.0));
            double h = Math.Min(900.0, Math.Max(520.0, workH - 80.0));
            if (workW > 0 && w > workW) w = Math.Max(480.0, workW);
            if (workH > 0 && h > workH) h = Math.Max(360.0, workH);
            window.Width = w;
            window.Height = h;
            window.ResizeMode = ResizeMode.CanResize;
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.UseLayoutRounding = true;
            window.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);

            Grid root = new Grid();
            root.Background = _c.Bg;
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid bar = new Grid();
            bar.Margin = new Thickness(16, 14, 16, 10);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            WrapPanel tabs = new WrapPanel();
            tabs.Margin = new Thickness(0, 0, 0, -6);
            TextBlock info = MakeText("", 11.5, _c.TextMuted, FontWeights.Normal, 0);
            info.Margin = new Thickness(0, 6, 0, 0);
            info.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(tabs);
            left.Children.Add(info);
            Grid.SetColumn(left, 0);
            bar.Children.Add(left);

            Button maximize = MakeButton("最大化", ButtonKind.Secondary, true, null);
            maximize.VerticalAlignment = VerticalAlignment.Top;
            maximize.Margin = new Thickness(10, 0, 0, 0);
            maximize.ToolTip = "最大化或还原预览窗口。";
            maximize.Click += delegate
            {
                if (window.WindowState == WindowState.Maximized)
                {
                    window.WindowState = WindowState.Normal;
                }
                else
                {
                    window.WindowState = WindowState.Maximized;
                }
            };
            window.StateChanged += delegate
            {
                maximize.Content = window.WindowState == WindowState.Maximized ? "还原" : "最大化";
            };
            Grid.SetColumn(maximize, 1);
            bar.Children.Add(maximize);
            root.Children.Add(bar);

            Border frame = new Border();
            frame.CornerRadius = new CornerRadius(12);
            frame.Background = _c.PreviewBg;
            frame.BorderBrush = _c.SoftBorder;
            frame.BorderThickness = new Thickness(1);
            frame.Margin = new Thickness(16, 0, 16, 16);
            frame.ClipToBounds = true;
            Grid.SetRow(frame, 1);
            root.Children.Add(frame);

            Action updateView = null;
            updateView = delegate
            {
                tabs.Children.Clear();
                if (screens.Count == 0)
                {
                    TextBlock empty = MakeText("尚未读取当前桌面布局。", 12.5, _c.TextSecondary, FontWeights.Normal, 0);
                    empty.HorizontalAlignment = HorizontalAlignment.Center;
                    empty.VerticalAlignment = VerticalAlignment.Center;
                    frame.Child = empty;
                    info.Text = "关闭此窗口后可重新读取桌面布局。";
                    return;
                }
                if (!currentAll && FindDisplay(screens, currentId) == null)
                {
                    currentAll = true;
                }
                Button all = MakeButton("总览 · " + screens.Count.ToString(CultureInfo.InvariantCulture) + " 屏",
                    currentAll ? ButtonKind.AccentOutline : ButtonKind.Secondary, true, delegate
                    {
                        currentAll = true;
                        updateView();
                    });
                all.Margin = new Thickness(0, 0, 6, 6);
                tabs.Children.Add(all);
                for (int i = 0; i < screens.Count; i++)
                {
                    Display d = screens[i];
                    string targetId = d.Id ?? "";
                    int number = LayoutView.ScreenNumber(live, targetId);
                    int iconCount = LayoutView.CountIconsForScreen(live, targetId);
                    bool selected = !currentAll && string.Equals(targetId, currentId, StringComparison.Ordinal);
                    Button tab = MakeButton("屏幕 " + number.ToString(CultureInfo.InvariantCulture) + " · " +
                        iconCount.ToString(CultureInfo.InvariantCulture) + " 图标",
                        selected ? ButtonKind.AccentOutline : ButtonKind.Secondary, true, delegate
                        {
                            currentAll = false;
                            currentId = targetId;
                            updateView();
                        });
                    tab.Margin = new Thickness(0, 0, 6, 6);
                    tabs.Children.Add(tab);
                }
                LayoutView view = new LayoutView(live, _dark, currentAll ? null : currentId, true);
                view.UseIcons(_icons);
                view.HorizontalAlignment = HorizontalAlignment.Stretch;
                view.VerticalAlignment = VerticalAlignment.Stretch;
                AttachRoundedClip(view, 11);
                frame.Child = view;

                if (currentAll)
                {
                    int total = 0;
                    for (int i = 0; i < screens.Count; i++)
                    {
                        total += LayoutView.CountIconsForScreen(live, screens[i].Id);
                    }
                    info.Text = "总览：共 " + screens.Count.ToString(CultureInfo.InvariantCulture) + " 块屏幕，" +
                        total.ToString(CultureInfo.InvariantCulture) + " 个图标。拖动窗口边缘调整大小，或点击最大化查看。";
                }
                else
                {
                    Display focusDisplay = FindDisplay(screens, currentId);
                    int number = LayoutView.ScreenNumber(live, currentId);
                    int iconCount = LayoutView.CountIconsForScreen(live, currentId);
                    string detail = "屏幕 " + number.ToString(CultureInfo.InvariantCulture);
                    if (focusDisplay != null && focusDisplay.Primary)
                    {
                        detail += "（主屏）";
                    }
                    detail += " · " + iconCount.ToString(CultureInfo.InvariantCulture) + " 个图标";
                    if (focusDisplay != null && focusDisplay.W > 0 && focusDisplay.H > 0)
                    {
                        detail += " · " + focusDisplay.W.ToString(CultureInfo.InvariantCulture) + "×" +
                            focusDisplay.H.ToString(CultureInfo.InvariantCulture);
                    }
                    info.Text = detail + "。拖动窗口边缘调整大小，或点击最大化查看。";
                }
            };
            updateView();
            window.Content = Caption.Frame(window, root, _c.Bg, _c.TextPrimary,false);
            return window;
        }

        private void ClearUiReferences()
        {
            _loadingSettings = false;
            _rootGrid = null;
            _shellGrid = null;
            _sidebar = null;
            _navItems = null;
            _navBars = null;
            _navTexts = null;
            _navIcons = null;
            _statusText = null;
            _demoBadge = null;
            _titleText = null;
            _subtitleText = null;
            _pageIndexText = null;
            _contentScroll = null;
            _pages = null;
            _ovPanel = null;
            _hiPanel = null;
            _moPanel = null;
            _setPanel = null;
            
            _toast = null;
            _toastText = null;
            _overlay = null;
            _dialogTitle = null;
            _dialogMessage = null;
            _dialogOk = null;
            _dialogCancel = null;
            _dialogAction = null;
            _dialogAfterClose = null;
            _startupSwitch = null;
            _pauseSwitch = null;
            _pollBox = null;
            _stableBox = null;
            _hotkeyBox = null;
            _motionCombo = null;
            _appearanceCombo = null;
            _accentCombo = null;
        }

        private void CloseLargePreviewWindow()
        {
            Window old = _largePreviewWindow;
            _largePreviewWindow = null;
            if (old != null)
            {
                try
                {
                    old.Close();
                }
                catch (Exception)
                {
                }
            }
        }

        private void RebuildUi(bool dark, int accent, int targetPage)
        {
            CloseLargePreviewWindow();
            if (_motionWindow != null) _motionWindow.Close();
            if (_toastTimer != null)
            {
                _toastTimer.Stop();
                _toastTimer = null;
            }
            _dark = dark;
            _accent = accent;
            _c = Palette.Create(_dark, _accent);
            Background = _c.Bg;
            Foreground = _c.TextPrimary;
            ClearUiReferences();
            _buttonStyles.Clear();
            _switchStyle = null;
            _textBoxStyle = null;
            _comboBoxStyle = null;
            BuildStyles();
            BuildRoot();
            _settingsDirty = false;
            ShowPage(targetPage);
        }

        private FrameworkElement BuildEmptyState(string glyph, string title, string desc)
        {
            StackPanel sp = new StackPanel();
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Margin = new Thickness(0, 12, 0, 10);
            Border circle = new Border();
            circle.Width = 54;
            circle.Height = 54;
            circle.CornerRadius = new CornerRadius(27);
            circle.Background = _c.AccentSoft;
            circle.HorizontalAlignment = HorizontalAlignment.Center;
            circle.Child = MakeGlyph(glyph, 26, _c.AccentDeep, 1.7);
            sp.Children.Add(circle);

            TextBlock t = MakeText(title, 13.5, _c.TextPrimary, FontWeights.Bold, 0);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 12, 0, 0);
            sp.Children.Add(t);

            TextBlock d = MakeText(desc, 11.5, _c.TextSecondary, FontWeights.Normal, 18);
            d.HorizontalAlignment = HorizontalAlignment.Center;
            d.TextAlignment = TextAlignment.Center;
            d.TextWrapping = TextWrapping.Wrap;
            d.MaxWidth = 360;
            d.Margin = new Thickness(0, 5, 0, 0);
            sp.Children.Add(d);
            return sp;
        }

        // State helpers

        private static string ErrorMessage(Exception ex)
        {
            if (ex == null) return "操作未能完成，请稍后重试。";
            string message = ex.Message;
            if (string.IsNullOrEmpty(message)) return "操作未能完成，请稍后重试。";
            return message;
        }

        private static string SafeKey(Layout live)
        {
            if (live == null) return "";
            try
            {
                string key = State.Key(live);
                return key == null ? "" : key;
            }
            catch
            {
                return "";
            }
        }

        private static Layout SafeActive(Library data, Layout live, out LayoutMatch match)
        {
            match = LayoutMatch.None;
            if (data == null || live == null) return null;
            try
            {
                return State.Resolve(data, live, out match);
            }
            catch
            {
                return null;
            }
        }

        private static Plan SafeBuild(Layout standard, Layout live)
        {
            if (standard == null || live == null) return null;
            try
            {
                return Engine.Build(standard, live);
            }
            catch
            {
                return null;
            }
        }

        private static Profile FindProfile(Library data, string key)
        {
            if (data == null || data.Profiles == null || string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < data.Profiles.Count; i++)
            {
                Profile p = data.Profiles[i];
                if (p != null && string.Equals(p.Key, key, StringComparison.Ordinal)) return p;
            }
            return null;
        }

        private static List<Profile> GetProfiles(Library data)
        {
            List<Profile> list = new List<Profile>();
            if (data != null && data.Profiles != null)
            {
                for (int i = 0; i < data.Profiles.Count; i++)
                {
                    if (data.Profiles[i] != null) list.Add(data.Profiles[i]);
                }
            }
            return list;
        }

        private static string ProfileTitle(Profile p)
        {
            if (p == null) return "专属组合";
            if (!string.IsNullOrEmpty(p.Title)) return p.Title;
            if (!string.IsNullOrEmpty(p.Key)) return p.Key;
            return "专属组合";
        }

        private static int CountIcons(Layout l)
        {
            return (l != null && l.Icons != null) ? l.Icons.Count : 0;
        }

        private static int CountScreens(Layout l)
        {
            return (l != null && l.Screens != null) ? l.Screens.Count : 0;
        }

        private static string ScreenSizesText(Layout l)
        {
            if (l == null || l.Screens == null || l.Screens.Count == 0) return "";
            List<string> parts = new List<string>();
            string primary = null;
            for (int i = 0; i < l.Screens.Count; i++)
            {
                Display d = l.Screens[i];
                if (d == null || d.W <= 0 || d.H <= 0) continue;
                string text = d.W.ToString(CultureInfo.InvariantCulture) + "×" + d.H.ToString(CultureInfo.InvariantCulture);
                if (d.Primary && primary == null)
                {
                    primary = text;
                }
                else
                {
                    parts.Add(text);
                }
            }
            if (primary != null) parts.Insert(0, primary);
            return string.Join(" + ", parts.ToArray());
        }

        private static string FormatTime(long ticks)
        {
            if (ticks <= 0) return "时间未知";
            try
            {
                DateTime dt = new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
                return dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
            catch
            {
                return "时间未知";
            }
        }

        // Refresh pipeline

        private void RefreshDataCore(bool resetScroll)
        {
            if (_ovPanel == null) return;
            double offset = 0;
            if (!resetScroll && _contentScroll != null) offset = _contentScroll.VerticalOffset;

            Library data = (_ctl != null && _ctl.Data != null) ? _ctl.Data : new Library();
            Layout live = _ctl != null ? _ctl.Live : null;
            string key = live != null ? SafeKey(live) : "";
            Profile cur = FindProfile(data, key);
            LayoutMatch match;
            Layout active = SafeActive(data, live, out match);
            bool followsPrimary = match == LayoutMatch.PrimarySwitch;
            if (match != LayoutMatch.Dedicated) cur = null;
            UpdateSidebar();
            if (_icons!=null && IsVisible) _icons.Request(live);
            BuildOverview(data, live, key, cur, active, followsPrimary);
            BuildHistory(data);
            BuildMonitors(data, live, key, cur, active, followsPrimary);
            if (!_settingsDirty) ApplySettingsToUi();

            if (_contentScroll != null)
            {
                if (resetScroll)
                {
                    _contentScroll.ScrollToTop();
                }
                else
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                    {
                        double max = _contentScroll.ScrollableHeight;
                        _contentScroll.ScrollToVerticalOffset(Math.Min(offset, max));
                    }));
                }
            }
        }

        private void UpdateSidebar()
        {
            string status = _ctl != null ? _ctl.Status : null;
            if (string.IsNullOrWhiteSpace(status)) status = "就绪";
            if (_statusText != null)
            {
                _statusText.Text = status;
                _statusText.ToolTip = status;
            }
            if (_demoBadge != null)
            {
                _demoBadge.Visibility = (_ctl != null && _ctl.Demo) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void UpdateHeader()
        {
            string[] titles = new string[] { "桌面概览", "历史记录", "显示器与专属布局", "设置" };
            string[] subs = new string[]
            {
                "图标乱了，双击桌面上的「归位」即可恢复。想保留手动调整，请先打开设置保存。",
                "手动与自动保存合计保留最近 10 条。复原历史时会同步更新当前标准。",
                "优先使用专属布局，其余屏幕根据通用布局自动适配。",
                "后台只记录历史，只有你主动操作时才会移动图标。"
            };
            if (_titleText != null) _titleText.Text = titles[_page];
            if (_subtitleText != null) _subtitleText.Text = subs[_page];
            if (_pageIndexText != null) _pageIndexText.Visibility = Visibility.Collapsed;
        }

        private void UpdateNavVisuals()
        {
            if (_navItems == null) return;
            for (int i = 0; i < _navItems.Length; i++)
            {
                bool selected = i == _page;
                _navItems[i].Background = selected ? _c.SelectedNavBg : Brushes.Transparent;
                _navBars[i].Background = selected ? _c.AccentDeep : Brushes.Transparent;
                _navTexts[i].Foreground = selected ? _c.AccentDeep : _c.TextSecondary;
                _navTexts[i].FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
                PaintIcon(_navIcons[i], selected ? _c.AccentDeep : _c.TextMuted);
            }
        }

        private void BuildOverview(Library data, Layout live, string key, Profile cur, Layout active, bool followsPrimary)
        {
            _ovPanel.Children.Clear();

            Plan plan = null;
            bool planOk = false;
            if (active != null && live != null)
            {
                plan = SafeBuild(active, live);
                planOk = plan != null && string.IsNullOrEmpty(plan.Error);
            }

            if (active == null)
            {
                _ovPanel.Children.Add(BuildFirstRunBanner(live != null));
            }

            StackPanel body = new StackPanel();

            string status = active == null ? "尚未保存" : !planOk ? "暂时无法比对" :
                plan.Moves == 0 ? "布局一致" : plan.Moves + " 处不同";
            if (_page==0) {
            _titleText.Text = "桌面概览";
            _subtitleText.Text = (active==null ? "当前组合" : followsPrimary ? "跟随新主屏" : cur!=null ? "专属布局" : "通用布局") + "    /    " +
                (active==null?"该组合尚未保存":"上次保存于 " + FormatTime(active.Utc)) +
                (_ctl.Demo?"    ·    演示数据":"");
            _pageIndexText.Visibility=Visibility.Visible;
            _pageIndexText.Text = status;
            _pageIndexText.FontSize=14;
            _pageIndexText.Foreground=planOk && plan.Moves==0 ? _c.Mint : _c.AccentDeep;
            _pageIndexText.ToolTip = plan!=null ? plan.Error : null;
            }

            string infoText = "";
            List<Display> screens = LayoutView.ValidScreens(live);
            string focusId = "";
            bool showAll = false;
            if (screens.Count > 0)
            {
                focusId = ResolvePreviewFocus(live, screens);
                showAll = _previewShowAll;
            }

            if (screens.Count > 0)
            {
                Grid previewBar = new Grid();
                previewBar.Margin = new Thickness(0, 0, 0, 4);
                previewBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                previewBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                WrapPanel tabs = new WrapPanel();
                tabs.Margin = new Thickness(0, 0, 0, -6);
                Button allButton = MakeButton("总览 · " + screens.Count.ToString(CultureInfo.InvariantCulture) + " 屏",
                    showAll ? ButtonKind.AccentOutline : ButtonKind.Secondary, true, delegate
                    {
                        _previewShowAll = true;
                        RefreshData();
                    });
                allButton.Margin = new Thickness(0, 0, 6, 6);
                allButton.ToolTip = "显示全部屏幕的桌面预览。";
                tabs.Children.Add(allButton);

                for (int i = 0; i < screens.Count; i++)
                {
                    Display d = screens[i];
                    string targetId = d.Id ?? "";
                    string dName = string.IsNullOrEmpty(d.Name) ? "" : d.Name;
                    int number = LayoutView.ScreenNumber(live, targetId);
                    int iconCount = LayoutView.CountIconsForScreen(live, targetId);
                    string tabText = "屏幕 " + number.ToString(CultureInfo.InvariantCulture) + " · " +
                        iconCount.ToString(CultureInfo.InvariantCulture) + " 图标";
                    bool selectedTab = !showAll && string.Equals(targetId, focusId, StringComparison.Ordinal);
                    Button tab = MakeButton(tabText, selectedTab ? ButtonKind.AccentOutline : ButtonKind.Secondary, true,
                        delegate
                        {
                            _previewShowAll = false;
                            _previewScreenId = targetId;
                            RefreshData();
                        });
                    tab.Margin = new Thickness(0, 0, 6, 6);
                    StringBuilder tip = new StringBuilder();
                    tip.Append(d.Primary ? "主屏" : "屏幕");
                    tip.Append(" ");
                    tip.Append(number.ToString(CultureInfo.InvariantCulture));
                    if (d.W > 0 && d.H > 0)
                    {
                        tip.Append(" · ");
                        tip.Append(d.W.ToString(CultureInfo.InvariantCulture));
                        tip.Append("×");
                        tip.Append(d.H.ToString(CultureInfo.InvariantCulture));
                    }
                    tip.Append(" · ");
                    tip.Append(iconCount.ToString(CultureInfo.InvariantCulture));
                    tip.Append(" 个图标");
                    if (dName.Length > 0)
                    {
                        tip.Append(" · ");
                        tip.Append(dName);
                    }
                    tab.ToolTip = tip.ToString();
                    tabs.Children.Add(tab);
                }
                Grid.SetColumn(tabs, 0);
                previewBar.Children.Add(tabs);

                Button enlarge = MakeButton("放大", ButtonKind.Secondary, true, OnEnlargePreviewClick);
                enlarge.Margin = new Thickness(8, 0, 0, 0);
                enlarge.VerticalAlignment = VerticalAlignment.Top;
                enlarge.ToolTip = "打开可调整大小、可最大化的预览窗口查看桌面布局。";
                Grid.SetColumn(enlarge, 1);
                previewBar.Children.Add(enlarge);
                body.Children.Add(previewBar);

                if (showAll)
                {
                    int total = 0;
                    for (int i = 0; i < screens.Count; i++)
                    {
                        total += LayoutView.CountIconsForScreen(live, screens[i].Id);
                    }
                    infoText = "总览：共 " + screens.Count.ToString(CultureInfo.InvariantCulture) + " 块屏幕，" +
                        total.ToString(CultureInfo.InvariantCulture) + " 个图标。";
                }
                else
                {
                    Display focusDisplay = FindDisplay(screens, focusId);
                    int number = LayoutView.ScreenNumber(live, focusId);
                    int iconCount = LayoutView.CountIconsForScreen(live, focusId);
                    StringBuilder info = new StringBuilder();
                    info.Append("当前聚焦：屏幕 ");
                    info.Append(number.ToString(CultureInfo.InvariantCulture));
                    if (focusDisplay != null && focusDisplay.Primary)
                    {
                        info.Append("（主屏）");
                    }
                    info.Append(" · ");
                    info.Append(iconCount.ToString(CultureInfo.InvariantCulture));
                    info.Append(" 个图标");
                    if (focusDisplay != null && focusDisplay.W > 0 && focusDisplay.H > 0)
                    {
                        info.Append(" · ");
                        info.Append(focusDisplay.W.ToString(CultureInfo.InvariantCulture));
                        info.Append("×");
                        info.Append(focusDisplay.H.ToString(CultureInfo.InvariantCulture));
                    }
                    info.Append("。");
                    infoText = info.ToString();
                }
            }
            double reserve=active==null ? 391 : 302;
            double ph = Math.Max(225,Math.Min((Width-272)/1.84, Height-reserve));
            var preview = BuildLayoutPreview(live,ph,16,showAll?null:focusId,screens.Count>0);
            preview.Margin = new Thickness(0,8,0,0);
            var frame = preview as Border;
            if (frame!=null && frame.Child is LayoutView)
            {
                var map=(LayoutView)frame.Child;
                map.Height=Double.NaN;
                map.VerticalAlignment=VerticalAlignment.Stretch;
                frame.SizeChanged+=delegate {
                    double h=Math.Max(225,Math.Min(frame.ActualWidth/1.84, (ActualHeight>0?ActualHeight:Height)-reserve));
                    if(Math.Abs(h-frame.Height)>1) frame.Height=h;
                };
            }
            body.Children.Add(preview);
            var infoDock=new DockPanel { Margin=new Thickness(0,10,0,16) };
            var refresh=MakeButton("刷新",ButtonKind.Secondary,true,OnRefreshClick);
            DockPanel.SetDock(refresh,Dock.Right);infoDock.Children.Add(refresh);
            var line=MakeText(infoText,13,_c.TextSecondary,FontWeights.Normal,19);
            line.VerticalAlignment=VerticalAlignment.Center;
            line.TextWrapping=TextWrapping.Wrap;
            infoDock.Children.Add(line);body.Children.Add(infoDock);
            _ovPanel.Children.Add(body);
            WrapPanel wp=new WrapPanel {HorizontalAlignment=HorizontalAlignment.Right};
            var test=MakeButton("试播动画",ButtonKind.Secondary,false,delegate {ShowMotionDemo(data.Settings.Motion);});
            var undo=MakeButton("撤销",ButtonKind.Secondary,false,OnUndoClick);
            undo.IsEnabled=data.Undo!=null && live!=null && SafeKey(data.Undo)==key;
            if(data.Undo!=null && !undo.IsEnabled){
                undo.ToolTip="撤销备份属于另一组显示器，切回原组合后可用。";
                ToolTipService.SetShowOnDisabled(undo,true);
            }
            var save=BuildSaveControl(cur!=null || followsPrimary, live!=null, false);
            var restore=MakeButton("立即复原",ButtonKind.Primary,false,OnRestoreClick);
            restore.IsEnabled=active!=null && live!=null && planOk;
            foreach(FrameworkElement action in new FrameworkElement[]{test,undo,save,restore})
            {
                action.Margin=new Thickness(9,0,0,6);
                if(action!=save||active!=null) wp.Children.Add(action);
            }
            var foot=new DockPanel();
            DockPanel.SetDock(wp,Dock.Right);
            foot.Children.Add(wp);
            var motion=MakeButton("复原动画   " + MotionCurve.Name(data.Settings.Motion) + "   ›", ButtonKind.Secondary,true,delegate{ ShowPage(3); });
            motion.HorizontalAlignment=HorizontalAlignment.Left;
            motion.VerticalAlignment=VerticalAlignment.Center;
            motion.Margin=new Thickness(0,0,0,6);
            foot.Children.Add(motion);
            foot.SizeChanged+=delegate {motion.Visibility=foot.ActualWidth<724 ? Visibility.Collapsed : Visibility.Visible;};
            _ovPanel.Children.Add(foot);
        }

        private void ShowMotionDemo(int current)
        {
            CommitSettings(true);
            if (_motionWindow != null)
            {
                if (_motionWindow.WindowState == WindowState.Minimized) _motionWindow.WindowState = WindowState.Normal;
                _motionWindow.Activate();
                return;
            }
            var w = BuildMotionWindow(current);
            _motionWindow = w;
            w.Closed += delegate { _motionWindow = null; };
            w.Owner = this;
            w.ShowInTaskbar = true;
            w.Show();
            // Center on the main window once, then let either window come to the front.
            w.Owner = null;
        }

        internal Window BuildMotionWindow(int current)
        {
            var surface=Palette.Hex(_dark?"#25283F":"#FFFFFF");
            var w=new Window {Title="动画试播 · 归位",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=surface,Foreground=_c.TextPrimary,FontFamily=_font,Width=Math.Min(812,SystemParameters.WorkArea.Width-24),
                Height=Math.Min(572,SystemParameters.WorkArea.Height-20),MinWidth=490,MinHeight=360,ShowInTaskbar=false};
            var root=new DockPanel{Margin=new Thickness(24,4,24,24)};
            var head=new StackPanel{Margin=new Thickness(0,0,0,14)};
            head.Children.Add(MakeText("动画试播",23,_c.TextPrimary,FontWeights.Bold,0));
            head.Children.Add(MakeText("仅演示轨迹，不会改变桌面图标的位置。",13,_c.TextSecondary,FontWeights.Normal,22));
            DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
            var foot=new WrapPanel{Margin=new Thickness(0,16,0,0)};
            DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
            var demo=new FlightDemo();
            var select=new ComboBox{Width=156,Style=_comboBoxStyle,MinHeight=36,Margin=new Thickness(0,0,12,0)};
            for(int i=1;i<=6;i++)select.Items.Add(MotionCurve.Name(i));
            select.SelectedIndex=current>0 && current<=6 ? current-1:0;
            foot.Children.Add(select);
            var again=MakeButton("重新试播",ButtonKind.Secondary,false,delegate{demo.Play(select.SelectedIndex+1);});
            again.Margin=new Thickness(0,0,10,0); foot.Children.Add(again);
            foot.Children.Add(MakeButton("使用此动画",ButtonKind.Primary,false,delegate{
                w.Close();
                int value=select.SelectedIndex+1;
                _motionCombo.SelectedIndex=value;
                CommitSettings(true);
                if(_ctl.Data.Settings.Motion==value) ShowToast("已启用 "+MotionCurve.Name(value));
            }));
            select.SelectionChanged+=delegate {demo.Play(select.SelectedIndex+1);};
            root.Children.Add(demo);
            w.Content=Caption.Frame(w,root,surface,_c.TextPrimary,false,Palette.Hex(_dark?"#9EA8E3":"#68769C"));
            w.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape && !select.IsDropDownOpen){w.Close();e.Handled=true;}
            };
            w.ContentRendered+=delegate{demo.Play(select.SelectedIndex+1);};
            return w;
        }

        private Border BuildFirstRunBanner(bool canSave)
        {
            Border b = new Border();
            b.Background = _c.BannerBg;
            b.BorderBrush = _c.BannerBorder;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(14);
            b.Padding = new Thickness(16, 14, 16, 14);
            b.Margin = new Thickness(0, 0, 0, 12);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = new Border();
            iconBox.Width = 36;
            iconBox.Height = 36;
            iconBox.CornerRadius = new CornerRadius(11);
            iconBox.Background = _c.Accent;
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Child = MakeGlyph("M5.5,12.5 L10.2,17.2 L18.6,7.8", 20, Brushes.White, 2.2);
            g.Children.Add(iconBox);

            StackPanel txt = new StackPanel();
            txt.Margin = new Thickness(12, 0, 14, 0);
            txt.VerticalAlignment = VerticalAlignment.Center;
            txt.Children.Add(MakeText("先保存一份通用布局", 13.5, _c.AccentDeep, FontWeights.Bold, 0));
            TextBlock desc = MakeText("换屏后自动适配。也可以点箭头，仅保存当前组合。", 11.5, _c.TextSecondary, FontWeights.Normal, 18);
            desc.TextWrapping = TextWrapping.Wrap;
            desc.Margin = new Thickness(0, 4, 0, 0);
            txt.Children.Add(desc);
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);

            var save = BuildSaveControl(false, canSave, true);
            save.VerticalAlignment = VerticalAlignment.Center;
            save.IsEnabled = canSave;
            Grid.SetColumn(save, 2);
            g.Children.Add(save);

            b.Child = g;
            return b;
        }

        private void BuildHistory(Library data)
        {
            _hiPanel.Children.Clear();
            List<Layout> history = data.History != null ? data.History : new List<Layout>();
            int shown = 0;
            for (int i = 0; i < history.Count; i++)
            {
                Layout item = history[i];
                if (item == null) continue;
                shown++;
                _hiPanel.Children.Add(BuildHistoryCard(item, shown == 1));
            }
            if (shown == 0)
            {
                FrameworkElement empty = BuildEmptyState("M12,3.4 A8.6,8.6 0 1 1 11.9,3.4 M12,7.2 V12.3 L15.7,14.4", "还没有历史记录", "手动点击保存会立即记入历史；自动记录默认每 10 分钟检查一次，布局连续稳定 1 小时后记入。");
                _hiPanel.Children.Add(MakeCard(empty, new Thickness(16, 4, 16, 8), 14, 0));
            }
        }

        private Border BuildHistoryCard(Layout item, bool latest)
        {
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            FrameworkElement thumb = BuildLayoutPreview(item, 98, 8);
            thumb.Margin = new Thickness(0, 0, 14, 0);
            thumb.VerticalAlignment = VerticalAlignment.Top;
            grid.Children.Add(thumb);

            StackPanel info = new StackPanel();
            StackPanel head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            TextBlock time = MakeText(FormatTime(item.Utc), 13.5, _c.TextPrimary, FontWeights.Bold, 0);
            time.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(time);
            string normalizedSource = State.NormalizeHistorySource(item.Source);
            BadgeKind sourceKind = string.Equals(normalizedSource, Layout.SourceManualDedicated, StringComparison.Ordinal)
                ? BadgeKind.Mint
                : (string.Equals(normalizedSource, Layout.SourceManualCommon, StringComparison.Ordinal)
                    ? BadgeKind.Accent
                    : BadgeKind.Neutral);
            Border sourceBadge = MakeBadge(State.HistorySourceLabel(item.Source), sourceKind);
            sourceBadge.Margin = new Thickness(8, 0, 0, 0);
            head.Children.Add(sourceBadge);
            if (latest)
            {
                Border badge = MakeBadge("最近", BadgeKind.Mint);
                badge.Margin = new Thickness(8, 0, 0, 0);
                head.Children.Add(badge);
            }
            info.Children.Add(head);

            string meta = "图标 " + CountIcons(item).ToString(CultureInfo.InvariantCulture) + " 个 · 屏幕 " + CountScreens(item).ToString(CultureInfo.InvariantCulture) + " 块";
            TextBlock m1 = MakeText(meta, 11.5, _c.TextSecondary, FontWeights.Normal, 0);
            m1.Margin = new Thickness(0, 5, 0, 0);
            m1.TextWrapping = TextWrapping.Wrap;
            info.Children.Add(m1);

            string sizes = ScreenSizesText(item);
            TextBlock m2 = MakeText(sizes.Length > 0 ? sizes : "无屏幕尺寸信息", 11, _c.TextMuted, FontWeights.Normal, 0);
            m2.Margin = new Thickness(0, 2, 0, 0);
            m2.TextWrapping = TextWrapping.Wrap;
            info.Children.Add(m2);

            Button restore = MakeButton("恢复并设为当前正确布局", ButtonKind.Primary, true, delegate { ConfirmUseHistory(item); });
            restore.Margin = new Thickness(0, 10, 0, 0);
            restore.HorizontalAlignment = HorizontalAlignment.Left;
            info.Children.Add(restore);

            Grid.SetColumn(info, 1);
            grid.Children.Add(info);
            return MakeCard(grid, new Thickness(14, 14, 14, 14), 14, 12);
        }

        // Monitors page

        private void BuildMonitors(Library data, Layout live, string key, Profile cur, Layout active, bool followsPrimary)
        {
            _moPanel.Children.Clear();
            List<Display> screens = (live != null && live.Screens != null) ? live.Screens : new List<Display>();
            bool hasScreens = screens.Count > 0;

            StackPanel curBody = new StackPanel();
            Grid ch = new Grid();
            ch.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ch.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ch.Children.Add(MakeText("当前显示器组合", 14, _c.TextPrimary, FontWeights.Bold, 0));

            string badgeText;
            BadgeKind badgeKind;
            if (!hasScreens)
            {
                badgeText = "未读取";
                badgeKind = BadgeKind.Neutral;
            }
            else if (cur != null)
            {
                badgeText = "专属生效";
                badgeKind = BadgeKind.Mint;
            }
            else if (active != null)
            {
                badgeText = followsPrimary ? "跟随新主屏" : "通用生效";
                badgeKind = BadgeKind.Neutral;
            }
            else
            {
                badgeText = "尚未保存标准";
                badgeKind = BadgeKind.Warn;
            }
            Border stateBadge = MakeBadge(badgeText, badgeKind);
            stateBadge.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(stateBadge, 1);
            ch.Children.Add(stateBadge);
            curBody.Children.Add(ch);

            Grid cb = new Grid();
            cb.Margin = new Thickness(0, 12, 0, 0);
            cb.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cb.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            FrameworkElement map = BuildScreenMap(live);
            map.VerticalAlignment = VerticalAlignment.Top;
            cb.Children.Add(map);

            StackPanel info = new StackPanel();
            info.Margin = new Thickness(16, 0, 0, 0);
            if (!hasScreens)
            {
                info.Children.Add(MakeText("未获取到当前显示器组合", 12.5, _c.TextSecondary, FontWeights.SemiBold, 0));
                TextBlock hint = MakeText("请先到桌面页点击「刷新」读取显示器组合。", 11.5, _c.TextMuted, FontWeights.Normal, 18);
                hint.TextWrapping = TextWrapping.Wrap;
                hint.Margin = new Thickness(0, 4, 0, 0);
                info.Children.Add(hint);
            }
            else
            {
                int maxRows = Math.Min(screens.Count, 4);
                for (int i = 0; i < maxRows; i++)
                {
                    Display d = screens[i];
                    if (d == null) continue;
                    info.Children.Add(BuildDisplayRow(d, i));
                }
                if (screens.Count > maxRows)
                {
                    TextBlock more = MakeText("另有 " + (screens.Count - maxRows).ToString(CultureInfo.InvariantCulture) + " 块屏幕", 11, _c.TextMuted, FontWeights.Normal, 0);
                    more.Margin = new Thickness(0, 2, 0, 0);
                    info.Children.Add(more);
                }
            }

            string scopeLine;
            if (!hasScreens) scopeLine = "当前暂无显示器信息";
            else if (cur != null) scopeLine = "当前生效为专属布局「" + ProfileTitle(cur) + "」";
            else if (followsPrimary) scopeLine = "主屏已切换，复原时会把原主屏的排列适配到当前主屏。";
            else if (active != null) scopeLine = "使用通用布局，复原时按当前屏幕和图标间距自动适配。";
            else scopeLine = "当前尚未保存正确布局";
            TextBlock sl = MakeText(scopeLine, 11.5, (cur != null || active != null) ? _c.AccentDeep : _c.TextMuted, FontWeights.SemiBold, 0);
            sl.Margin = new Thickness(0, hasScreens ? 10 : 8, 0, 0);
            sl.TextWrapping = TextWrapping.Wrap;
            info.Children.Add(sl);

            Button saveDed = MakeButton(cur == null ? "保存此组合布局" : "更新此组合布局", ButtonKind.Primary, false, OnSaveProfileClick);
            saveDed.HorizontalAlignment = HorizontalAlignment.Left;
            saveDed.Margin = new Thickness(0, 12, 0, 0);
            saveDed.IsEnabled = hasScreens;
            info.Children.Add(saveDed);

            string capText;
            if (!hasScreens) capText = "读取到显示器后，即可单独保存布局。";
            else if (cur != null) capText = "当前组合已使用专属布局「" + ProfileTitle(cur) + "」。再次保存只更新此组合。";
            else if (followsPrimary) capText = "如需为新主屏单独保存，请先确认排列正确。原主屏的布局会保留。";
            else capText = "单独保存后，此组合优先使用专属布局。其他组合不受影响。";
            TextBlock capTb = MakeText(capText, 11, _c.TextMuted, FontWeights.Normal, 17);
            capTb.TextWrapping = TextWrapping.Wrap;
            capTb.Margin = new Thickness(0, 8, 0, 0);
            info.Children.Add(capTb);

            Grid.SetColumn(info, 1);
            cb.Children.Add(info);
            curBody.Children.Add(cb);
            _moPanel.Children.Add(MakeCard(curBody, new Thickness(16, 15, 16, 16), 14, 12));

            List<Profile> profiles = GetProfiles(data);
            StackPanel pbody = new StackPanel();
            Grid phead = new Grid();
            phead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            phead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            phead.Children.Add(MakeText("专属布局组合", 14, _c.TextPrimary, FontWeights.Bold, 0));
            TextBlock count = MakeText(profiles.Count.ToString(CultureInfo.InvariantCulture) + " 个", 11.5, _c.TextMuted, FontWeights.Normal, 0);
            count.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(count, 1);
            phead.Children.Add(count);
            pbody.Children.Add(phead);

            if (profiles.Count == 0)
            {
                pbody.Children.Add(BuildEmptyState("M2.8,4.5 H14.2 V12.6 H2.8 Z M8.5,12.6 V16.2 M5.3,16.2 H11.7 M16.2,8.2 H21.2 V15.4 H16.2 Z M18.7,15.4 V18.6 M17,18.6 H20.4", "还没有专属布局", "需要不同排列时，请点击「保存此组合布局」。"));
            }
            else
            {
                for (int i = 0; i < profiles.Count; i++)
                {
                    pbody.Children.Add(BuildProfileRow(profiles[i], key));
                }
            }
            _moPanel.Children.Add(MakeCard(pbody, new Thickness(16, 15, 16, 16), 14, 12));

            StackPanel commonBody = new StackPanel();
            StackPanel cHead = new StackPanel();
            cHead.Orientation = Orientation.Horizontal;
            TextBlock ct = MakeText("通用布局", 14, _c.TextPrimary, FontWeights.Bold, 0);
            ct.VerticalAlignment = VerticalAlignment.Center;
            cHead.Children.Add(ct);
            Border commonBadge = MakeBadge(data.Common == null ? "尚未保存" : "跨屏自动适配", BadgeKind.Neutral);
            commonBadge.Margin = new Thickness(8, 0, 0, 0);
            cHead.Children.Add(commonBadge);
            commonBody.Children.Add(cHead);

            Layout common = data.Common;
            if (common != null)
            {
                string line = "已保存 · " + FormatTime(common.Utc) + " · " + CountIcons(common).ToString(CultureInfo.InvariantCulture) + " 个图标 · " + CountScreens(common).ToString(CultureInfo.InvariantCulture) + " 块屏幕";
                TextBlock l1 = MakeText(line, 11.5, _c.TextSecondary, FontWeights.Normal, 18);
                l1.TextWrapping = TextWrapping.Wrap;
                l1.Margin = new Thickness(0, 8, 0, 0);
                commonBody.Children.Add(l1);
                string cs = ScreenSizesText(common);
                if (cs.Length > 0)
                {
                    TextBlock l2 = MakeText(cs, 11, _c.TextMuted, FontWeights.Normal, 0);
                    l2.TextWrapping = TextWrapping.Wrap;
                    l2.Margin = new Thickness(0, 2, 0, 0);
                    commonBody.Children.Add(l2);
                }
            }
            var actions = new WrapPanel();
            var global = MakeButton(common == null ? "保存为通用布局" : "用当前桌面更新通用布局", ButtonKind.Secondary, true, OnSaveGlobalClick);
            global.IsEnabled = hasScreens;
            global.Margin = new Thickness(0,9,10,0);
            actions.Children.Add(global);
            if (common != null)
            {
                var adopt = MakeButton("应用通用布局并设为专属", ButtonKind.Secondary, true, delegate { ConfirmUseHistory(common, true); });
                adopt.IsEnabled = hasScreens;
                adopt.Margin = new Thickness(0,9,0,0);
                actions.Children.Add(adopt);
            }
            commonBody.Children.Add(actions);
            TextBlock tip = MakeText("更新通用布局不会改动任何专属布局。仅在手动复原时移动图标。",11,_c.TextMuted,FontWeights.Normal,0);
            tip.Margin = new Thickness(0, 8, 0, 0);
            tip.TextWrapping = TextWrapping.Wrap;
            commonBody.Children.Add(tip);
            _moPanel.Children.Add(MakeCard(commonBody, new Thickness(16, 15, 16, 16), 14, 0));
        }

        private FrameworkElement BuildDisplayRow(Display d, int index)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 5);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock tag = MakeText(d.Primary ? "主屏" : "屏幕" + (index + 1).ToString(CultureInfo.InvariantCulture), 11, d.Primary ? _c.AccentDeep : _c.TextMuted, FontWeights.SemiBold, 0);
            tag.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(tag);

            string res = (d.W > 0 && d.H > 0) ? d.W.ToString(CultureInfo.InvariantCulture) + "×" + d.H.ToString(CultureInfo.InvariantCulture) : "未知分辨率";
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Children.Add(MakeText(res, 12.5, _c.TextPrimary, FontWeights.SemiBold, 0));
            if (d.Dpi > 0)
            {
                int pct = (int)Math.Round(d.Dpi * 100.0 / 96.0);
                right.Children.Add(MakeText(" · " + pct.ToString(CultureInfo.InvariantCulture) + "%", 11, _c.TextMuted, FontWeights.Normal, 0));
            }
            Grid.SetColumn(right, 1);
            row.Children.Add(right);
            row.ToolTip = string.IsNullOrEmpty(d.Name) ? res : d.Name + " · " + res;
            return row;
        }

        private FrameworkElement BuildScreenMap(Layout live)
        {
            Border box = new Border();
            box.Width = 206;
            box.Height = 118;
            box.CornerRadius = new CornerRadius(12);
            box.Background = _c.SoftBg;
            box.BorderBrush = _c.SoftBorder;
            box.BorderThickness = new Thickness(1);
            box.ClipToBounds = true;

            List<Display> list = (live != null && live.Screens != null) ? live.Screens : new List<Display>();
            double minX = double.MaxValue;
            double minY = double.MaxValue;
            double maxX = double.MinValue;
            double maxY = double.MinValue;
            int valid = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Display d = list[i];
                if (d == null || d.W <= 0 || d.H <= 0) continue;
                valid++;
                minX = Math.Min(minX, d.X);
                minY = Math.Min(minY, d.Y);
                maxX = Math.Max(maxX, d.X + d.W);
                maxY = Math.Max(maxY, d.Y + d.H);
            }
            if (valid == 0)
            {
                TextBlock none = MakeText("暂无屏幕示意图", 11, _c.TextMuted, FontWeights.Normal, 0);
                none.HorizontalAlignment = HorizontalAlignment.Center;
                none.VerticalAlignment = VerticalAlignment.Center;
                box.Child = none;
                return box;
            }

            double bw = Math.Max(1, maxX - minX);
            double bh = Math.Max(1, maxY - minY);
            double availW = 182;
            double availH = 90;
            double scale = Math.Min(availW / bw, availH / bh);
            if (scale <= 0 || double.IsInfinity(scale) || double.IsNaN(scale)) scale = 1;
            double drawnW = bw * scale;
            double drawnH = bh * scale;
            double offX = 11 + (availW - drawnW) / 2.0;
            double offY = 13 + (availH - drawnH) / 2.0;

            Canvas canvas = new Canvas();
            canvas.Width = 204;
            canvas.Height = 116;
            canvas.Background = Brushes.Transparent;
            for (int i = 0; i < list.Count; i++)
            {
                Display d = list[i];
                if (d == null || d.W <= 0 || d.H <= 0) continue;
                double x = offX + (d.X - minX) * scale;
                double y = offY + (d.Y - minY) * scale;
                double w = Math.Max(12, d.W * scale);
                double h = Math.Max(10, d.H * scale);
                Border rect = new Border();
                rect.Width = w;
                rect.Height = h;
                rect.CornerRadius = new CornerRadius(4);
                rect.Background = d.Primary ? _c.Accent : _c.CardBg;
                rect.BorderBrush = d.Primary ? _c.Accent : _c.InputHoverBorder;
                rect.BorderThickness = new Thickness(1.2);
                TextBlock num = MakeText((i + 1).ToString(CultureInfo.InvariantCulture), 9.5, d.Primary ? Brushes.White : _c.TextSecondary, FontWeights.Bold, 0);
                num.HorizontalAlignment = HorizontalAlignment.Center;
                num.VerticalAlignment = VerticalAlignment.Center;
                rect.Child = num;
                Canvas.SetLeft(rect, x);
                Canvas.SetTop(rect, y);
                canvas.Children.Add(rect);
            }
            box.Child = canvas;
            return box;
        }

        private Border BuildProfileRow(Profile p, string currentKey)
        {
            Border row = new Border();
            row.Background = _c.SoftBg;
            row.BorderBrush = _c.SoftBorder;
            row.BorderThickness = new Thickness(1);
            row.CornerRadius = new CornerRadius(11);
            row.Padding = new Thickness(12, 10, 12, 10);
            row.Margin = new Thickness(0, 10, 0, 0);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            StackPanel titleRow = new StackPanel();
            titleRow.Orientation = Orientation.Horizontal;
            TextBlock title = MakeText(ProfileTitle(p), 13, _c.TextPrimary, FontWeights.Bold, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.MaxWidth = 220;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.ToolTip = ProfileTitle(p);
            titleRow.Children.Add(title);
            if (!string.IsNullOrEmpty(currentKey) && string.Equals(p.Key, currentKey, StringComparison.Ordinal))
            {
                Border cb = MakeBadge("当前组合", BadgeKind.Mint);
                cb.Margin = new Thickness(8, 0, 0, 0);
                titleRow.Children.Add(cb);
            }
            left.Children.Add(titleRow);

            Layout saved = p.Saved;
            string sizes = ScreenSizesText(saved);
            string line1 = CountScreens(saved).ToString(CultureInfo.InvariantCulture) + " 块屏幕" + (sizes.Length > 0 ? " · " + sizes : " · 无屏幕信息");
            TextBlock l1 = MakeText(line1, 11.5, _c.TextSecondary, FontWeights.Normal, 0);
            l1.Margin = new Thickness(0, 4, 0, 0);
            l1.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(l1);

            string savedTime = saved != null ? "保存于 " + FormatTime(saved.Utc) : "尚未包含布局快照";
            string line2 = CountIcons(saved).ToString(CultureInfo.InvariantCulture) + " 个图标 · " + savedTime;
            TextBlock l2 = MakeText(line2, 11, _c.TextMuted, FontWeights.Normal, 0);
            l2.Margin = new Thickness(0, 2, 0, 0);
            l2.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(l2);
            g.Children.Add(left);

            Button del = MakeButton("删除专属", ButtonKind.Danger, true, delegate { ConfirmDeleteProfile(p); });
            del.VerticalAlignment = VerticalAlignment.Center;
            del.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(del, 1);
            g.Children.Add(del);

            row.Child = g;
            return row;
        }

        // Settings page

        private void BuildSettings()
        {
            _setPanel.Children.Clear();

            StackPanel general = new StackPanel();
            general.Children.Add(MakeText("常规", 14, _c.TextPrimary, FontWeights.Bold, 0));
            _startupSwitch = MakeSwitch(true, OnSettingToggleClick);
            _pauseSwitch = MakeSwitch(false, OnSettingToggleClick);
            general.Children.Add(BuildToggleRow("开机自动启动", "登录后在后台运行，不显示窗口或托盘图标。", _startupSwitch));
            general.Children.Add(MakeSeparator());
            general.Children.Add(BuildToggleRow("暂停记录", "暂停期间不检查桌面，仍可手动保存和恢复。", _pauseSwitch));
            _setPanel.Children.Add(MakeCard(general, new Thickness(16, 10, 16, 4), 14, 10));

            StackPanel appearance = new StackPanel();
            appearance.Children.Add(MakeText("外观", 14, _c.TextPrimary, FontWeights.Bold, 0));
            _appearanceCombo = new ComboBox();
            _appearanceCombo.Width = 140;
            _appearanceCombo.Style = _comboBoxStyle;
            _appearanceCombo.FontFamily = _font;
            _appearanceCombo.FontSize = 13.0;
            _appearanceCombo.MinHeight = 36;
            _appearanceCombo.Cursor = Cursors.Hand;
            _appearanceCombo.Items.Add("跟随系统");
            _appearanceCombo.Items.Add("浅色");
            _appearanceCombo.Items.Add("深色");
            _appearanceCombo.SelectedIndex = 0;
            _appearanceCombo.SelectionChanged += OnSettingSelectionChanged;
            _accentCombo = new ComboBox();
            _accentCombo.Width = 140;
            _accentCombo.Style = _comboBoxStyle;
            _accentCombo.FontFamily = _font;
            _accentCombo.FontSize = 13.0;
            _accentCombo.MinHeight = 36;
            _accentCombo.Cursor = Cursors.Hand;
            _accentCombo.Items.Add("青绿");
            _accentCombo.Items.Add("靛蓝");
            _accentCombo.Items.Add("紫罗兰");
            _accentCombo.Items.Add("琥珀");
            _accentCombo.Items.Add("玫红");
            _accentCombo.SelectedIndex = 0;
            _accentCombo.SelectionChanged += OnSettingSelectionChanged;
            appearance.Children.Add(BuildElementRow("主题外观", "跟随系统设置，或固定为浅色/深色。选择后自动生效。", _appearanceCombo));
            appearance.Children.Add(MakeSeparator());
            appearance.Children.Add(BuildElementRow("强调色", "用于按钮、选中状态和强调标记，深色模式下同样保持清晰对比。", _accentCombo));
            _setPanel.Children.Add(MakeCard(appearance, new Thickness(16, 10, 16, 6), 14, 10));

            StackPanel detect = new StackPanel();
            detect.Children.Add(MakeText("历史记录与快捷键", 14, _c.TextPrimary, FontWeights.Bold, 0));
            TextBlock dd = MakeText("手动保存会立即记入历史；自动记录不会覆盖你保存的正确布局。", 11.5, _c.TextSecondary, FontWeights.Normal, 0);
            dd.Margin = new Thickness(0, 3, 0, 1);
            dd.TextWrapping = TextWrapping.Wrap;
            detect.Children.Add(dd);

            _pollBox = MakeTextBox("10", 78, true, OnSettingTextChanged);
            _pollBox.MaxLength = 4;
            _stableBox = MakeTextBox("60", 78, true, OnSettingTextChanged);
            _stableBox.MaxLength = 4;
            _hotkeyBox = MakeTextBox("Ctrl+Alt+Shift+D", 190, false, OnSettingTextChanged);
            _hotkeyBox.MaxLength = 48;

            detect.Children.Add(BuildFieldRow("检查间隔", "多久检查一次图标位置。", _pollBox, "分钟"));
            detect.Children.Add(MakeSeparator());
            detect.Children.Add(BuildFieldRow("稳定时长", "布局保持不变多久才记入历史。填 0 可在检查时直接记录。", _stableBox, "分钟"));
            detect.Children.Add(MakeSeparator());
            detect.Children.Add(BuildFieldRow("打开设置", "直接打开设置，方便保留你刚做的调整。留空停用。", _hotkeyBox, ""));
            _setPanel.Children.Add(MakeCard(detect, new Thickness(16, 10, 16, 4), 14, 10));

            StackPanel motionPanel = new StackPanel();

            _motionCombo = new ComboBox();
            _motionCombo.Width = 140;
            _motionCombo.Style = _comboBoxStyle;
            _motionCombo.FontFamily = _font;
            _motionCombo.FontSize = 13.0;
            _motionCombo.MinHeight = 36;
            _motionCombo.Cursor = Cursors.Hand;
            for(int i=0;i<=6;i++) _motionCombo.Items.Add(MotionCurve.Name(i));
            _motionCombo.SelectedIndex = 0;
            _motionCombo.SelectionChanged += OnSettingSelectionChanged;
            motionPanel.Children.Add(BuildElementRow("复原动画", "图标和名称一起移动。系统不支持时直接复原。", _motionCombo));
            motionPanel.Children.Add(MakeButton("试播动画",ButtonKind.Secondary,true,delegate{ ShowMotionDemo(_motionCombo.SelectedIndex); }));
            _setPanel.Children.Add(MakeCard(motionPanel, new Thickness(16, 10, 16, 6), 14, 10));

            BuildCommandSettings();

            Grid applyGrid = new Grid();
            applyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            applyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel applyText = new StackPanel();
            applyText.VerticalAlignment = VerticalAlignment.Center;
            applyText.Children.Add(MakeText("自动保存", 14, _c.TextPrimary, FontWeights.Bold, 0));
            TextBlock ad = MakeText("修改后自动保存，关闭窗口仍在后台运行。", 11.5, _c.TextSecondary, FontWeights.Normal, 17);
            ad.Margin = new Thickness(0, 4, 0, 0);
            ad.TextWrapping = TextWrapping.Wrap;
            _saveHint=ad;
            applyText.Children.Add(ad);
            applyGrid.Children.Add(applyText);

            StackPanel applyButtons = new StackPanel();
            applyButtons.Orientation = Orientation.Horizontal;
            applyButtons.VerticalAlignment = VerticalAlignment.Center;
            applyButtons.Margin = new Thickness(16, 0, 0, 0);
            Button exit = MakeButton("退出后台", ButtonKind.Danger, false, OnExitClick);
            exit.Margin = new Thickness(8, 0, 0, 0);
            applyButtons.Children.Add(exit);
            Grid.SetColumn(applyButtons, 1);
            applyGrid.Children.Add(applyButtons);
            _setPanel.Children.Add(MakeCard(applyGrid, new Thickness(16, 10, 16, 10), 14, 10));

            TextBlock note = MakeText("归位只在本地读取与保存布局数据，不会上传任何桌面信息。", 11, _c.TextMuted, FontWeights.Normal, 0);
            note.HorizontalAlignment = HorizontalAlignment.Center;
            note.Margin = new Thickness(0, 2, 0, 0);
            _setPanel.Children.Add(note);
        }

        private void BuildCommandSettings()
        {
            var panel = new StackPanel();
            _commandSwitch = MakeSwitch(_alias.Enabled, delegate { SaveAlias(); });
            panel.Children.Add(BuildToggleRow("命令行操作", "启用后会添加到当前用户的 PATH。请重新打开 PowerShell 或 CMD。", _commandSwitch));
            panel.Children.Add(MakeSeparator());
            var desc=MakeText("每行可填多个命令，用逗号或空格分隔。按回车或移开焦点自动保存，点击下方命令即可复制。",11.5,_c.TextSecondary,FontWeights.Normal,17);
            desc.Margin=new Thickness(0,10,0,2);
            desc.TextWrapping=TextWrapping.Wrap;
            panel.Children.Add(desc);

            _commandName=CommandRow(panel,"复原布局",out _restoreExamples);
            _undoName=CommandRow(panel,"撤销复原",out _undoExamples);
            _saveName=CommandRow(panel,"保存布局",out _saveExamples);
            var note=MakeText("首次保存默认通用，有专属或跟随新主屏时只保存当前组合。加 -p 指定专属，加 -g 指定通用。",11.5,_c.TextSecondary,FontWeights.Normal,17);
            note.Margin=new Thickness(84,0,0,10);
            note.TextWrapping=TextWrapping.Wrap;
            panel.Children.Add(note);
            panel.Children.Add(MakeSeparator());
            _instantSwitch = MakeSwitch(_alias.Instant, delegate { SaveAlias(); });
            panel.Children.Add(BuildToggleRow("命令跳过动画", "仅影响命令行复原和撤销。关闭时跟随复原动画设置。", _instantSwitch));
            _commandHint = MakeText("",11.5,_c.AccentDeep,FontWeights.Normal,18);
            _commandHint.TextWrapping=TextWrapping.Wrap;
            _commandHint.Margin=new Thickness(0,6,0,2);
            panel.Children.Add(_commandHint);
            ShowAlias(null);
            _setPanel.Children.Add(MakeCard(panel,new Thickness(16,10,16,10),14,10));
        }

        private TextBox CommandRow(Panel panel,string label,out WrapPanel examples)
        {
            var row=new DockPanel { Margin=new Thickness(0,10,0,0) };
            var title=MakeText(label,12.5,_c.TextPrimary,FontWeights.SemiBold,0);
            title.Width=84;
            title.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(title,Dock.Left);
            row.Children.Add(title);
            var input=MakeTextBox("",Double.NaN,false,null);
            input.MaxLength=512;
            input.HorizontalAlignment=HorizontalAlignment.Stretch;
            System.Windows.Automation.AutomationProperties.SetName(input,label+"命令");
            input.LostKeyboardFocus+=delegate { SaveAlias(); };
            input.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if (e.Key==Key.Enter) { SaveAlias(); e.Handled=true; }
            };
            row.Children.Add(input);
            panel.Children.Add(row);
            examples=new WrapPanel { Margin=new Thickness(84,6,0,0) };
            panel.Children.Add(examples);
            return input;
        }

        private Button CopyExample(string text, bool secondary)
        {
            var copy=MakeButton(text,secondary?ButtonKind.Secondary:ButtonKind.AccentOutline,true,delegate {
                try { Clipboard.SetText(text); ShowToast("已复制  " + text); }
                catch { ShowToast("剪贴板正忙，请稍后再试"); }
            });
            copy.IsEnabled=_alias.Enabled;
            copy.ToolTip="复制  "+text;
            copy.MinWidth=80;
            copy.Margin=new Thickness(0,0,8,3);
            return copy;
        }

        private void FillCommands(TextBox input,WrapPanel examples,string value)
        {
            string[] names=value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            input.Text=string.Join(", ",names);
            examples.Children.Clear();
            foreach(string alias in names) examples.Children.Add(CopyExample(alias,examples!=_restoreExamples));
            if (names.Length==0)
            {
                string root=_alias.Name.Split(',')[0];
                bool undo=examples==_undoExamples;
                if (examples!=_restoreExamples && root.Length>0)
                    examples.Children.Add(CopyExample(root+(undo?" -z":" -s"),true));
                string note=examples==_restoreExamples?"可填 gw、复原等名称":undo?"可添加独立命令，例如 撤销、回退":"可添加独立命令，例如 保存布局、记住";
                var hint=MakeText(note,11.5,_c.TextSecondary,FontWeights.Normal,18);
                hint.Margin=new Thickness(0,7,0,6);
                examples.Children.Add(hint);
            }
            if (examples==_saveExamples)
            {
                string command=names.Length>0?names[0]:_alias.Name.Split(',')[0];
                if (command.Length>0) {
                    string prefix=command+(names.Length>0?"":" -s");
                    examples.Children.Add(CopyExample(prefix+" -p",true));
                    examples.Children.Add(CopyExample(prefix+" -g",true));
                }
            }
        }

        private void ShowAlias(string error)
        {
            _commandSwitch.IsChecked=_alias.Enabled;
            _instantSwitch.IsChecked=_alias.Instant;
            FillCommands(_commandName,_restoreExamples,_alias.Name);
            FillCommands(_undoName,_undoExamples,_alias.Undo);
            FillCommands(_saveName,_saveExamples,_alias.Save);
            _commandHint.Text=error ?? (_alias.Enabled ?
                "三组命令独立生效。复原命令加 -z 撤销、加 -s 保存。复原和撤销可加 -i 跳过动画。" :
                "命令已停用，仍可编辑名称。每个命令只能对应一个操作。");
        }

        private void SaveAlias()
        {
            if (_commandName==null || _undoName==null || _saveName==null || _instantSwitch==null) return;
            bool enabled=_commandSwitch.IsChecked==true;
            bool instant=_instantSwitch.IsChecked==true;
            try
            {
                var next=AliasOptions.Parse(_commandName.Text,_undoName.Text,_saveName.Text,false);
                bool same=next.Name==_alias.Name && next.Undo==_alias.Undo && next.Save==_alias.Save;
                if (same && enabled==_alias.Enabled && instant==_alias.Instant) return;
                if (enabled && next.Names.Length==0) throw new ArgumentException("请至少保留一个命令，或关闭命令行功能。");
                if (_aliasStore!=null)
                {
                    _aliasStore.Set(next.Name,next.Undo,next.Save,enabled,instant);
                    _alias=_aliasStore.Load();
                }
                else
                {
                    _alias=AliasOptions.Parse(next.Name,next.Undo,next.Save,enabled || !same);
                    _alias.Hash=enabled?"demo":"";
                    _alias.Instant=instant;
                }
                ShowAlias(null);
                ShowToast(enabled?"命令已保存  ·  共 "+_alias.Names.Length+" 个":"命令设置已保存");
            }
            catch (Exception ex)
            {
                ShowAlias("未保存 · "+ErrorMessage(ex));
                ShowToast(ErrorMessage(ex));
            }
        }

        private FrameworkElement BuildToggleRow(string title, string desc, CheckBox sw)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 5, 0, 5);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(MakeText(title, 12.5, _c.TextPrimary, FontWeights.SemiBold, 0));
            TextBlock d = MakeText(desc, 11.5, _c.TextSecondary, FontWeights.Normal, 17);
            d.Margin = new Thickness(0, 3, 0, 0);
            d.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(d);
            row.Children.Add(left);

            sw.Margin = new Thickness(16, 0, 0, 0);
            sw.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(sw, 1);
            row.Children.Add(sw);
            return row;
        }

        private FrameworkElement BuildFieldRow(string title, string desc, TextBox box, string unit)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 6, 0, 6);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(MakeText(title, 12.5, _c.TextPrimary, FontWeights.SemiBold, 0));
            TextBlock d = MakeText(desc, 11.5, _c.TextSecondary, FontWeights.Normal, 17);
            d.Margin = new Thickness(0, 3, 0, 0);
            d.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(d);
            row.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Margin = new Thickness(16, 0, 0, 0);
            right.Children.Add(box);
            if (!string.IsNullOrEmpty(unit))
            {
                TextBlock u = MakeText(unit, 11.5, _c.TextSecondary, FontWeights.Normal, 0);
                u.VerticalAlignment = VerticalAlignment.Center;
                u.Margin = new Thickness(7, 0, 0, 0);
                right.Children.Add(u);
            }
            Grid.SetColumn(right, 1);
            row.Children.Add(right);
            return row;
        }

        private FrameworkElement BuildElementRow(string title, string desc, FrameworkElement control)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 6, 0, 6);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(MakeText(title, 12.5, _c.TextPrimary, FontWeights.SemiBold, 0));
            TextBlock d = MakeText(desc, 11.5, _c.TextSecondary, FontWeights.Normal, 17);
            d.Margin = new Thickness(0, 3, 0, 0);
            d.TextWrapping = TextWrapping.Wrap;
            left.Children.Add(d);
            row.Children.Add(left);

            control.VerticalAlignment = VerticalAlignment.Center;
            control.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            return row;
        }

        private void ApplySettingsToUi()
        {
            if (_pollBox == null || _startupSwitch == null) return;
            Library data = _ctl != null ? _ctl.Data : null;
            Options opt = (data != null && data.Settings != null) ? data.Settings : new Options();
            _loadingSettings = true;
            try
            {
                _startupSwitch.IsChecked = opt.Startup;
                _pauseSwitch.IsChecked = opt.Paused;
                _pollBox.Text = opt.Poll > 0 ? opt.Poll.ToString(CultureInfo.InvariantCulture) : "10";
                _stableBox.Text = opt.Stable >= 0 ? opt.Stable.ToString(CultureInfo.InvariantCulture) : "60";
                _hotkeyBox.Text = opt.Hotkey == null ? "" : opt.Hotkey;
                if (_motionCombo != null)
                {
                    _motionCombo.SelectedIndex = (opt.Motion >= 0 && opt.Motion <= 6) ? opt.Motion : 0;
                }
                if (_appearanceCombo != null)
                {
                    _appearanceCombo.SelectedIndex = Options.NormalizeAppearance(opt.Appearance);
                }
                if (_accentCombo != null)
                {
                    _accentCombo.SelectedIndex = Options.NormalizeAccent(opt.Accent);
                }
            }
            finally
            {
                _loadingSettings = false;
            }
        }

        // Event handlers

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            if (_ctl == null || LayoutBusy()) return;
            try
            {
                _ctl.Refresh();
            }
            catch (Exception ex)
            {
                RefreshData();
                ShowError(ErrorMessage(ex), null);
                return;
            }
            RefreshData();
            ShowToast("已重新读取当前桌面布局");
        }

        private FrameworkElement BuildSaveControl(bool dedicated, bool enabled, bool primary)
        {
            var group = new StackPanel { Orientation=Orientation.Horizontal, IsEnabled=enabled };
            var kind = primary ? ButtonKind.Primary : ButtonKind.Secondary;
            var save = MakeButton(dedicated ? "保存专属布局" : "保存通用布局", kind, false,
                dedicated ? (RoutedEventHandler)OnSaveProfileClick : OnSaveGlobalClick);
            save.ToolTip = dedicated ? "仅更新当前屏幕组合，保留通用布局" : "更新通用布局，现有专属布局不变";
            save.Padding = new Thickness(12,8,12,8);
            group.Children.Add(save);
            var arrow = MakeButton("⌄",kind,false,null);
            arrow.Content = new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M1,2 L6,7 L11,2"), Stroke=arrow.Foreground, StrokeThickness=1.6,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round, StrokeLineJoin=PenLineJoin.Round };
            arrow.ToolTip="选择保存范围";
            System.Windows.Automation.AutomationProperties.SetName(arrow,"选择保存范围");
            arrow.Width=36;
            arrow.Padding=new Thickness(0);
            arrow.Margin=new Thickness(3,0,0,0);
            group.Children.Add(arrow);
            var options=new StackPanel();
            var popup = new Popup { PlacementTarget=group, Placement=PlacementMode.Bottom, StaysOpen=false,
                AllowsTransparency=true, Child=MakeCard(options,new Thickness(6),12,0) };
            var common=MakeButton("保存为通用布局", ButtonKind.Secondary,false,delegate(object s,RoutedEventArgs e){
                popup.IsOpen=false; OnSaveGlobalClick(s,e);
            });
            var profile=MakeButton("仅保存当前显示器组合", ButtonKind.Secondary,false,delegate(object s,RoutedEventArgs e){
                popup.IsOpen=false; OnSaveProfileClick(s,e);
            });
            common.ToolTip="所有未设专属布局的屏幕都可使用";
            profile.ToolTip="仅保存当前显示器和主屏，不改动通用布局";
            common.Margin=new Thickness(0,0,0,5);
            options.Children.Add(common);
            options.Children.Add(profile);
            options.PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if (e.Key==Key.Escape) { popup.IsOpen=false; arrow.Focus(); e.Handled=true; }
            };
            arrow.Click+=delegate { popup.IsOpen=true; (dedicated ? profile : common).Focus(); };
            group.Unloaded+=delegate { popup.IsOpen=false; };
            return group;
        }

        private void OnSaveGlobalClick(object sender, RoutedEventArgs e)
        {
            if (_ctl != null) RunAction(_ctl.SaveGlobal, "已保存通用布局，专属布局保持不变");
        }

        private void OnSaveProfileClick(object sender, RoutedEventArgs e)
        {
            if (_ctl != null) RunAction(_ctl.SaveProfile, "已保存当前屏幕组合的专属布局");
        }

        private void OnRestoreClick(object sender, RoutedEventArgs e)
        {
            if (_ctl == null) return;
            RunLayoutAction(() => _ctl.RestoreAsync());
        }

        private void OnUndoClick(object sender, RoutedEventArgs e)
        {
            if (_ctl == null) return;
            RunLayoutAction(() => _ctl.UndoAsync());
        }

        private void OnSettingToggleClick(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings || _committing) return;
            _settingsDirty=true;
            CommitSettings(true);
        }

        private void OnSettingTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loadingSettings || _committing) return;
            _settingsDirty=true;
            if (_editDelay==null) {
                _editDelay=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(650)};
                _editDelay.Tick+=delegate { _editDelay.Stop(); CommitSettings(false); };
            }
            _editDelay.Stop();
            _editDelay.Start();
            if(_saveHint!=null)_saveHint.Text="正在编辑…";
        }

        private void OnSettingSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingSettings || _committing) return;
            _settingsDirty=true;
            if(_pendingChoice)return;
            _pendingChoice=true;
            // Let the popup finish closing before replacing theme-dependent controls.
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind,new Action(delegate {
                _pendingChoice=false; CommitSettings(true);
            }));
        }

        private void CommitSettings(bool finish)
        {
            if (!_settingsDirty || _committing || _loadingSettings || _ctl==null || _motionCombo==null) return;
            if(_editDelay!=null)_editDelay.Stop();
            _committing=true;
            try {
                Options old=_ctl.Data.Settings;
                Options opt=Codec.Copy<Options>(old);
                int poll,stable;
                string problem=null;
                if(int.TryParse(_pollBox.Text.Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out poll) && poll>=1 && poll<=1440)
                    opt.Poll=poll;
                else problem="检查间隔应为 1 到 1440 分钟";
                if(int.TryParse(_stableBox.Text.Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out stable) && stable>=0 && stable<=10080)
                    opt.Stable=stable;
                else problem="稳定时长应为 0 到 10080 分钟";
                uint mods,vk;string canonical,error;
                if (Controller.TryParseHotkey(_hotkeyBox.Text.Trim(),out mods,out vk,out canonical,out error))
                    opt.Hotkey=canonical;
                else problem=error;
                if(problem!=null && !finish) {
                    if(_saveHint!=null)_saveHint.Text=problem;
                    return;
                }
                opt.Startup=_startupSwitch.IsChecked==true;
                opt.Paused=_pauseSwitch.IsChecked==true;
                opt.Motion=Math.Max(0,Math.Min(6,_motionCombo.SelectedIndex));
                opt.Appearance=Options.NormalizeAppearance(_appearanceCombo.SelectedIndex);
                opt.Accent=Options.NormalizeAccent(_accentCombo.SelectedIndex);
                if (old.Startup!=opt.Startup || old.Paused!=opt.Paused || old.Poll!=opt.Poll ||
                    old.Stable!=opt.Stable || old.Hotkey!=opt.Hotkey || old.Motion!=opt.Motion ||
                    old.Appearance!=opt.Appearance || old.Accent!=opt.Accent)
                    _ctl.Configure(opt);
                _settingsDirty=false;
                bool dark;int accent;
                ResolveAppearance(_ctl,out dark,out accent);
                if(dark!=_dark || accent!=_accent) {
                    double offset=_contentScroll.VerticalOffset;
                    RebuildUi(dark,accent,_page);
                    _contentScroll.ScrollToVerticalOffset(offset);
                }
                else if(finish) {
                    ApplySettingsToUi();
                    if(_page!=3) RefreshData();
                }
                if(_saveHint!=null) _saveHint.Text="已自动保存  ·  "+DateTime.Now.ToString("HH:mm:ss");
                if(problem!=null)ShowToast(problem+"，该项已恢复原值");
                UpdateSidebar();
            } catch(Exception ex) {
                _settingsDirty=false;
                ApplySettingsToUi();
                if(_saveHint!=null)_saveHint.Text="设置未保存";
                ShowToast("未保存："+ErrorMessage(ex));
            } finally {_committing=false;}
        }

        private void OnExitClick(object sender, RoutedEventArgs e)
        {
            if (_ctl == null) return;
            CommitSettings(true);
            ShowConfirm("退出后台？", "退出后将暂停检查并停用快捷键，再次打开程序即可恢复。", "退出后台", true, delegate
            {
                try
                {
                    _exiting = true;
                    _ctl.Exit();
                    if (_ctl.Demo)
                    {
                        _exiting = false;
                        RefreshData();
                    }
                }
                catch (Exception ex)
                {
                    _exiting = false;
                    ShowError(ErrorMessage(ex), null);
                }
            });
        }

        private void ConfirmUseHistory(Layout item, bool useCommon = false)
        {
            if (item == null) return;
            string when = FormatTime(item.Utc);
            string msg = "将桌面图标恢复为 " + when + " 的快照（" + CountIcons(item).ToString(CultureInfo.InvariantCulture) + " 个图标、" + CountScreens(item).ToString(CultureInfo.InvariantCulture) + " 块屏幕），并设为当前组合的正确布局。恢复后可通过「撤销」回到原位置。此次恢复不会写入历史记录。";
            if (useCommon) msg = "按当前显示器适配通用布局，并将结果保存为当前组合的专属布局。原有通用布局保持不变。";
            ShowConfirm(useCommon ? "应用通用布局？" : "恢复这份布局？", msg, "确认恢复", false, delegate
            {
                RunLayoutAction(() => useCommon ? _ctl.UseCommonAsync(item) : _ctl.UseHistoryAsync(item));
            });
        }

        private void ConfirmDeleteProfile(Profile p)
        {
            if (p == null) return;
            string title = ProfileTitle(p);
            string msg = "删除「" + title + "」后，将优先匹配同组其他主屏的布局，其次使用通用布局。删除不会移动图标。";
            ShowConfirm("删除专属布局？", msg, "确认删除", true, delegate
            {
                string key = p.Key == null ? "" : p.Key;
                RunAction(delegate { _ctl.RemoveProfile(key); }, "已删除此组合的专属布局");
            });
        }

        private bool LayoutBusy()
        {
            if (!_ctl.IsBusy) return false;
            ShowToast("正在复原，请稍后再操作桌面布局");
            return true;
        }

        private async void RunLayoutAction(Func<Task> action)
        {
            if (LayoutBusy()) return;
            try
            {
                var pending = action();
                if (!pending.IsCompleted) ShowToast("正在复原桌面图标…");
                await pending;
                RefreshData();
                ShowToast(_ctl.Status);
            }
            catch (Exception ex)
            {
                RefreshData();
                ShowError(ErrorMessage(ex), null);
            }
        }

        private void RunAction(Action action, string successToast)
        {
            if (LayoutBusy()) return;
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                RefreshData();
                ShowError(ErrorMessage(ex), null);
                return;
            }
            RefreshData();
            if (!string.IsNullOrEmpty(successToast)) ShowToast(successToast);
        }

        private void ShowToast(string message)
        {
            if (_toast == null || _toastText == null) return;
            _toastText.Text = message;
            _toast.Visibility = Visibility.Visible;
            if (_toastTimer == null)
            {
                _toastTimer = new DispatcherTimer();
                _toastTimer.Interval = TimeSpan.FromMilliseconds(2200);
                _toastTimer.Tick += delegate
                {
                    _toastTimer.Stop();
                    _toast.Visibility = Visibility.Collapsed;
                };
            }
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // Dialog overlay

        private void ShowConfirm(string title, string message, string okText, bool danger, Action onOk)
        {
            if (_overlay == null)
            {
                if (onOk != null) onOk();
                return;
            }
            _dialogTitle.Text = title;
            _dialogMessage.Text = message;
            _dialogOk.Content = okText;
            _dialogOk.Style = _buttonStyles[danger ? ButtonKind.DangerSolid : ButtonKind.Primary];
            _dialogCancel.Visibility = Visibility.Visible;
            _dialogCancel.Content = "取消";
            _dialogAction = onOk;
            _dialogAfterClose = null;
            _overlay.Visibility = Visibility.Visible;
            if (danger) _dialogCancel.Focus();
            else _dialogOk.Focus();
        }

        private void ShowError(string message, Action afterClose)
        {
            if (_overlay == null)
            {
                if (afterClose != null) afterClose();
                return;
            }
            _dialogTitle.Text = "操作未完成";
            _dialogMessage.Text = string.IsNullOrEmpty(message) ? "操作未能完成，请稍后重试。" : message;
            _dialogOk.Content = "知道了";
            _dialogOk.Style = _buttonStyles[ButtonKind.Primary];
            _dialogCancel.Visibility = Visibility.Collapsed;
            _dialogAction = null;
            _dialogAfterClose = afterClose;
            _overlay.Visibility = Visibility.Visible;
            _dialogOk.Focus();
        }

        private void HideDialog()
        {
            _dialogAction = null;
            _dialogAfterClose = null;
            if (_overlay != null) _overlay.Visibility = Visibility.Collapsed;
        }

        private void OnDialogOkClick(object sender, RoutedEventArgs e)
        {
            Action act = _dialogAction;
            Action after = _dialogAfterClose;
            _dialogAction = null;
            _dialogAfterClose = null;
            if (_overlay != null) _overlay.Visibility = Visibility.Collapsed;
            if (act != null)
            {
                act();
            }
            else if (after != null)
            {
                after();
            }
        }

        private void OnDialogCancelClick(object sender, RoutedEventArgs e)
        {
            if (_overlay == null) return;
            bool errorOnly = _dialogCancel.Visibility != Visibility.Visible;
            Action after = errorOnly ? _dialogAfterClose : null;
            _dialogAction = null;
            _dialogAfterClose = null;
            _overlay.Visibility = Visibility.Collapsed;
            if (after != null) after();
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_overlay == null || _overlay.Visibility != Visibility.Visible) return;
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (_dialogCancel.Visibility == Visibility.Visible)
                {
                    _dialogAction = null;
                    _dialogAfterClose = null;
                    _overlay.Visibility = Visibility.Collapsed;
                }
                else
                {
                    OnDialogCancelClick(null, null);
                }
            }
        }
    }
}
