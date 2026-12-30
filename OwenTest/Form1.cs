using GMap.NET;
using GMap.NET.MapProviders;
using GMap.NET.WindowsForms;
using GMap.NET.WindowsForms.Markers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using MaterialSkin;
using MaterialSkin.Controls;

namespace SimpleParser
{
    public partial class Form1 : MaterialForm
    {
        // ---------- Элементы UI ----------
        private Label titleLabel;
        private PictureBox logoPictureBox;
        private Label lblAuthStatus;
        private TextBox txtLogin;
        private TextBox txtPassword;
        private Button btnLogin;
        private Button btnLogout;
        private Label lblOnlineDevices;
        private Label lblLastUpdate;
        private FlowLayoutPanel devicesStatusPanel;
        private Button btnRefreshStatus;
        private Button btnSettings;
        private ComboBox cbDevices;
        private GMapControl gmap;
        private Button btnRefresh;
        private RadioButton rbWeek;
        private RadioButton rbDay;
        private Chart chartCO, chartSO2, chartNO2, chartDust;
        private FlowLayoutPanel leftFlow;
        private Panel dataCardsPanel;
        private FlowLayoutPanel flowCards;
        private ComboBox cbHistoryDevice;
        private DataGridView dgvHistory;
        private Label lblHistoryStats;
        private TabControl mainTabControl;

        // ---------- API и данные ----------
        private OwenCloudApiClient _apiClient;
        private bool _isAuthenticated = false;
        private List<DeviceGroup> _deviceGroups = new List<DeviceGroup>();
        private DeviceGroup _currentGroup;
        private Dictionary<string, DeviceData> _groupDataCache = new Dictionary<string, DeviceData>();

        // ===== ИМЕНА ПАРАМЕТРОВ В OWENCLOUD =====
        private const string P_T1 = "T1";
        private const string P_T2 = "T2";
        private const string P_CO_REG1 = "CO_reg1";
        private const string P_CO_REG2 = "CO_reg2";
        private const string P_SO_REG1 = "SO_reg1";
        private const string P_SO_REG2 = "SO_reg2";
        private const string P_NO_REG1 = "NO_reg1";
        private const string P_NO_REG2 = "NO_reg2";
        private const string P_PM25_REG1 = "PM25_reg1";
        private const string P_PM25_REG2 = "PM25_reg2";
        private const string P_RELAY = "Relay";

        private double sensorLat = 55.7558;
        private double sensorLng = 37.6173;
        private const double CENTER_LAT = 55.7558;
        private const double CENTER_LNG = 37.6173;
        private GMapOverlay markersOverlay;
        private DateTime _lastUpdateTime = DateTime.MinValue;
        private DatabaseHelper _dbHelper;

        // ===== ЦВЕТОВАЯ ПАЛИТРА =====
        private readonly Color bgColor = Color.FromArgb(240, 245, 252);
        private readonly Color cardBg = Color.White;
        private readonly Color cardBorder = Color.FromArgb(226, 232, 240);
        private readonly Color textColor = Color.FromArgb(25, 54, 93);
        private readonly Color secondaryText = Color.FromArgb(113, 131, 155);
        private readonly Color accentGreen = Color.FromArgb(16, 185, 129);
        private readonly Color accentRed = Color.FromArgb(239, 68, 68);
        private readonly Color accentBlue = Color.FromArgb(23, 100, 192);
        private readonly Color accentOrange = Color.FromArgb(245, 158, 11);
        private readonly Color attentionColor = Color.FromArgb(220, 38, 38);
        private readonly Color relayOnColor = Color.FromArgb(16, 185, 129);
        private readonly Color relayOffColor = Color.FromArgb(156, 163, 175);
        private readonly Color headerBg = Color.FromArgb(15, 23, 42);
        private readonly Color tabActive = Color.FromArgb(59, 130, 246);
        private readonly Color tabInactive = Color.FromArgb(148, 163, 184);

        public Form1()
        {
            InitializeComponent();
            var skinManager = MaterialSkin.MaterialSkinManager.Instance;
            SetupFormStyle();
            CreateTabLayout();
            _apiClient = new OwenCloudApiClient();
            _dbHelper = new DatabaseHelper();
        }

        // ================================================================
        //  СТИЛИЗАЦИЯ
        // ================================================================
        private void StyleButton(Button btn, Color baseColor)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.ForeColor = Color.White;
            btn.Cursor = Cursors.Hand;
            btn.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btn.BackColor = baseColor;
            btn.Tag = baseColor;

            btn.MouseEnter += (s, e) => btn.BackColor = ControlPaint.Light(baseColor, 0.15f);
            btn.MouseLeave += (s, e) => btn.BackColor = baseColor;
        }

        private void StyleCard(Panel panel, int cornerRadius = 12)
        {
            panel.BackColor = cardBg;
            panel.Tag = cornerRadius;
            panel.Paint -= CardPanel_Paint;
            panel.Paint += CardPanel_Paint;
            panel.Invalidate();
        }

        private void CardPanel_Paint(object sender, PaintEventArgs e)
        {
            if (!(sender is Panel p)) return;
            int radius = p.Tag is int r ? r : 12;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Тень
            using (var shadow = new SolidBrush(Color.FromArgb(25, 0, 0, 0)))
            {
                var shadowRect = new Rectangle(3, 4, p.Width - 6, p.Height - 6);
                using (var shadowPath = GetRoundedRectPath(shadowRect, radius))
                    e.Graphics.FillPath(shadow, shadowPath);
            }

            // Основная панель
            using (var path = GetRoundedRectPath(new Rectangle(0, 0, p.Width - 1, p.Height - 1), radius))
            using (var brush = new SolidBrush(cardBg))
                e.Graphics.FillPath(brush, path);

            // Тонкая рамка
            using (var path = GetRoundedRectPath(new Rectangle(0, 0, p.Width - 1, p.Height - 1), radius))
            using (var pen = new Pen(cardBorder, 1))
                e.Graphics.DrawPath(pen, path);
        }

        private void StyleTextBox(TextBox tb)
        {
            tb.BackColor = Color.FromArgb(248, 250, 252);
            tb.ForeColor = textColor;
            tb.BorderStyle = BorderStyle.None;
            tb.Font = new Font("Segoe UI", 10F);
            tb.Tag = true;
            tb.Paint -= TextBox_Paint;
            tb.Paint += TextBox_Paint;
        }

        private void TextBox_Paint(object sender, PaintEventArgs e)
        {
            if (!(sender is TextBox tb)) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(200, 205, 215), 1))
                e.Graphics.DrawRectangle(pen, 0, 0, tb.Width - 1, tb.Height - 1);
        }

        private void StyleComboBox(ComboBox cb)
        {
            cb.BackColor = Color.White;
            cb.ForeColor = textColor;
            cb.FlatStyle = FlatStyle.Standard;
            cb.Font = new Font("Segoe UI", 10F);
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
        }

        private void SetupFormStyle()
        {
            this.Text = "Монитор качества воздуха";
            this.MinimumSize = new Size(1300, 700);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = bgColor;
            this.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
        }

        private void CreateTabLayout()
        {
            // Создаём TabControl с видимыми вкладками
            mainTabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                Appearance = TabAppearance.Normal,
                DrawMode = TabDrawMode.Normal
            };

            // Настраиваем стиль вкладок
            mainTabControl.ItemSize = new Size(120, 40);
            mainTabControl.SizeMode = TabSizeMode.Fixed;

            // Создаём вкладки
            var tabMain = CreateTabPage("🏠 Главная", SetupMainTab);
            var tabMap = CreateTabPage("🗺️ Карта", SetupMapTab);
            var tabHistory = CreateTabPage("📊 История", SetupHistoryTab);

            mainTabControl.TabPages.Add(tabMain);
            mainTabControl.TabPages.Add(tabMap);
            mainTabControl.TabPages.Add(tabHistory);

            // Обработчик переключения вкладок
            mainTabControl.SelectedIndexChanged += MainTabControl_SelectedIndexChanged;

            this.Controls.Add(mainTabControl);
        }

        private void MainTabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (mainTabControl?.SelectedTab == null) return;
            string tabName = mainTabControl.SelectedTab.Text;

            if (tabName.Contains("Карта") && _currentGroup != null)
            {
                gmap.PerformLayout();
                gmap.Refresh();

                RefreshMapTabUI();
                UpdateAllMarkers();
            }
            else if (tabName.Contains("История") && cbHistoryDevice?.SelectedItem != null)
            {
                LoadLastMeasurements();
            }
        }

        private TabPage CreateTabPage(string title, Action<TabPage> setup)
        {
            var page = new TabPage(title)
            {
                BackColor = bgColor,
                Padding = new Padding(10)
            };
            setup(page);
            return page;
        }
        private void MakeRounded(Control control, int radius, Color borderColor)
        {
            void UpdateRegion()
            {
                if (control.Width <= 0 || control.Height <= 0)
                    return;

                using (GraphicsPath path = new GraphicsPath())
                {
                    int d = radius * 2;

                    path.AddArc(0, 0, d, d, 180, 90);
                    path.AddArc(control.Width - d - 1, 0, d, d, 270, 90);
                    path.AddArc(control.Width - d - 1,
                        control.Height - d - 1, d, d, 0, 90);
                    path.AddArc(0, control.Height - d - 1, d, d, 90, 90);

                    path.CloseFigure();

                    Region oldRegion = control.Region;
                    control.Region = new Region(path);
                    oldRegion?.Dispose();
                }
            }

            control.Resize += (s, e) => UpdateRegion();

            control.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (GraphicsPath path = new GraphicsPath())
                {
                    int d = radius * 2;
                    int w = control.Width - 1;
                    int h = control.Height - 1;

                    if (w <= d || h <= d)
                        return;

                    path.AddArc(0, 0, d, d, 180, 90);
                    path.AddArc(w - d, 0, d, d, 270, 90);
                    path.AddArc(w - d, h - d, d, d, 0, 90);
                    path.AddArc(0, h - d, d, d, 90, 90);
                    path.CloseFigure();

                    using (Pen pen = new Pen(borderColor, 1))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            };

            UpdateRegion();
        }

        // ================================================================
        //  ВКЛАДКА "ГЛАВНАЯ"
        // ================================================================
        private void SetupMainTab(TabPage page)
        {
            // Основной контейнер
            TableLayoutPanel mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(20),
                BackColor = bgColor
            };

            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // =========================
            // ВЕРХНЯЯ ШАПКА
            // =========================

            Panel headerPanel = new Panel
            {
                Dock = DockStyle.Fill
            };

            headerPanel.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (var brush = new LinearGradientBrush(
                    headerPanel.ClientRectangle,
                    Color.FromArgb(190, 215, 250),
                    Color.FromArgb(65, 140, 225),
                    LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(
                        brush,
                        headerPanel.ClientRectangle);
                }
            };
            MakeRounded(headerPanel, 15, Color.FromArgb(190, 215, 245));

            logoPictureBox = new PictureBox
            {
                Size = new Size(190, 100),
                Location = new Point(15, 10),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };

            var img = OwenTest.Properties.Resources.Uuppo;
            if (img != null)
                logoPictureBox.Image = img;

            titleLabel = new Label
            {
                Text = "🌍 Система мониторинга качества воздуха СМ-10",
                Font = new Font("Segoe UI", 20, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 65, 130),
                Location = new Point(220, 40),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            headerPanel.Controls.Add(logoPictureBox);
            headerPanel.Controls.Add(titleLabel);

            mainLayout.Controls.Add(headerPanel, 0, 0);

            // =========================
            // ОСНОВНАЯ ОБЛАСТЬ
            // =========================

            Panel contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = bgColor
            };

            // Разделяем область на левую и правую части
            TableLayoutPanel contentLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = bgColor
            };

            contentLayout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 42));

            contentLayout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 58));

            contentLayout.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            // =========================
            // ЛЕВАЯ ЧАСТЬ
            // =========================

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = bgColor,
                Padding = new Padding(10)
            };

            // Авторизация
            Panel authPanel = CreateVerticalAuthPanel();
            authPanel.Margin = new Padding(0, 5, 0, 15);

            flow.Controls.Add(authPanel);

            // Карточка информации о приборах
            Panel infoPanel = new Panel
            {
                Width = 450,
                Height = 100,
                Margin = new Padding(0, 0, 0, 15),
                BackColor = cardBg
            };

            StyleCard(infoPanel, 12);
            MakeRounded(infoPanel, 15, Color.FromArgb(200, 220, 245));

            Label onlineTitle = new Label
            {
                Text = "Приборы онлайн:",
                Font = new Font("Segoe UI", 10),
                ForeColor = secondaryText,
                Location = new Point(20, 20),
                AutoSize = true
            };

            lblOnlineDevices = new Label
            {
                Text = "0",
                Font = new Font("Segoe UI", 23, FontStyle.Bold),
                ForeColor = accentBlue,
                Location = new Point(20, 48),
                AutoSize = true
            };

            Label updateTitle = new Label
            {
                Text = "Последнее обновление:",
                Font = new Font("Segoe UI", 10),
                ForeColor = secondaryText,
                Location = new Point(230, 20),
                AutoSize = true
            };

            lblLastUpdate = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = textColor,
                Location = new Point(230, 48),
                AutoSize = true
            };

            infoPanel.Controls.Add(onlineTitle);
            infoPanel.Controls.Add(lblOnlineDevices);
            infoPanel.Controls.Add(updateTitle);
            infoPanel.Controls.Add(lblLastUpdate);

            flow.Controls.Add(infoPanel);

            // =========================
            // КНОПКИ
            // =========================

            FlowLayoutPanel buttonRowPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 15)
            };

            btnRefreshStatus = new MaterialButton
            {
                Text = "🔄 Обновить",
                Type = MaterialButton.MaterialButtonType.Contained,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Width = 180,
                Height = 45,
                Margin = new Padding(0, 0, 10, 0)
            };

            StyleButton(btnRefreshStatus, accentBlue);
            MakeRounded(btnRefreshStatus, 8, accentBlue);
            btnRefreshStatus.Click += async (s, e) =>
                await RefreshAllDataAsync();

            btnSettings = new MaterialButton
            {
                Text = "⚙ Настройки",
                Type = MaterialButton.MaterialButtonType.Contained,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Width = 170,
                Height = 45,
                Margin = new Padding(0)
            };

            StyleButton(btnSettings, accentBlue);
            MakeRounded(btnSettings, 8, accentBlue);

            btnSettings.Click += BtnSettings_Click;

            buttonRowPanel.Controls.Add(btnRefreshStatus);
            buttonRowPanel.Controls.Add(btnSettings);

            flow.Controls.Add(buttonRowPanel);

            // Список состояния приборов
            devicesStatusPanel = new FlowLayoutPanel
            {
                Height = 400,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 10)
            };

            flow.Controls.Add(devicesStatusPanel);

            // =========================
            // ПРАВАЯ ЧАСТЬ - КАРТИНКА
            // =========================

            Panel picturePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = bgColor,
                Padding = new Padding(20, 30, 5, 30)
            };

            RoundedPictureBox rightPicture = new RoundedPictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                CornerRadius = 40,
                BorderStyle = BorderStyle.None
            };

            string imagePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "chist.png");

            if (File.Exists(imagePath))
            {
                using (var image = Image.FromFile(imagePath))
                {
                    rightPicture.Image = new Bitmap(image);
                }
            }

            picturePanel.Controls.Add(rightPicture);
            //MakeRounded(rightPicture, 10, accentBlue);
            //rightPicture.BorderStyle = BorderStyle.None;
            

            // Добавляем две части
            contentLayout.Controls.Add(flow, 0, 0);
            contentLayout.Controls.Add(picturePanel, 1, 0);

            contentPanel.Controls.Add(contentLayout);

            mainLayout.Controls.Add(contentPanel, 0, 1);

            page.Controls.Add(mainLayout);

            // =========================
            // АДАПТАЦИЯ ПРИ ИЗМЕНЕНИИ РАЗМЕРА
            // =========================

            flow.Resize += (s, e) =>
            {
                int width = Math.Max(300, flow.ClientSize.Width - 45);

                authPanel.Width = width;
                infoPanel.Width = width;
                devicesStatusPanel.Width = width;
            };
        }
        private void RoundPicture(PictureBox picture, int radius)
        {
            if (picture.Width <= 0 || picture.Height <= 0)
                return;

            int r = Math.Min(radius, Math.Min(picture.Width, picture.Height) / 2);

            using (GraphicsPath path = new GraphicsPath())
            {
                int d = r * 2;

                path.AddArc(0, 0, d, d, 180, 90);
                path.AddArc(picture.Width - d, 0, d, d, 270, 90);
                path.AddArc(picture.Width - d, picture.Height - d, d, d, 0, 90);
                path.AddArc(0, picture.Height - d, d, d, 90, 90);

                path.CloseFigure();

                picture.Region?.Dispose();
                picture.Region = new Region(path);
            }
        }
        private Panel CreateVerticalAuthPanel()
        {
            // Карточка авторизации
            Panel panel = new Panel
            {
                Width = 450,
                Height = 235,
                BackColor = cardBg,
                Padding = new Padding(0)
            };

            StyleCard(panel, 12);
            MakeRounded(panel, 15, Color.FromArgb(200, 220, 245));

            FlowLayoutPanel vf = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(18),
                BackColor = cardBg
            };

            // =========================
            // ЛОГИН
            // =========================

            Panel loginRow = new Panel
            {
                Height = 42,
                Width = 400,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 8)
            };

            Label loginLabel = new Label
            {
                Text = "Логин:",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = textColor,
                Location = new Point(0, 10),
                AutoSize = true
            };

            txtLogin = new TextBox
            {
                Location = new Point(90, 5),
                Width = 280,
                Height = 30,
                Font = new Font("Segoe UI", 11),
                BorderStyle = BorderStyle.FixedSingle
            };

            txtLogin.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && btnLogin.Visible)
                    btnLogin.PerformClick();
            };

            loginRow.Controls.Add(loginLabel);
            loginRow.Controls.Add(txtLogin);

            vf.Controls.Add(loginRow);

            // =========================
            // ПАРОЛЬ
            // =========================

            Panel passRow = new Panel
            {
                Height = 42,
                Width = 400,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 8)
            };

            Label passLabel = new Label
            {
                Text = "Пароль:",
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = textColor,
                Location = new Point(0, 10),
                AutoSize = true
            };

            txtPassword = new TextBox
            {
                Location = new Point(90, 5),
                Width = 280,
                Height = 30,
                Font = new Font("Segoe UI", 11),
                PasswordChar = '•',
                BorderStyle = BorderStyle.FixedSingle
            };

            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && btnLogin.Visible)
                    btnLogin.PerformClick();
            };

            passRow.Controls.Add(passLabel);
            passRow.Controls.Add(txtPassword);

            vf.Controls.Add(passRow);

            // =========================
            // КНОПКИ ВХОДА И ВЫХОДА
            // =========================

            Panel btnRow = new Panel
            {
                Height = 48,
                Width = 400,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 5)
            };

            btnLogin = new MaterialButton
            {
                Text = "↪ ВОЙТИ",
                Type = MaterialButton.MaterialButtonType.Contained,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                //Width = 350,
                //Height = 45,
                //Location = new Point(0, 0)
                Dock = DockStyle.Fill
            };

            StyleButton(btnLogin, accentBlue);
            MakeRounded(btnLogin, 10, accentBlue);
            btnLogin.Click += BtnLogin_Click;

            btnLogout = new MaterialButton
            {
                Text = "ВЫЙТИ",
                Type = MaterialButton.MaterialButtonType.Contained,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                //Width = 350,
                //Height = 45,
                //Location = new Point(0, 0),
                Dock = DockStyle.Fill,
                Visible = false
            };

            StyleButton(btnLogout, accentBlue);
            MakeRounded(btnLogout, 10, accentBlue);
            btnLogout.Click += BtnLogout_Click;

            btnRow.Controls.Add(btnLogin);
            btnRow.Controls.Add(btnLogout);

            vf.Controls.Add(btnRow);

            // =========================
            // СТАТУС АВТОРИЗАЦИИ
            // =========================

            lblAuthStatus = new Label
            {
                Text = "○ Не авторизован",
                Font = new Font("Segoe UI", 10),
                ForeColor = secondaryText,
                AutoSize = true,
                Margin = new Padding(0, 3, 0, 0)
            };

            vf.Controls.Add(lblAuthStatus);

            // =========================
            // АДАПТАЦИЯ ШИРИНЫ
            // =========================

            vf.Resize += (s, e) =>
            {
                int width = vf.ClientSize.Width - vf.Padding.Horizontal;

                foreach (Control c in vf.Controls)
                {
                    if (c is Panel p)
                        p.Width = width;
                }

                txtLogin.Width = Math.Max(100, loginRow.Width - 105);
                txtPassword.Width = Math.Max(100, passRow.Width - 105);

                //btnLogin.Width = Math.Max(150, btnRow.Width);
                //btnLogout.Width = Math.Max(150, btnRow.Width);
                btnRow.Width = width;
            };

            panel.Controls.Add(vf);

            return panel;
        }

        // ================================================================
        //  ВКЛАДКА "КАРТА"
        // ================================================================
        private void SetupMapTab(TabPage page)
        {
            TableLayoutPanel mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(10)
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));

            leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = bgColor,
                Padding = new Padding(5)
            };

            // Панель выбора устройства
            Panel devicePanel = new Panel { Height = 60, Margin = new Padding(0, 0, 0, 10) };
            devicePanel.Paint += (s, e) => DrawRoundedPanel(s, e);
            devicePanel.Controls.Add(new Label { Text = "Выберите прибор:", ForeColor = secondaryText, Location = new Point(0, 18), AutoSize = true, Font = new Font("Segoe UI", 11F) });
            cbDevices = new ComboBox
            {
                Location = new Point(150, 18),
                Size = new Size(100, 35),
                BackColor = Color.White,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = false,
                Font = new Font("Segoe UI", 11F),
                DropDownHeight = 200
            };
            StyleComboBox(cbDevices);
            cbDevices.SelectedIndexChanged += CbDevices_SelectedIndexChanged;
            devicePanel.Controls.Add(cbDevices);

            // Панель периода
            Panel periodPanel = new Panel { Height = 45, Margin = new Padding(0, 0, 0, 10) };
            periodPanel.Paint += (s, e) => DrawRoundedPanel(s, e);
            periodPanel.Controls.Add(new Label { Text = "Период:", ForeColor = secondaryText, Location = new Point(0, 12), AutoSize = true, Font = new Font("Segoe UI", 10F) });
            rbWeek = new RadioButton { Text = "Неделя", Location = new Point(70, 12), AutoSize = true, Checked = true, Font = new Font("Segoe UI", 9F) };
            rbDay = new RadioButton { Text = "24 часа", Location = new Point(160, 12), AutoSize = true, Font = new Font("Segoe UI", 9F) };
            rbWeek.CheckedChanged += (s, e) => { if (rbWeek.Checked) LoadAllCharts(); };
            rbDay.CheckedChanged += (s, e) => { if (rbDay.Checked) LoadAllCharts(); };
            periodPanel.Controls.Add(rbWeek);
            periodPanel.Controls.Add(rbDay);

            // Карточки данных (2x3 сетка) — БЕЗ фиксированной высоты
            dataCardsPanel = CreateDataCardsPanel();

            // Графики
            chartCO = CreateSubstanceChart("CO - угарный газ (мг/м³)", "CO");
            chartSO2 = CreateSubstanceChart("SO₂ - оксид серы (мг/м³)", "SO2");
            chartNO2 = CreateSubstanceChart("NO₂ - оксид азота (мг/м³)", "NO2");
            chartDust = CreateSubstanceChart("PM2.5 - запыленность (мг/м³)", "PM2.5");

            leftFlow.Controls.Add(devicePanel);
            leftFlow.Controls.Add(periodPanel);
            //leftFlow.Controls.Add(dataCardsPanel);
            leftFlow.Controls.Add(chartCO);
            leftFlow.Controls.Add(chartSO2);
            leftFlow.Controls.Add(chartNO2);
            //leftFlow.Controls.Add(chartDust);

            leftFlow.Resize += (s, e) =>
            {
                int w = leftFlow.Width - 20;
                devicePanel.Width = w;
                cbDevices.Width = Math.Max(100, w - 140);
                periodPanel.Width = w;
                foreach (Chart ch in new[] { chartCO, chartSO2, chartNO2, chartDust })
                    if (ch != null) ch.Width = w;
                if (dataCardsPanel != null)
                {
                    dataCardsPanel.Width = w;
                    UpdateDataCardsWidth();
                }
            };

            Panel rightPanel = new Panel { Dock = DockStyle.Fill, BackColor = bgColor };
            gmap = new GMapControl
            {
                Dock = DockStyle.Fill,
                MapProvider = OpenStreetMapProvider.Instance,
                Position = new PointLatLng(sensorLat, sensorLng),
                Zoom = 10,
                MinZoom = 2,
                MaxZoom = 18,
                DragButton = MouseButtons.Left,
                CanDragMap = true
            };
            GMap.NET.GMaps.Instance.Mode = AccessMode.ServerOnly;
            markersOverlay = new GMapOverlay("sensors");
            gmap.Overlays.Add(markersOverlay);
            GMapProvider.UserAgent = "AirQualityMonitorApp/1.0";

            btnRefresh = new Button
            {
                Text = "🔄 Обновить данные",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = accentBlue,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Dock = DockStyle.Bottom,
                Height = 50
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += BtnRefresh_Click;

            rightPanel.Controls.Add(gmap);
            //rightPanel.Controls.Add(btnRefresh);

            mainLayout.Controls.Add(leftFlow, 0, 0);
            mainLayout.Controls.Add(rightPanel, 1, 0);
            page.Controls.Add(mainLayout);
        }

        private Chart CreateSubstanceChart(string title, string subs)
        {
            Chart chart = new Chart
            {
                Height = 240,
                BackColor = cardBg,
                Margin = new Padding(0, 0, 0, 12)
            };

            ChartArea area = new ChartArea
            {
                Name = "MainArea",
                BackColor = Color.FromArgb(248, 250, 252),
                BorderColor = Color.FromArgb(226, 232, 240),
                BorderWidth = 1,

                // Отступы внутри области графика (чтобы линия не прилипала к краям)
                InnerPlotPosition = new ElementPosition(10, 10, 85, 80),

                AxisX =
        {
            Title = "Время",
            TitleFont = new Font("Segoe UI", 8, FontStyle.Bold),
            IsLabelAutoFit = false,
            LabelStyle = { Angle = -30, Font = new Font("Segoe UI", 7) },
            LineColor = Color.FromArgb(203, 213, 225),
            MajorGrid = { LineColor = Color.FromArgb(226, 232, 240), LineDashStyle = ChartDashStyle.Dash },
            MajorTickMark = { Enabled = false },
            Minimum = 0
        },
                AxisY =
        {
            LineColor = Color.FromArgb(203, 213, 225),
            MajorGrid = { LineColor = Color.FromArgb(226, 232, 240), LineDashStyle = ChartDashStyle.Dash },
            MajorTickMark = { Enabled = false },
            Minimum = 0,  // Газы не могут быть отрицательными
            LabelStyle = { Font = new Font("Segoe UI", 7) }
        }
            };
            chart.ChartAreas.Add(area);

            // Линия с маркерами (вместо столбцов)
            Series series = new Series
            {
                ChartType = SeriesChartType.Spline,
                BorderWidth = 2,
                Color = accentGreen,
                MarkerStyle = MarkerStyle.Circle,
                MarkerSize = 6,
                MarkerColor = Color.White,
                MarkerBorderColor = accentGreen,
                MarkerBorderWidth = 2
            };
            chart.Series.Add(series);
            chart.Legends.Clear();

            // Заголовок графика
            Title chartTitle = new Title(title, Docking.Top, new Font("Segoe UI", 9, FontStyle.Bold), textColor);
            chartTitle.BackColor = Color.FromArgb(241, 245, 249);
            chartTitle.DockedToChartArea = "MainArea";
            chartTitle.IsDockedInsideChartArea = true;
            chart.Titles.Add(chartTitle);

            return chart;
        }

        private Panel CreateDataCardsPanel()
        {
            // Фиксированная высота — 2 ряда по 140px + отступы
            Panel container = new Panel
            {
                Height = 150,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 10)
            };

            flowCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.Transparent,
                Padding = new Padding(5)
            };

            Panel CreateCard(string title, string unit, Color accentColor, string icon)
            {
                Panel card = new Panel
                {
                    Width = 200,
                    Height = 140,
                    BackColor = cardBg,
                    Margin = new Padding(5)
                };
                card.Paint += (s, e) => DrawRoundedPanel(s, e);

                Label lblIcon = new Label
                {
                    Text = icon,
                    Font = new Font("Segoe UI", 22, FontStyle.Regular),
                    ForeColor = accentColor,
                    Location = new Point(10, 8),
                    AutoSize = true
                };

                Label lblTitle = new Label
                {
                    Text = title,
                    Font = new Font("Segoe UI", 9, FontStyle.Bold),
                    ForeColor = textColor,
                    Location = new Point(10, 55),
                    AutoSize = true
                };

                Label lblValue = new Label
                {
                    Text = "—",
                    Font = new Font("Segoe UI", 16, FontStyle.Bold),
                    ForeColor = accentColor,
                    Location = new Point(10, 70),
                    AutoSize = true
                };

                Label lblUnit = new Label
                {
                    Text = unit,
                    Font = new Font("Segoe UI", 8),
                    ForeColor = secondaryText,
                    Location = new Point(10, 100),
                    AutoSize = true
                };

                Label lblStatus = new Label
                {
                    Text = "Нет данных",
                    Font = new Font("Segoe UI", 7, FontStyle.Italic),
                    ForeColor = secondaryText,
                    Location = new Point(10, 118),
                    AutoSize = true,
                    MaximumSize = new Size(120, 20)
                };

                card.Tag = new CardTags
                {
                    ValueLabel = lblValue,
                    StatusLabel = lblStatus,
                    AccentColor = accentColor
                };

                card.Controls.AddRange(new Control[] { lblIcon, lblTitle, lblValue, lblUnit, lblStatus });
                return card;
            }

            flowCards.Controls.Add(CreateCard("Температура", "°C", accentOrange, "🌡"));
            flowCards.Controls.Add(CreateCard("Влажность", "%", accentBlue, "💧"));
            /*flowCards.Controls.Add(CreateCard("CO", "мг/м³", Color.FromArgb(100, 116, 139), "💨"));
            flowCards.Controls.Add(CreateCard("SO₂", "мг/м³", Color.FromArgb(100, 116, 139), ""));
            flowCards.Controls.Add(CreateCard("NO₂", "мг/м³", Color.FromArgb(100, 116, 139), "🔬"));
            flowCards.Controls.Add(CreateCard("PM2.5", "мг/м³", Color.FromArgb(100, 116, 139), ""));*/

            container.Controls.Add(flowCards);
            return container;
        }

        private class CardTags
        {
            public Label ValueLabel;
            public Label StatusLabel;
            public Color AccentColor;
        }

        private void UpdateDataCardsWidth()
        {
            if (flowCards == null || dataCardsPanel == null) return;
            int w = dataCardsPanel.Width - 20;
            if (w < 1) w = 300;

            // Каждая карточка занимает половину ширины (2 в ряд)
            int cardWidth = (w - 20) / 2;
            if (cardWidth < 200) cardWidth = 200;

            foreach (Control c in flowCards.Controls)
                if (c is Panel p)
                    p.Width = cardWidth;
        }

        private void UpdateDataCards(double temp, double humidity, double co, double so2, double no2, double dust)
        {
            if (flowCards == null || flowCards.Controls.Count < 6) return;

            (string s, Color c) Status(double v, double n, double e) =>
                double.IsNaN(v) ? ("Нет данных", secondaryText) :
                v > e ? ("ВНИМАНИЕ!", attentionColor) : v > n ? ("Повышен", accentOrange) : ("Норма", accentGreen);

            // Температура и влажность — без порогов
            var (s1, c1) = (!double.IsNaN(temp)) ? ($"{temp:F1}°C", accentOrange) : ("Нет данных", secondaryText);
            UpdateSingleCard(flowCards.Controls[0], temp, s1, c1);

            var (s2, c2) = (!double.IsNaN(humidity)) ? ($"{humidity:F1}%", accentBlue) : ("Нет данных", secondaryText);
            UpdateSingleCard(flowCards.Controls[1], humidity, s2, c2);

            // Газы с порогами
            var (s3, c3) = Status(co, 100, 200);
            UpdateSingleCard(flowCards.Controls[2], co, s3, c3);

            var (s4, c4) = Status(so2, 10, 20);
            UpdateSingleCard(flowCards.Controls[3], so2, s4, c4);

            var (s5, c5) = Status(no2, 15, 35);
            UpdateSingleCard(flowCards.Controls[4], no2, s5, c5);

            var (s6, c6) = Status(dust, 15, 35);
            UpdateSingleCard(flowCards.Controls[5], dust, s6, c6);
        }

        private void UpdateSingleCard(Control card, double value, string statusText, Color statusColor)
        {
            if (card?.Tag is CardTags t)
            {
                if (double.IsNaN(value))
                {
                    t.ValueLabel.Text = "—";
                    t.ValueLabel.ForeColor = secondaryText;
                    t.StatusLabel.Text = "Нет данных";
                    t.StatusLabel.ForeColor = secondaryText;
                }
                else
                {
                    t.ValueLabel.Text = value.ToString("F2");
                    t.ValueLabel.ForeColor = t.AccentColor;
                    t.StatusLabel.Text = statusText;
                    t.StatusLabel.ForeColor = statusColor;
                }
            }
        }

        private async void LoadAllCharts()
        {
            if (_currentGroup == null) return;
            bool isWeek = rbWeek.Checked;
            DateTime to = DateTime.Now;
            DateTime from = isWeek ? to.AddDays(-7) : to.AddHours(-24);
            int devId = _currentGroup.MainDevice.Id;
            await LoadChartForSubstance("CO", chartCO, devId, from, to, isWeek);
            await LoadChartForSubstance("SO2", chartSO2, devId, from, to, isWeek);
            await LoadChartForSubstance("NO2", chartNO2, devId, from, to, isWeek);
            await LoadChartForSubstance("PM2.5", chartDust, devId, from, to, isWeek);
        }

        private async Task LoadChartForSubstance(string substance, Chart chart, int deviceId, DateTime from, DateTime to, bool weekly)
        {
            try
            {
                var series = chart.Series[0];
                series.Points.Clear();
                List<(DateTime Period, double AvgValue)> data;
                int max = 0;
                if (weekly)
                {
                    data = _dbHelper.GetDailyAverages(deviceId, substance, from, to);
                    max = (int)Math.Ceiling(data[0].AvgValue * 1.2);
                }
                else
                {
                    data = _dbHelper.GetHourlyAverages(deviceId, substance, from, to);
                    max = (int)Math.Ceiling(data[0].AvgValue * 1.2);
                }
                if (max == 0) max++;

                if (data.Count == 0)
                {
                    series.Points.AddXY("Нет данных", 0);
                    series.Points[0].Color = Color.Gray;
                    // Сбрасываем интервал при отсутствии данных
                    chart.ChartAreas[0].AxisX.IntervalAutoMode = IntervalAutoMode.VariableCount;
                    chart.ChartAreas[0].AxisX.Interval = 0;
                    return;
                }

                foreach (var pt in data)
                {
                    string label = weekly ? pt.Period.ToString("dd.MM") : pt.Period.ToString("HH:mm");
                    series.Points.AddXY(label, pt.AvgValue);
                }

                GetThresholds(substance, out double nMax, out double eMax);
                for (int i = 0; i < series.Points.Count; i++)
                    series.Points[i].Color = GetColorForValue(series.Points[i].YValues[0], nMax, eMax);

                // Автоматический интервал в зависимости от количества точек
                if (data.Count <= 12)
                {
                    chart.ChartAreas[0].AxisX.Interval = 1;
                }
                else
                {
                    chart.ChartAreas[0].AxisX.Interval = Math.Ceiling((double)data.Count / 12);
                }
                chart.ChartAreas[0].AxisX.LabelStyle.Angle = weekly ? -45 : -30;
                chart.ChartAreas[0].AxisY.Maximum = max;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Chart error {substance}: {ex.Message}"); }
        }

        private Color GetColorForValue(double v, double n, double e) => v > e ? Color.Red : v > n ? Color.Orange : Color.Green;
        private void ClearCharts() { foreach (var c in new[] { chartCO, chartSO2, chartNO2, chartDust }) if (c?.Series.Count > 0) c.Series[0].Points.Clear(); }

        // ================================================================
        //  ВКЛАДКА "ИСТОРИЯ"
        // ================================================================
        private void SetupHistoryTab(TabPage page)
        {
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(15)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Panel topPanel = new Panel { Height = 45, Dock = DockStyle.Fill };
            StyleCard(topPanel, 10);
            topPanel.Controls.Add(new Label { Text = "Прибор:", ForeColor = secondaryText, Location = new Point(15, 12), AutoSize = true, Font = new Font("Segoe UI", 10F) });
            cbHistoryDevice = new ComboBox { Location = new Point(80, 8), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 10F), BackColor = Color.White };
            StyleComboBox(cbHistoryDevice);
            topPanel.Controls.Add(cbHistoryDevice);

            Button btnLast = new Button { Text = "Последние", Location = new Point(370, 8), Width = 110, Height = 30 };
            StyleButton(btnLast, accentBlue);
            btnLast.Click += (s, e) => LoadLastMeasurements();
            topPanel.Controls.Add(btnLast);

            Button btnDay = new Button { Text = "За день", Location = new Point(490, 8), Width = 90, Height = 30 };
            StyleButton(btnDay, Color.FromArgb(100, 116, 139));
            btnDay.Click += (s, e) => LoadMeasurementsByPeriod(DateTime.Now.AddDays(-1), DateTime.Now);
            topPanel.Controls.Add(btnDay);

            Button btnWeek = new Button { Text = "За неделю", Location = new Point(590, 8), Width = 100, Height = 30 };
            StyleButton(btnWeek, Color.FromArgb(100, 116, 139));
            btnWeek.Click += (s, e) => LoadMeasurementsByPeriod(DateTime.Now.AddDays(-7), DateTime.Now);
            topPanel.Controls.Add(btnWeek);

            Button btnOllTime = new Button { Text = "За все время", Location = new Point(700, 8), Width = 110, Height = 30 };
            StyleButton(btnOllTime, Color.FromArgb(100, 116, 139));
            btnOllTime.Click += (s, e) => LoadMeasurementsByPeriod(DateTime.MinValue, DateTime.MaxValue);
            topPanel.Controls.Add(btnOllTime);

            Button btnExport = new Button { Text = "📊 Экспорт", Location = new Point(820, 8), Width = 110, Height = 30 };
            StyleButton(btnExport, accentGreen);
            btnExport.Click += BtnExport_Click;
            topPanel.Controls.Add(btnExport);

            layout.Controls.Add(topPanel, 0, 0);

            Panel statsPanel = new Panel { Height = 38, Dock = DockStyle.Fill };
            StyleCard(statsPanel, 10);
            lblHistoryStats = new Label { Text = "Выберите прибор для просмотра данных", Font = new Font("Segoe UI", 10F, FontStyle.Italic), ForeColor = secondaryText, Location = new Point(15, 10), AutoSize = true };
            statsPanel.Controls.Add(lblHistoryStats);
            layout.Controls.Add(statsPanel, 0, 1);

            dgvHistory = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = cardBg,
                BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoGenerateColumns = false,
                Font = new Font("Segoe UI", 9F),
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowTemplate = { Height = 32 }
            };
            dgvHistory.Columns.Add("Timestamp", "Дата и время");
            dgvHistory.Columns.Add("Substance", "Вещество");
            dgvHistory.Columns.Add("Value", "Значение");
            dgvHistory.Columns.Add("Unit", "Ед. изм.");
            dgvHistory.Columns.Add("Status", "Статус");
            dgvHistory.Columns["Timestamp"].Width = 140;
            dgvHistory.Columns["Substance"].Width = 80;
            dgvHistory.Columns["Value"].Width = 80;
            dgvHistory.Columns["Unit"].Width = 60;
            dgvHistory.Columns["Status"].Width = 100;
            dgvHistory.EnableHeadersVisualStyles = false;
            dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvHistory.ColumnHeadersDefaultCellStyle.ForeColor = textColor;
            dgvHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgvHistory.ColumnHeadersHeight = 35;
            dgvHistory.CellFormatting += DgvHistory_CellFormatting;
            layout.Controls.Add(dgvHistory, 0, 2);
            page.Controls.Add(layout);
        }

        private void CbHistoryDevice_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cbHistoryDevice?.SelectedItem is DeviceGroup grp)
                LoadLastMeasurements();
            else
            {
                dgvHistory.Rows.Clear();
                if (lblHistoryStats != null) lblHistoryStats.Text = "Выберите прибор для просмотра данных";
            }
        }

        private void LoadLastMeasurements()
        {
            if (!(cbHistoryDevice?.SelectedItem is DeviceGroup grp)) return;
            dgvHistory.Rows.Clear();
            if (!_groupDataCache.TryGetValue(grp.BaseName, out var data))
            {
                lblHistoryStats.Text = "Нет данных в кеше. Нажмите 'Обновить данные' на вкладке Карта.";
                return;
            }

            string timeStr;
            if (data.LastMeasurementTime.HasValue)
            {
                timeStr = data.LastMeasurementTime.Value.ToString("dd.MM.yyyy HH:mm:ss");
            }
            else
            {
                timeStr = _lastUpdateTime == DateTime.MinValue
                    ? DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")
                    : _lastUpdateTime.ToString("dd.MM.yyyy HH:mm:ss");
            }

            // Температура и влажность — ВСЕГДА показываем
            if (!double.IsNaN(data.Temperature))
                dgvHistory.Rows.Add(timeStr, "Температура", data.Temperature.ToString("F1"), "°C", "—");
            else
                dgvHistory.Rows.Add(timeStr, "Температура", "—", "°C", "Нет данных");

            if (!double.IsNaN(data.Humidity))
                dgvHistory.Rows.Add(timeStr, "Влажность", data.Humidity.ToString("F1"), "%", "—");
            else
                dgvHistory.Rows.Add(timeStr, "Влажность", "—", "%", "Нет данных");

            // Газы — показываем все, даже если 0 (но не NaN)
            if (data.DecodedGases != null)
            {
                foreach (var kv in data.DecodedGases)
                {
                    if (double.IsNaN(kv.Value))
                    {
                        dgvHistory.Rows.Add(timeStr, kv.Key, "—", "мг/м³", "Нет данных");
                        continue;
                    }

                    GetThresholds(kv.Key, out double normalMax, out double elevatedMax);
                    string status = "Норма";
                    if (kv.Value > elevatedMax) status = "ВНИМАНИЕ!";
                    else if (kv.Value > normalMax) status = "Повышен";
                    dgvHistory.Rows.Add(timeStr, kv.Key, kv.Value.ToString("F2"), "мг/м³", status);
                }
            }

            int count = dgvHistory.Rows.Count;
            lblHistoryStats.Text = $"Последнее обновление: {timeStr} | Записей: {count}";
        }

        private void LoadMeasurementsByPeriod(DateTime from, DateTime to)
        {
            if (!(cbHistoryDevice?.SelectedItem is DeviceGroup grp)) return;
            dgvHistory.Rows.Clear();
            var measurements = _dbHelper.GetMeasurementsByDateAndHourRange(grp.MainDevice.Id, from, to, null, null);
            if (measurements.Count == 0)
            {
                lblHistoryStats.Text = $"Нет данных за период с {from:dd.MM.yyyy} по {to:dd.MM.yyyy}";
                return;
            }
            foreach (var m in measurements.OrderByDescending(m => m.Timestamp))
            {
                // Температура и влажность — без статуса, свои единицы измерения
                if (m.Substance == "Температура")
                {
                    dgvHistory.Rows.Add(
                        m.Timestamp.ToString("dd.MM.yyyy HH:mm:ss"),
                        "Температура",
                        m.Value.ToString("F1"),
                        "°C",
                        "—");
                    continue;
                }
                if (m.Substance == "Влажность")
                {
                    dgvHistory.Rows.Add(
                        m.Timestamp.ToString("dd.MM.yyyy HH:mm:ss"),
                        "Влажность",
                        m.Value.ToString("F1"),
                        "%",
                        "—");
                    continue;
                }

                GetThresholds(m.Substance, out double normalMax, out double elevatedMax);
                string status = "Норма";
                if (m.Value > elevatedMax) status = "ВНИМАНИЕ!";
                else if (m.Value > normalMax) status = "Повышен";
                dgvHistory.Rows.Add(m.Timestamp.ToString("dd.MM.yyyy HH:mm:ss"), m.Substance, m.Value.ToString("F2"), "мг/м³", status);
            }
            lblHistoryStats.Text = $"Период: {from:dd.MM.yyyy HH:mm} - {to:dd.MM.yyyy HH:mm} | Записей: {measurements.Count}";
        }

        private void DgvHistory_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var dgv = sender as DataGridView;
            if (dgv == null) return;

            if (dgv.Columns[e.ColumnIndex].Name == "Status")
            {
                string status = e.Value?.ToString() ?? "";
                if (status.Contains("ВНИМАНИЕ")) { e.CellStyle.ForeColor = attentionColor; e.CellStyle.Font = new Font(dgv.Font, FontStyle.Bold); }
                else if (status.Contains("Повышен")) { e.CellStyle.ForeColor = accentOrange; e.CellStyle.Font = new Font(dgv.Font, FontStyle.Bold); }
                else if (status == "Норма") e.CellStyle.ForeColor = accentGreen;
                else if (status == "Нет данных") e.CellStyle.ForeColor = secondaryText;
                // "—" оставляем стандартным цветом
            }

            if (dgv.Columns[e.ColumnIndex].Name == "Substance")
            {
                string substance = e.Value?.ToString() ?? "";
                switch (substance)
                {
                    case "CO": e.CellStyle.ForeColor = Color.Black; break;
                    case "SO2": e.CellStyle.ForeColor = Color.Black; break;
                    case "NO2": e.CellStyle.ForeColor = Color.Black; break;
                    case "PM2.5": e.CellStyle.ForeColor = Color.Black; break;
                    case "Температура": e.CellStyle.ForeColor = Color.Black; break;
                    case "Влажность": e.CellStyle.ForeColor = Color.Black; break;
                }
            }
        }

        private void BtnExport_Click(object sender, EventArgs e)
        {
            if (!(cbHistoryDevice?.SelectedItem is DeviceGroup grp))
            {
                MessageBox.Show("Выберите прибор.", "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (dgvHistory.Rows.Count == 0)
            {
                MessageBox.Show("Нет данных для экспорта.", "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv";
                dlg.FileName = $"History_{grp.BaseName}_{DateTime.Now:yyyyMMdd_HHmmss}";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        if (dlg.FileName.EndsWith(".csv"))
                            ExportToCsv(dgvHistory, dlg.FileName);
                        else
                            ExportToExcel(dgvHistory, dlg.FileName, grp.BaseName);
                        MessageBox.Show($"Экспорт завершён: {dlg.FileName}", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) { MessageBox.Show($"Ошибка экспорта: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        private void ExportToCsv(DataGridView dgv, string filePath)
        {
            using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
            {
                var headers = dgv.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText);
                writer.WriteLine(string.Join(";", headers));
                foreach (DataGridViewRow row in dgv.Rows)
                {
                    var values = row.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString() ?? "");
                    writer.WriteLine(string.Join(";", values));
                }
            }
        }

        private void ExportToExcel(DataGridView dgv, string filePath, string deviceName)
        {
            using (var package = new ExcelPackage())
            {
                var ws = package.Workbook.Worksheets.Add("История");
                ws.Cells[1, 1, 1, dgv.Columns.Count].Merge = true;
                ws.Cells[1, 1].Value = $"История измерений - {deviceName}";
                ws.Cells[1, 1].Style.Font.Size = 14;
                ws.Cells[1, 1].Style.Font.Bold = true;
                ws.Cells[1, 1].Style.Font.Color.SetColor(Color.White);
                ws.Cells[1, 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                ws.Cells[1, 1].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(31, 78, 121));
                ws.Cells[1, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

                for (int col = 0; col < dgv.Columns.Count; col++)
                {
                    ws.Cells[2, col + 1].Value = dgv.Columns[col].HeaderText;
                    ws.Cells[2, col + 1].Style.Font.Bold = true;
                    ws.Cells[2, col + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    ws.Cells[2, col + 1].Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                    ws.Cells[2, col + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 3;
                foreach (DataGridViewRow dgvRow in dgv.Rows)
                {
                    for (int col = 0; col < dgv.Columns.Count; col++)
                        ws.Cells[row, col + 1].Value = dgvRow.Cells[col].Value?.ToString() ?? "";
                    row++;
                }
                ws.Cells.AutoFitColumns();
                package.SaveAs(new FileInfo(filePath));
            }
        }

        // ================================================================
        //  ГРУППИРОВКА ВИРТУАЛЬНЫХ ПРИБОРОВ
        // ================================================================
        private string GetBaseName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? "";
            var m = Regex.Match(name, @"\s*\(\d+\)\s*$");
            return m.Success ? name.Substring(0, m.Index).Trim() : name.Trim();
        }

        private List<DeviceGroup> GroupDevices(List<OwenDevice> devices)
        {
            var dict = new Dictionary<string, DeviceGroup>();
            foreach (var dev in devices)
            {
                string baseName = GetBaseName(dev.Name);
                if (!dict.ContainsKey(baseName))
                    dict[baseName] = new DeviceGroup { BaseName = baseName, Devices = new List<OwenDevice>() };
                dict[baseName].Devices.Add(dev);
            }
            foreach (var g in dict.Values)
                g.MainDevice = g.Devices.FirstOrDefault(d => d.Name.Trim() == g.BaseName) ?? g.Devices.First();
            return dict.Values.ToList();
        }

        // ================================================================
        //  ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ПАРСИНГА (ИСПРАВЛЕНО)
        // ================================================================

        // Поиск параметра с учётом регистра
        private OwenParameter FindParameter(Dictionary<string, OwenParameter> dict, string key)
        {
            if (dict == null || string.IsNullOrEmpty(key)) return null;
            if (dict.TryGetValue(key, out var p)) return p;
            // Пробуем найти без учёта регистра
            var found = dict.FirstOrDefault(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            return found.Value;
        }

        private double TryParseDouble(Dictionary<string, OwenParameter> dict, string key)
        {
            if (dict == null || string.IsNullOrEmpty(key)) return double.NaN;

            // Точное совпадение
            if (dict.TryGetValue(key, out var p) && double.TryParse(p.Value?.Trim(), out double v))
                return v;

            // Без учёта регистра
            var found = dict.FirstOrDefault(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (found.Value != null && double.TryParse(found.Value.Value?.Trim(), out double v2))
                return v2;

            return double.NaN;
        }

        private double TryDecodeGas(Dictionary<string, OwenParameter> dict, string reg1Key, string reg2Key)
        {
            var p1 = FindParam(dict, reg1Key);
            var p2 = FindParam(dict, reg2Key);

            if (p1 == null || p2 == null) return double.NaN;
            if (!int.TryParse(p1.Value?.Trim(), out int r1)) return double.NaN;
            if (!int.TryParse(p2.Value?.Trim(), out int r2)) return double.NaN;

            var decoded = BcdDecoder.Decode(r1, r2);
            return decoded.IsValid ? decoded.Value : double.NaN;
        }

        private OwenParameter FindParam(Dictionary<string, OwenParameter> dict, string key)
        {
            if (dict == null || string.IsNullOrEmpty(key)) return null;
            if (dict.TryGetValue(key, out var p)) return p;
            var found = dict.FirstOrDefault(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            return found.Value;
        }

        private string ExtractRelayState(Dictionary<string, OwenParameter> dict)
        {
            var p = FindParameter(dict, P_RELAY);
            if (p == null) return "неизвестно";
            if (!string.IsNullOrEmpty(p.FormattedValue)) return p.FormattedValue;
            if (double.TryParse(p.Value, out double v)) return v > 0.5 ? "включено" : "выключено";
            return "неизвестно";
        }

        // ================================================================
        //  ОБНОВЛЕНИЕ ДАННЫХ ГРУППЫ
        // ================================================================
        private async Task UpdateGroupDataAsync(DeviceGroup group)
        {
            if (group == null) return;

            var allParams = new Dictionary<string, OwenParameter>();
            double? lat = null, lng = null;

            // Берем время и статус из device/index (уже загружены)
            var mainDevice = group.MainDevice;
            DateTime? lastTime = mainDevice.LastMeasurementTime;
            bool isOnline = mainDevice.IsOnlineDevice;
            bool hasAlarm = mainDevice.HasActiveAlarm;
            string status = mainDevice.Status;

            foreach (var dev in group.Devices)
            {
                try
                {
                    var fullInfo = await _apiClient.GetDeviceFullInfoAsync(dev.Id);
                    var parameters = fullInfo["parameters"]?.ToObject<List<OwenParameter>>();

                    if (parameters != null)
                    {
                        foreach (var p in parameters)
                            if (!string.IsNullOrEmpty(p.Name))
                                allParams[p.Name] = p;
                    }

                    // Извлекаем координаты
                    if (!lat.HasValue || !lng.HasValue)
                    {
                        double? deviceLat = fullInfo["latitude"]?.Value<double>();
                        double? deviceLng = fullInfo["longitude"]?.Value<double>();
                        if (deviceLat.HasValue && deviceLng.HasValue && deviceLat != 0 && deviceLng != 0)
                        {
                            lat = deviceLat;
                            lng = deviceLng;
                            _dbHelper.RegisterDevice(dev.Id, lat.Value, lng.Value, DateTime.Now);
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Ошибка опроса {dev.Name} (ID={dev.Id}): {ex.Message}");
                }
            }

            var result = new DeviceData
            {
                AllParameters = allParams,
                Latitude = lat,
                Longitude = lng,
                LastMeasurementTime = lastTime,  // ← Время из OwenCloud
                IsOnline = isOnline,
                HasAlarm = hasAlarm,
                DeviceStatus = status
            };

            result.Temperature = TryParseDouble(allParams, P_T1);
            if (double.IsNaN(result.Temperature))
                result.Temperature = TryParseDouble(allParams, "Температура") / 10.0;

            result.Humidity = TryParseDouble(allParams, P_T2);
            if (double.IsNaN(result.Humidity))
                result.Humidity = TryParseDouble(allParams, "Влажность") / 10.0;

            result.DecodedGases = new Dictionary<string, double>
            {
                ["CO"] = TryDecodeGas(allParams, P_CO_REG1, P_CO_REG2),
                ["SO2"] = TryDecodeGas(allParams, P_SO_REG1, P_SO_REG2),
                ["NO2"] = TryDecodeGas(allParams, P_NO_REG1, P_NO_REG2),
            };

            _groupDataCache[group.BaseName] = result;

            System.Diagnostics.Debug.WriteLine($"[OWEN] {group.BaseName}: " +
                $"Время измерения={lastTime?.ToString("dd.MM.yyyy HH:mm:ss") ?? "НЕТ"}, " +
                $"Статус={status}, Онлайн={isOnline}");
        }

        // ================================================================
        //  ОБЩИЕ ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ
        // ================================================================
        private void DrawRoundedPanel(object sender, PaintEventArgs e)
        {
            if (!(sender is Panel p)) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = GetRoundedRectPath(new Rectangle(0, 0, p.Width - 1, p.Height - 1), 12))
            using (var pen = new Pen(cardBorder, 1))
                e.Graphics.DrawPath(pen, path);
        }

        private GraphicsPath GetRoundedRectPath(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        private void SaveMeasurementIfPossible(string substance, double value, DateTime? measurementTime)
        {
            if (_currentGroup == null || double.IsNaN(value)) return;

            // ⛔ НЕТ ВРЕМЕНИ ИЗ OWENCLOUD — НЕ ПИШЕМ!
            if (!measurementTime.HasValue)
            {
                System.Diagnostics.Debug.WriteLine($"[DB] ⛔ {substance}: нет времени из OwenCloud — запись пропущена");
                return;
            }

            int? sid = _dbHelper.GetSensorId(substance);
            if (!sid.HasValue) return;

            var t = measurementTime.Value;
            System.Diagnostics.Debug.WriteLine($"[DB] ✅ {substance}: {t:dd.MM.yyyy HH:mm:ss} = {value:F2}");
            _dbHelper.SaveMeasurement(sid.Value, _currentGroup.MainDevice.Id, t.Date, t.TimeOfDay, value);
        }

        private void GetThresholds(string substance, out double normalMax, out double elevatedMax)
        {
            var (normal, elevated) = SettingsManager.GetThreshold(substance);
            normalMax = normal;
            elevatedMax = elevated;
        }

        // ================================================================
        //  ОБНОВЛЕНИЕ СТАТУСА ВСЕХ ГРУПП
        // ================================================================
        private async Task UpdateAllDevicesStatusAsync()
        {
            if (devicesStatusPanel == null) return;
            devicesStatusPanel.Controls.Clear();
            if (_deviceGroups == null || _deviceGroups.Count == 0)
            {
                devicesStatusPanel.Controls.Add(new Label { Text = "Нет доступных приборов", ForeColor = secondaryText, Font = new Font("Segoe UI", 12F), AutoSize = true });
                return;
            }
            foreach (var group in _deviceGroups)
                devicesStatusPanel.Controls.Add(BuildDeviceCard(group));
            lblOnlineDevices.Text = _deviceGroups.Count(g => g.MainDevice.IsOnlineDevice).ToString();
            if (_lastUpdateTime != DateTime.MinValue)
                lblLastUpdate.Text = _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy");
        }

        private Panel BuildDeviceCard(DeviceGroup group)
        {
            Panel card = new Panel
            {
                BackColor = cardBg,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(10),
                Width = 300  // ← ДОБАВИТЬ ЭТУ СТРОКУ (или другое значение)
            };
            card.Paint += (s, e) => DrawRoundedPanel(s, e);
            int y = 5;
            card.Controls.Add(new Label { Text = group.BaseName, Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = textColor, Location = new Point(10, y), AutoSize = true });
            y += 28;

            _groupDataCache.TryGetValue(group.BaseName, out DeviceData data);
            bool hasGasData = data?.DecodedGases != null && data.DecodedGases.Any(kv => !double.IsNaN(kv.Value));
            bool hasEnvData = !double.IsNaN(data?.Temperature ?? double.NaN) || !double.IsNaN(data?.Humidity ?? double.NaN);

            string statusText = "Нет данных"; Color statusColor = secondaryText;
            if (hasGasData)
            {
                bool att = false, elev = false;
                foreach (var kv in data.DecodedGases)
                {
                    if (double.IsNaN(kv.Value)) continue;
                    GetThresholds(kv.Key, out double n, out double e);
                    if (kv.Value > e) att = true; else if (kv.Value > n) elev = true;
                }
                if (att) { statusText = "ВНИМАНИЕ!"; statusColor = attentionColor; }
                else if (elev) { statusText = "ПОВЫШЕННЫЙ"; statusColor = accentOrange; }
                else { statusText = "НОРМА"; statusColor = accentGreen; }
            }
            else if (hasEnvData)
            {
                statusText = "Данные окружения"; statusColor = accentBlue;
            }

            card.Controls.Add(new Label { Text = statusText, Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = statusColor, Location = new Point(10, y), AutoSize = true });
            y += 28;

            string deviceStatusText = "—";
            Color deviceStatusColor = secondaryText;

            if (data != null)
            {
                if (data.HasAlarm)
                {
                    deviceStatusText = "🚨 АВАРИЯ";
                    deviceStatusColor = attentionColor;
                }
                else if (data.IsOnline)
                {
                    deviceStatusText = "🟢 Онлайн";
                    deviceStatusColor = accentGreen;
                }
                else
                {
                    deviceStatusText = "⚫ Оффлайн";
                    deviceStatusColor = secondaryText;
                }

                if (data.LastMeasurementTime.HasValue)
                {
                    var age = DateTime.Now - data.LastMeasurementTime.Value;
                    string ageStr = age.TotalDays >= 1
                        ? $"{(int)age.TotalDays} дн. назад"
                        : age.TotalHours >= 1
                            ? $"{(int)age.TotalHours} ч. назад"
                            : $"{(int)age.TotalMinutes} мин. назад";

                    deviceStatusText += $" | {data.LastMeasurementTime.Value:dd.MM HH:mm} ({ageStr})";
                }
            }

            card.Controls.Add(new Label
            {
                Text = deviceStatusText,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = deviceStatusColor,
                Location = new Point(10, y),
                AutoSize = true
            });
            y += 22;

            card.Controls.Add(new Label { Text = $"Обновлено: {(_lastUpdateTime == DateTime.MinValue ? "—" : _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy"))}", Font = new Font("Segoe UI", 9F), ForeColor = secondaryText, Location = new Point(10, y), AutoSize = true });
            y += 22;

            if (data != null)
            {
                if (!double.IsNaN(data.Temperature))
                {
                    card.Controls.Add(new Label { Text = $"🌡 Температура: {data.Temperature:F1} °C", Font = new Font("Segoe UI", 10F), ForeColor = textColor, Location = new Point(10, y), AutoSize = true });
                    y += 22;
                }
                if (!double.IsNaN(data.Humidity))
                {
                    card.Controls.Add(new Label { Text = $"💧 Влажность: {data.Humidity:F1} %", Font = new Font("Segoe UI", 10F), ForeColor = textColor, Location = new Point(10, y), AutoSize = true });
                    y += 22;
                }
            }

            bool hasExcess = false;
            if (hasGasData)
            {
                foreach (var kv in data.DecodedGases)
                {
                    if (double.IsNaN(kv.Value)) continue;
                    GetThresholds(kv.Key, out double n, out double e);
                    if (kv.Value > n)
                    {
                        hasExcess = true;
                        string st = kv.Value > e ? "ВНИМАНИЕ!" : "Повышен";
                        Color c = kv.Value > e ? attentionColor : accentOrange;
                        card.Controls.Add(new Label { Text = $"{kv.Key}: {kv.Value:F2} — {st}", Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = c, Location = new Point(10, y), AutoSize = true });
                        y += 22;
                    }
                }
            }

            if (!hasExcess && hasGasData)
            {
                card.Controls.Add(new Label { Text = "Все газы в норме", Font = new Font("Segoe UI", 9F, FontStyle.Italic), ForeColor = accentGreen, Location = new Point(10, y), AutoSize = true });
                y += 22;
            }
            else if (!hasGasData && !hasEnvData)
            {
                card.Controls.Add(new Label { Text = "Нет измерений", Font = new Font("Segoe UI", 9F, FontStyle.Italic), ForeColor = secondaryText, Location = new Point(10, y), AutoSize = true });
                y += 22;
            }
            card.Height = Math.Max(150, y + 10);
            return card;
        }

        // ================================================================
        //  ЛОГИКА API
        // ================================================================
        private async void BtnLogin_Click(object sender, EventArgs e)
        {
            string login = txtLogin.Text.Trim(), pass = txtPassword.Text;
            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(pass)) { MessageBox.Show("Введите логин и пароль."); return; }
            btnLogin.Enabled = false;
            lblAuthStatus.Text = " Авторизация..."; lblAuthStatus.ForeColor = secondaryText;
            bool ok = await _apiClient.AuthenticateAsync(login, pass);
            _isAuthenticated = ok;
            if (ok)
            {
                lblAuthStatus.Text = "🟢 Авторизован"; lblAuthStatus.ForeColor = accentGreen;
                btnLogin.Visible = false; btnLogout.Visible = true;
                await LoadDevicesAsync();
                // Полное обновление после авторизации
                await RefreshAllDataAsync();
            }
            else
            {
                lblAuthStatus.Text = "🔴 Ошибка авторизации"; lblAuthStatus.ForeColor = accentRed;
            }
            btnLogin.Enabled = true;
        }

        private void BtnLogout_Click(object sender, EventArgs e)
        {
            try
            {
                _apiClient?.Logout();
                _isAuthenticated = false;

                // Безопасное обновление UI с проверками на null
                if (lblAuthStatus != null)
                {
                    lblAuthStatus.Text = "⚪ Не авторизован";
                    lblAuthStatus.ForeColor = secondaryText;
                }

                if (btnLogin != null) btnLogin.Visible = true;
                if (btnLogout != null) btnLogout.Visible = false;

                if (cbDevices != null)
                {
                    cbDevices.SelectedIndexChanged -= CbDevices_SelectedIndexChanged;
                    cbDevices.Enabled = false;
                    cbDevices.DataSource = null;
                    cbDevices.SelectedIndexChanged += CbDevices_SelectedIndexChanged;
                }

                _deviceGroups?.Clear();
                _groupDataCache?.Clear();
                _currentGroup = null;

                if (btnRefresh != null)
                {
                    btnRefresh.Enabled = false;
                    btnRefresh.Text = "🔄 Обновить";
                }

                ClearCharts();

                if (markersOverlay != null)
                    markersOverlay.Markers.Clear();

                if (lblOnlineDevices != null) lblOnlineDevices.Text = "0";
                if (lblLastUpdate != null) lblLastUpdate.Text = "—";

                if (devicesStatusPanel != null) devicesStatusPanel.Controls.Clear();

                if (cbHistoryDevice != null)
                {
                    cbHistoryDevice.SelectedIndexChanged -= CbHistoryDevice_SelectedIndexChanged;
                    cbHistoryDevice.DataSource = null;
                    cbHistoryDevice.SelectedIndexChanged += CbHistoryDevice_SelectedIndexChanged;
                }

                if (dgvHistory != null) dgvHistory.Rows.Clear();
                if (lblHistoryStats != null) lblHistoryStats.Text = "Выберите прибор для просмотра данных";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка при Logout: {ex.Message}");
                MessageBox.Show($"Ошибка при выходе: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Загрузка устройств после авторизации.
        /// Опрос всех групп + обновление всего UI.
        /// </summary>
        private async Task LoadDevicesAsync()
        {
            List<OwenDevice> realDevices = null;
            try
            {
                realDevices = await _apiClient.GetDevicesAsync();
                System.Diagnostics.Debug.WriteLine($"[OWEN] ✅ Загружено {realDevices?.Count ?? 0} устройств");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки: {ex.Message}");
            }
            realDevices = realDevices ?? new List<OwenDevice>();

            _deviceGroups = GroupDevices(realDevices);

            foreach (var g in _deviceGroups)
            {
                // Получаем время последнего измерения из device/index
                var mainDevice = g.MainDevice;
                DateTime? lastTime = mainDevice.LastMeasurementTime;

                System.Diagnostics.Debug.WriteLine($"[OWEN] {g.BaseName}: " +
                    $"Статус={mainDevice.Status}, Онлайн={mainDevice.IsOnlineDevice}, " +
                    $"Время={lastTime?.ToString("dd.MM.yyyy HH:mm:ss") ?? "нет данных"}");

                // Получаем координаты
                double lat = 0, lng = 0;
                bool coordsFound = false;
                try
                {
                    var fullInfo = await _apiClient.GetDeviceFullInfoAsync(g.MainDevice.Id);
                    var latToken = fullInfo["latitude"];
                    var lngToken = fullInfo["longitude"];
                    if (latToken != null && lngToken != null &&
                        latToken.Type != JTokenType.Null &&
                        lngToken.Type != JTokenType.Null)
                    {
                        lat = latToken.Value<double>();
                        lng = lngToken.Value<double>();
                        if (lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180 && (lat != 0 || lng != 0))
                        {
                            coordsFound = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[OWEN] ❌ Ошибка получения координат: {ex.Message}");
                }

                if (!coordsFound)
                {
                    lat = CENTER_LAT + (g.MainDevice.Id % 10) * 0.01;
                    lng = CENTER_LNG + (g.MainDevice.Id % 7) * 0.01;
                }
                _dbHelper.RegisterDevice(g.MainDevice.Id, lat, lng, DateTime.Now);
            }

            cbDevices.SelectedIndexChanged -= CbDevices_SelectedIndexChanged;
            try
            {
                cbDevices.BeginUpdate();
                cbDevices.DataSource = null;
                cbDevices.DataSource = _deviceGroups;
                cbDevices.DisplayMember = "BaseName";
                cbDevices.Enabled = true;

                // Автоматически выбираем первое устройство
                if (_deviceGroups.Count > 0)
                    cbDevices.SelectedIndex = 0;
                else
                    cbDevices.SelectedIndex = -1;
            }
            finally
            {
                cbDevices.EndUpdate();
                cbDevices.SelectedIndexChanged += CbDevices_SelectedIndexChanged;
            }

            lblOnlineDevices.Text = _deviceGroups.Count(g => g.MainDevice.IsOnlineDevice).ToString();
            UpdateHistoryDeviceList();
            await UpdateAllDevicesStatusAsync();
            UpdateAllMarkers();
        }

        private void UpdateHistoryDeviceList()
        {
            if (cbHistoryDevice == null) return;
            cbHistoryDevice.SelectedIndexChanged -= CbHistoryDevice_SelectedIndexChanged;
            try
            {
                cbHistoryDevice.BeginUpdate();
                cbHistoryDevice.DataSource = null;
                cbHistoryDevice.DataSource = _deviceGroups;
                cbHistoryDevice.DisplayMember = "BaseName";
                if (_deviceGroups.Any()) cbHistoryDevice.SelectedIndex = 0;
            }
            finally
            {
                cbHistoryDevice.EndUpdate();
                cbHistoryDevice.SelectedIndexChanged += CbHistoryDevice_SelectedIndexChanged;
            }
        }

        private void UpdateAllMarkers()
        {
            if (markersOverlay == null || gmap == null) return;
            markersOverlay.Markers.Clear();

            foreach (var group in _deviceGroups)
            {
                _groupDataCache.TryGetValue(group.BaseName, out var data);
                double lat = data?.Latitude ?? 0;
                double lng = data?.Longitude ?? 0;

                if (lat == 0 && lng == 0)
                {
                    var loc = _dbHelper.GetDeviceLocation(group.MainDevice.Id);
                    lat = loc.Latitude;
                    lng = loc.Longitude;
                }

                if (lat == 0 && lng == 0) continue;


                // Определяем цвет маркера
                GMarkerGoogleType mt = GMarkerGoogleType.brown_small;
                if (data?.DecodedGases != null)
                {
                    bool att = false, elev = false;
                    foreach (var kv in data.DecodedGases)
                    {
                        if (double.IsNaN(kv.Value)) continue;
                        GetThresholds(kv.Key, out double n, out double e);
                        if (kv.Value > e) att = true;
                        else if (kv.Value > n) elev = true;
                    }
                    mt = att ? GMarkerGoogleType.red : elev ? GMarkerGoogleType.orange : GMarkerGoogleType.green;
                }

                var marker = new GMarkerGoogle(new PointLatLng(lng, lat), mt);

                // Формируем тултип
                string tip = $"📍 {group.BaseName}\n━━━━━━━━━━━━━━━━━━━━\n";
                if (data != null)
                {
                    if (!double.IsNaN(data.Temperature))
                        tip += $"🌡 Температура: {data.Temperature:F1} °C\n";
                    if (!double.IsNaN(data.Humidity))
                        tip += $"💧 Влажность: {data.Humidity:F1} %\n";
                    if (data.DecodedGases != null)
                    {
                        foreach (var kv in data.DecodedGases)
                        {
                            if (!double.IsNaN(kv.Value))
                            {
                                GetThresholds(kv.Key, out double n, out double e);
                                string status = kv.Value > e ? "⚠" : kv.Value > n ? "↑" : "✓";
                                tip += $"{status} {kv.Key}: {kv.Value:F2} мг/м³\n";
                            }
                        }
                    }
                    // Используем время из OwenCloud, если оно есть
                    string timeStr = data.LastMeasurementTime?.ToString("HH:mm:ss dd.MM.yyyy") ??
                                     (_lastUpdateTime == DateTime.MinValue ? "—" : _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy"));
                    tip += $"🕐 Обновлено: {timeStr}";
                }
                else tip += "Нет данных";

                marker.ToolTipText = tip;
                marker.ToolTipMode = MarkerTooltipMode.OnMouseOver;
                markersOverlay.Markers.Add(marker);
            }

            // 2. ЦЕНТРИРУЕМ КАРТУ НА МАРКЕРАХ И ПЕРЕРИСОВЫВАЕМ
            if (markersOverlay.Markers.Count > 0)
            {
                gmap.ZoomAndCenterMarkers(markersOverlay.Id); // Автоматически подберет зум и центрирует
            }
            else
            {
                gmap.Refresh();
            }
        }

        /// <summary>
        /// Смена выбранного устройства на вкладке "Карта".
        /// Только обновление UI из кеша (без повторного опроса).
        /// </summary>
        private async void CbDevices_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cbDevices.SelectedItem is DeviceGroup grp)
            {
                _currentGroup = grp;

                // Если данных ещё нет в кеше — опросить
                if (!_groupDataCache.ContainsKey(grp.BaseName))
                {
                    await FetchGroupDataAsync(grp);
                    _lastUpdateTime = DateTime.Now;
                }

                // Сохраняем данные в БД
                SaveCurrentGroupToDb();

                // Обновить UI
                RefreshMapTabUI();
                UpdateAllMarkers();
            }
            else
            {
                _currentGroup = null;
                ClearCharts();
            }
        }

        /// <summary>
        /// Только сохранение данных текущей группы в БД.
        /// </summary>
        private void SaveCurrentGroupToDb()
        {
            if (_currentGroup == null) return;
            if (!_groupDataCache.TryGetValue(_currentGroup.BaseName, out var data)) return;

            // Получаем реальное время измерения из OwenCloud
            DateTime? measurementTime = data.LastMeasurementTime;

            double co = data.DecodedGases.ContainsKey("CO") ? data.DecodedGases["CO"] : double.NaN;
            double so2 = data.DecodedGases.ContainsKey("SO2") ? data.DecodedGases["SO2"] : double.NaN;
            double no2 = data.DecodedGases.ContainsKey("NO2") ? data.DecodedGases["NO2"] : double.NaN;

            SaveMeasurementIfPossible("CO", co, measurementTime);
            SaveMeasurementIfPossible("SO2", so2, measurementTime);
            SaveMeasurementIfPossible("NO2", no2, measurementTime);
            SaveMeasurementIfPossible("Температура", data.Temperature, measurementTime);
            SaveMeasurementIfPossible("Влажность", data.Humidity, measurementTime);
        }

        /// <summary>
        /// Только обновление UI на вкладке "Карта" (карточки веществ + графики).
        /// </summary>
        private void RefreshMapTabUI()
        {
            if (_currentGroup == null) return;
            _groupDataCache.TryGetValue(_currentGroup.BaseName, out var data);
            double temp = data?.Temperature ?? double.NaN;
            double humidity = data?.Humidity ?? double.NaN;
            double co = data?.DecodedGases?.ContainsKey("CO") == true ? data.DecodedGases["CO"] : double.NaN;
            double so2 = data?.DecodedGases?.ContainsKey("SO2") == true ? data.DecodedGases["SO2"] : double.NaN;
            double no2 = data?.DecodedGases?.ContainsKey("NO2") == true ? data.DecodedGases["NO2"] : double.NaN;
            //double dust = data?.DecodedGases?.ContainsKey("PM2.5") == true ? data.DecodedGases["PM2.5"] : double.NaN;


            UpdateDataCards(temp, humidity, co, so2, no2, 0);
            LoadAllCharts();
        }

        /// <summary>
        /// Только обновление UI на главной странице (карточки приборов).
        /// </summary>
        private void RefreshMainTabUI()
        {
            if (devicesStatusPanel == null) return;
            devicesStatusPanel.Controls.Clear();
            if (_deviceGroups == null || _deviceGroups.Count == 0)
            {
                devicesStatusPanel.Controls.Add(new Label { Text = "Нет доступных приборов", ForeColor = secondaryText, Font = new Font("Segoe UI", 12F), AutoSize = true });
                return;
            }
            foreach (var group in _deviceGroups)
                devicesStatusPanel.Controls.Add(BuildDeviceCard(group));
            lblOnlineDevices.Text = _deviceGroups.Count(g => g.MainDevice.IsOnlineDevice).ToString();
            lblLastUpdate.Text = _lastUpdateTime == DateTime.MinValue ? "—" : _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy");
        }

        /// <summary>
        /// Кнопка "Обновить данные" на вкладке "Карта".
        /// Опрос только текущей группы + обновление UI + сохранение в БД.
        /// </summary>
        private async void BtnRefresh_Click(object sender, EventArgs e)
        {
            if (_currentGroup == null) { MessageBox.Show("Выберите прибор."); return; }

            btnRefresh.Enabled = false;
            btnRefresh.Text = "⏳ Загрузка...";

            try
            {
                // 1. Опрос OwenCloud только для текущей группы
                await FetchGroupDataAsync(_currentGroup);
                _lastUpdateTime = DateTime.Now;

                // 2. Обновление UI
                RefreshMainTabUI();      // карточки на главной
                RefreshMapTabUI();       // карточки и графики на карте
                UpdateAllMarkers();      // маркеры на карте

                // 3. Сохранение в БД
                SaveCurrentGroupToDb();

                lblLastUpdate.Text = _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy");
            }
            finally
            {
                btnRefresh.Text = "🔄 Обновить";
                btnRefresh.Enabled = true;
            }
        }

        // <summary>
        /// Кнопка "Обновить статус всех приборов" на главной странице.
        /// Опрос ВСЕХ групп + обновление UI + сохранение в БД.
        /// </summary>
        private async void BtnRefreshStatus_Click(object sender, EventArgs e)
        {
            if (_deviceGroups == null || _deviceGroups.Count == 0)
            {
                MessageBox.Show("Нет доступных приборов.", "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnRefreshStatus.Enabled = false;
            btnRefreshStatus.Text = "⏳ Обновление...";

            try
            {
                // 1. Опрос OwenCloud для всех групп
                await FetchAllGroupsDataAsync();

                // 2. Обновление UI
                RefreshMainTabUI();      // карточки на главной
                RefreshMapTabUI();       // карточки и графики на карте (если выбрана группа)
                UpdateAllMarkers();      // маркеры на карте

                // 3. Сохранение в БД для всех групп
                foreach (var group in _deviceGroups)
                {
                    var prevGroup = _currentGroup;
                    _currentGroup = group;
                    SaveCurrentGroupToDb();
                    _currentGroup = prevGroup;
                }
            }
            finally
            {
                btnRefreshStatus.Text = "🔄 Обновить";
                btnRefreshStatus.Enabled = true;
            }
        }

        /// <summary>
        /// Полное обновление всех данных: опрос OwenCloud, обновление кеша, карты, БД и UI.
        /// </summary>
        private async Task RefreshAllDataAsync()
        {
            if (_deviceGroups == null || _deviceGroups.Count == 0)
            {
                MessageBox.Show("Нет доступных приборов. Авторизуйтесь и выберите устройство.", "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnRefreshStatus.Enabled = false;
            btnRefreshStatus.Text = "⏳ Обновление...";
            lblAuthStatus.Text = "⏳ Обновление данных...";
            lblAuthStatus.ForeColor = accentOrange;

            try
            {
                // 1. Опрос всех устройств и обновление кеша
                foreach (var group in _deviceGroups)
                {
                    await UpdateGroupDataAsync(group);
                }

                // 2. Обновление времени
                _lastUpdateTime = DateTime.Now;
                lblLastUpdate.Text = _lastUpdateTime.ToString("HH:mm:ss dd.MM.yyyy");

                // 3. Сохранение в БД для ВСЕХ групп
                foreach (var group in _deviceGroups)
                {
                    if (_groupDataCache.TryGetValue(group.BaseName, out var data))
                    {
                        var prevGroup = _currentGroup;
                        _currentGroup = group;

                        DateTime? measurementTime = data.LastMeasurementTime;

                        double co = data.DecodedGases.ContainsKey("CO") ? data.DecodedGases["CO"] : double.NaN;
                        double so2 = data.DecodedGases.ContainsKey("SO2") ? data.DecodedGases["SO2"] : double.NaN;
                        double no2 = data.DecodedGases.ContainsKey("NO2") ? data.DecodedGases["NO2"] : double.NaN;

                        SaveMeasurementIfPossible("CO", co, measurementTime);
                        SaveMeasurementIfPossible("SO2", so2, measurementTime);
                        SaveMeasurementIfPossible("NO2", no2, measurementTime);
                        SaveMeasurementIfPossible("Температура", data.Temperature, measurementTime);
                        SaveMeasurementIfPossible("Влажность", data.Humidity, measurementTime);

                        _currentGroup = prevGroup;
                    }
                }

                // 4. Обновление маркеров на карте
                UpdateAllMarkers();

                // 5. Обновление карточек на главной странице
                if (devicesStatusPanel != null)
                {
                    devicesStatusPanel.Controls.Clear();
                    foreach (var group in _deviceGroups)
                        devicesStatusPanel.Controls.Add(BuildDeviceCard(group));
                }

                // 6. Обновление UI на главной
                lblOnlineDevices.Text = _deviceGroups.Count(g => g.MainDevice.IsOnlineDevice).ToString();

                // 7. Если выбрано устройство на вкладке Карта — обновить карточки и графики
                if (_currentGroup != null)
                {
                    _groupDataCache.TryGetValue(_currentGroup.BaseName, out var curData);
                    double temp = curData?.Temperature ?? double.NaN;
                    double humidity = curData?.Humidity ?? double.NaN;
                    double co = curData?.DecodedGases?.ContainsKey("CO") == true ? curData.DecodedGases["CO"] : double.NaN;
                    double so2 = curData?.DecodedGases?.ContainsKey("SO2") == true ? curData.DecodedGases["SO2"] : double.NaN;
                    double no2 = curData?.DecodedGases?.ContainsKey("NO2") == true ? curData.DecodedGases["NO2"] : double.NaN;

                    UpdateDataCards(temp, humidity, co, so2, no2, 0);
                    LoadAllCharts(); // Принудительно перерисовываем графики
                }

                lblAuthStatus.Text = "🟢 Данные обновлены";
                lblAuthStatus.ForeColor = accentGreen;
            }
            catch (Exception ex)
            {
                lblAuthStatus.Text = "🔴 Ошибка обновления";
                lblAuthStatus.ForeColor = accentRed;
                MessageBox.Show($"Ошибка при обновлении: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnRefreshStatus.Enabled = true;
                btnRefreshStatus.Text = "🔄 Обновить";
            }
        }

        /// <summary>
        /// Опрос OwenCloud для ВСЕХ групп. Обновляет кеш.
        /// </summary>
        private async Task FetchAllGroupsDataAsync()
        {
            foreach (var group in _deviceGroups)
                await FetchGroupDataAsync(group);
            _lastUpdateTime = DateTime.Now;
        }

        /// <summary>
        /// Только опрос OwenCloud для одной группы. Обновляет кеш.
        /// </summary>
        private async Task FetchGroupDataAsync(DeviceGroup group)
        {
            if (group == null) return;
            var allParams = new Dictionary<string, OwenParameter>();
            foreach (var dev in group.Devices)
            {
                try
                {
                    var fullInfo = await _apiClient.GetDeviceFullInfoAsync(dev.Id);
                    var parameters = fullInfo["parameters"]?.ToObject<List<OwenParameter>>();
                    if (parameters != null)
                    {
                        foreach (var p in parameters)
                            if (!string.IsNullOrEmpty(p.Name))
                                allParams[p.Name] = p;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Ошибка опроса {dev.Name} (ID={dev.Id}): {ex.Message}");
                }
            }

            var result = new DeviceData { AllParameters = allParams };

            // Температура: ищем T1 или "Температура", делим на 10
            result.Temperature = TryParseDouble(allParams, "T1");
            if (double.IsNaN(result.Temperature))
                result.Temperature = TryParseDouble(allParams, "Температура");
            if (!double.IsNaN(result.Temperature))
                result.Temperature = result.Temperature / 10.0;

            // Влажность: ищем T2 или "Влажность", делим на 10
            result.Humidity = TryParseDouble(allParams, "T2");
            if (double.IsNaN(result.Humidity))
                result.Humidity = TryParseDouble(allParams, "Влажность");
            if (!double.IsNaN(result.Humidity))
                result.Humidity = result.Humidity / 10.0;

            result.DecodedGases = new Dictionary<string, double>
            {
                ["CO"] = TryDecodeGas(allParams, "CO_reg1", "CO_reg2"),
                ["SO2"] = TryDecodeGas(allParams, "SO_reg1", "SO_reg2"),
                ["NO2"] = TryDecodeGas(allParams, "NO_reg1", "NO_reg2"),
                ["PM2.5"] = TryDecodeGas(allParams, "PM25_reg1", "PM25_reg2")
            };
            _groupDataCache[group.BaseName] = result;
        }

        private void BtnSettings_Click(object sender, EventArgs e)
        {
            using (var settingsForm = new SettingsForm())
            {
                if (settingsForm.ShowDialog() == DialogResult.OK)
                {
                    SettingsManager.Save();
                    MessageBox.Show("Настройки сохранены", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.Font;
            this.ClientSize = new Size(1300, 700);
            this.Name = "Form1";
            this.ResumeLayout(false);
        }
    }
    public class RoundedPictureBox : PictureBox
    {
        public int CornerRadius { get; set; } = 40;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0)
                return;

            int radius = Math.Min(
                CornerRadius,
                Math.Min(Width, Height) / 2
            );

            int d = radius * 2;

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(0, 0, d, d, 180, 90);
                path.AddArc(Width - d - 1, 0, d, d, 270, 90);
                path.AddArc(
                    Width - d - 1,
                    Height - d - 1,
                    d, d, 0, 90
                );
                path.AddArc(0, Height - d - 1, d, d, 90, 90);

                path.CloseFigure();

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                e.Graphics.SetClip(path);

                base.OnPaint(e);
            }
        }
    }
    // ================================================================
    //  КЛАССЫ ДАННЫХ
    // ================================================================
    public class DeviceGroup
    {
        public string BaseName { get; set; }
        public List<OwenDevice> Devices { get; set; }
        public OwenDevice MainDevice { get; set; }
        public override string ToString() => BaseName;
    }

    public class DeviceData
    {
        public Dictionary<string, OwenParameter> AllParameters { get; set; } = new Dictionary<string, OwenParameter>();
        public Dictionary<string, double> DecodedGases { get; set; } = new Dictionary<string, double>();
        public double Temperature { get; set; } = double.NaN;
        public double Humidity { get; set; } = double.NaN;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        // Время последнего измерения из OwenCloud
        public DateTime? LastMeasurementTime { get; set; }

        // Статус прибора
        public bool IsOnline { get; set; }
        public bool HasAlarm { get; set; }
        public string DeviceStatus { get; set; }
    }

    public class OwenDevice
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("identifier")] public string Identifier { get; set; }
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("time_zone")] public string TimeZone { get; set; }
        [JsonProperty("is_favourite")] public bool IsFavourite { get; set; }
        [JsonProperty("categories")] public List<int> Categories { get; set; }

        // Время последнего измерения (Unix timestamp)
        [JsonProperty("last_dt")] public long? LastDt { get; set; }
        [JsonProperty("lastOperative_dt")] public long? LastOperativeDt { get; set; }
        [JsonProperty("lastConfiguration_dt")] public long? LastConfigurationDt { get; set; }
        [JsonProperty("lastManageable_dt")] public long? LastManageableDt { get; set; }

        // Статус прибора
        [JsonProperty("online")] public bool? Online { get; set; }
        [JsonProperty("is_online")] public bool? IsOnline { get; set; }
        [JsonProperty("status")] public string Status { get; set; }
        [JsonProperty("alarm")] public bool? Alarm { get; set; }
        [JsonProperty("has_alarm")] public bool? HasAlarm { get; set; }
        [JsonProperty("has_unread")] public bool? HasUnread { get; set; }

        // Удобные свойства
        [JsonIgnore] public bool IsOnlineDevice => Online ?? IsOnline ?? false;
        [JsonIgnore] public bool HasActiveAlarm => Alarm ?? HasAlarm ?? false;

        [JsonIgnore]
        public DateTime? LastMeasurementTime
        {
            get
            {
                var ts = LastDt ?? LastOperativeDt;
                if (!ts.HasValue || ts.Value <= 0) return null;
                return DateTimeOffset.FromUnixTimeSeconds(ts.Value).LocalDateTime;
            }
        }
    }

    public class OwenParameter
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Value { get; set; }
        [JsonProperty("formatted_value")] public string FormattedValue { get; set; }
        [JsonProperty("timestamp")] public DateTime? Timestamp { get; set; }
    }

    public class OwenCloudApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl = "https://api.owencloud.ru/v1/";
        private string _accessToken;

        public OwenCloudApiClient() { _httpClient = new HttpClient(); }

        public async Task<bool> AuthenticateAsync(string login, string password)
        {
            var content = new StringContent(JsonConvert.SerializeObject(new { login, password }), Encoding.UTF8, "application/json");
            try
            {
                var resp = await _httpClient.PostAsync($"{_baseUrl}auth/open", content);
                resp.EnsureSuccessStatusCode();
                var result = JObject.Parse(await resp.Content.ReadAsStringAsync());
                if (result["error_status"]?.Value<int>() == 0) { _accessToken = result["token"]?.Value<string>(); return true; }
                return false;
            }
            catch { return false; }
        }

        public async Task<List<OwenDevice>> GetDevicesAsync()
        {
            if (string.IsNullOrEmpty(_accessToken)) throw new InvalidOperationException("Требуется авторизация.");
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_accessToken}");
            var content = new FormUrlEncodedContent(new Dictionary<string, string>());
            var resp = await _httpClient.PostAsync($"{_baseUrl}device/index", content);
            resp.EnsureSuccessStatusCode();
            return JsonConvert.DeserializeObject<List<OwenDevice>>(await resp.Content.ReadAsStringAsync()) ?? new List<OwenDevice>();
        }

        public async Task<JObject> GetDeviceFullInfoAsync(int deviceId)
        {
            if (string.IsNullOrEmpty(_accessToken)) throw new InvalidOperationException("Требуется авторизация.");
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_accessToken}");
            var content = new StringContent("[]", Encoding.UTF8, "application/json");
            var resp = await _httpClient.PostAsync($"{_baseUrl}device/{deviceId}", content);
            resp.EnsureSuccessStatusCode();
            return JObject.Parse(await resp.Content.ReadAsStringAsync());
        }

        /// <summary>
        /// Получает координаты устройства из OwenCloud.
        /// Возвращает (широта, долгота) или null, если координат нет.
        /// </summary>
        public async Task<(double Lat, double Lon)?> GetDeviceCoordinatesAsync(int deviceId)
        {
            if (string.IsNullOrEmpty(_accessToken)) throw new InvalidOperationException("Требуется авторизация.");
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_accessToken}");

            var content = new StringContent("[]", Encoding.UTF8, "application/json");
            var resp = await _httpClient.PostAsync($"{_baseUrl}device/{deviceId}", content);
            resp.EnsureSuccessStatusCode();

            var json = JObject.Parse(await resp.Content.ReadAsStringAsync());

            // OwenCloud обычно возвращает координаты в полях lat и lon
            double? lat = json["lat"]?.Value<double>();
            double? lon = json["lon"]?.Value<double>();

            // Если нет, проверим вложенный объект location (на случай изменений в API)
            if (lat == null || lon == null)
            {
                var location = json["location"];
                if (location != null)
                {
                    lat = location["lat"]?.Value<double>();
                    lon = location["lon"]?.Value<double>();
                }
            }

            if (lat.HasValue && lon.HasValue && lat != 0 && lon != 0)
            {
                return (lat.Value, lon.Value);
            }

            return null;
        }

        public void Logout() { _accessToken = null; _httpClient.DefaultRequestHeaders.Clear(); }
    }

}