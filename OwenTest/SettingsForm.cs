using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SimpleParser
{
    public partial class SettingsForm : Form
    {
        private DataGridView dgvThresholds;
        private TextBox txtDefaultLat;
        private TextBox txtDefaultLng;
        private TextBox txtDefaultZoom;
        private TextBox txtApiUrl;

        public SettingsForm()
        {
            InitializeComponent();
            LoadSettings();
        }

        private void InitializeComponent()
        {
            this.Text = "Настройки";
            this.Size = new Size(700, 600);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            var tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F)
            };

            // Вкладка "Пороговые значения"
            var tabThresholds = new TabPage("Пороговые значения");
            dgvThresholds = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                Font = new Font("Segoe UI", 9F)
            };

            dgvThresholds.Columns.Add("Substance", "Вещество");
            dgvThresholds.Columns.Add("Normal", "Норма (макс)");
            dgvThresholds.Columns.Add("Elevated", "Повышен (макс)");

            dgvThresholds.Columns["Substance"].ReadOnly = true;
            dgvThresholds.Columns["Substance"].Width = 150;

            tabThresholds.Controls.Add(dgvThresholds);
            tabControl.TabPages.Add(tabThresholds);

            // Вкладка "Карта"
            var tabMap = new TabPage("Карта");
            var mapPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            int y = 20;
            mapPanel.Controls.Add(CreateLabel("Широта по умолчанию:", 20, y));
            txtDefaultLat = CreateTextBox(200, y, 150);
            mapPanel.Controls.Add(txtDefaultLat);

            y += 40;
            mapPanel.Controls.Add(CreateLabel("Долгота по умолчанию:", 20, y));
            txtDefaultLng = CreateTextBox(200, y, 150);
            mapPanel.Controls.Add(txtDefaultLng);

            y += 40;
            mapPanel.Controls.Add(CreateLabel("Масштаб по умолчанию:", 20, y));
            txtDefaultZoom = CreateTextBox(200, y, 150);
            mapPanel.Controls.Add(txtDefaultZoom);

            tabMap.Controls.Add(mapPanel);
            tabControl.TabPages.Add(tabMap);

            // Вкладка "API"
            var tabApi = new TabPage("API");
            var apiPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            apiPanel.Controls.Add(CreateLabel("URL API:", 20, 20));
            txtApiUrl = CreateTextBox(200, 20, 400);
            apiPanel.Controls.Add(txtApiUrl);

            tabApi.Controls.Add(apiPanel);
            tabControl.TabPages.Add(tabApi);

            this.Controls.Add(tabControl);

            // Кнопки
            var btnPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                Padding = new Padding(10)
            };

            var btnSave = new Button
            {
                Text = "Сохранить",
                DialogResult = DialogResult.OK,
                Width = 120,
                Height = 35,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Location = new Point(400, 10);
            btnSave.Click += BtnSave_Click;

            var btnCancel = new Button
            {
                Text = "Отмена",
                DialogResult = DialogResult.Cancel,
                Width = 120,
                Height = 35,
                BackColor = Color.FromArgb(100, 116, 139),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Location = new Point(530, 10);

            btnPanel.Controls.Add(btnSave);
            btnPanel.Controls.Add(btnCancel);
            this.Controls.Add(btnPanel);

            this.AcceptButton = btnSave;
            this.CancelButton = btnCancel;
        }

        private Label CreateLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y + 5),
                AutoSize = true,
                Font = new Font("Segoe UI", 10F)
            };
        }

        private TextBox CreateTextBox(int x, int y, int width)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Width = width,
                Font = new Font("Segoe UI", 10F)
            };
        }

        private void LoadSettings()
        {
            var settings = SettingsManager.Current;

            // Загрузка пороговых значений
            dgvThresholds.Rows.Clear();
            foreach (var kvp in settings.Thresholds)
            {
                dgvThresholds.Rows.Add(kvp.Key, kvp.Value.Normal, kvp.Value.Elevated);
            }

            // Загрузка настроек карты
            txtDefaultLat.Text = settings.Map.DefaultLat.ToString("F6");
            txtDefaultLng.Text = settings.Map.DefaultLng.ToString("F6");
            txtDefaultZoom.Text = settings.Map.DefaultZoom.ToString();

            // Загрузка настроек API
            txtApiUrl.Text = settings.Api.BaseUrl;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            try
            {
                var settings = SettingsManager.Current;

                // Сохранение пороговых значений
                settings.Thresholds.Clear();
                foreach (DataGridViewRow row in dgvThresholds.Rows)
                {
                    string substance = row.Cells["Substance"].Value?.ToString();
                    if (string.IsNullOrEmpty(substance)) continue;

                    if (double.TryParse(row.Cells["Normal"].Value?.ToString(), out double normal) &&
                        double.TryParse(row.Cells["Elevated"].Value?.ToString(), out double elevated))
                    {
                        settings.Thresholds[substance] = new ThresholdConfig
                        {
                            Normal = normal,
                            Elevated = elevated
                        };
                    }
                }

                // Сохранение настроек карты
                if (double.TryParse(txtDefaultLat.Text, out double lat))
                    settings.Map.DefaultLat = lat;
                if (double.TryParse(txtDefaultLng.Text, out double lng))
                    settings.Map.DefaultLng = lng;
                if (int.TryParse(txtDefaultZoom.Text, out int zoom))
                    settings.Map.DefaultZoom = zoom;

                // Сохранение настроек API
                settings.Api.BaseUrl = txtApiUrl.Text.Trim();

                SettingsManager.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.DialogResult = DialogResult.None;
            }
        }
    }
}