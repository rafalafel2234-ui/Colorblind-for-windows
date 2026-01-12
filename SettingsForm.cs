using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DaltonismoFilter
{
    internal sealed class SettingsForm : Form
    {
        private ComboBox _presetCombo;
        private TrackBar _intensityTrack;
        private TrackBar _sharpnessTrack;
        private CheckBox _enableCheck;
        private CheckBox _startupCheck;
        private Button _applyButton;
        private Button _closeButton;

        public SettingsForm()
        {
            Text = "DaltonismoFilter - Configurações";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Width = 420;
            Height = 260;

            InitializeControls();
            LoadSettings();
        }

        private void InitializeControls()
        {
            var lblPreset = new Label { Text = "Preset:", Left = 12, Top = 12, Width = 80 };
            _presetCombo = new ComboBox { Left = 100, Top = 8, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            _presetCombo.Items.AddRange(new object[] { "Deuteranopia", "Protanopia", "Tritanopia" });
            _presetCombo.SelectedIndexChanged += (s, e) => OnPresetChanged();

            var lblIntensity = new Label { Text = "Intensidade:", Left = 12, Top = 48, Width = 80 };
            _intensityTrack = new TrackBar { Left = 100, Top = 40, Width = 280, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None };
            _intensityTrack.ValueChanged += (s, e) => OnIntensityChanged();

            var lblSharpness = new Label { Text = "Nitidez (Tritanopia):", Left = 12, Top = 96, Width = 140 };
            _sharpnessTrack = new TrackBar { Left = 160, Top = 88, Width = 220, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None };
            _sharpnessTrack.ValueChanged += (s, e) => OnSharpnessChanged();

            _enableCheck = new CheckBox { Text = "Ativar filtro agora", Left = 12, Top = 136, Width = 180 };
            _enableCheck.CheckedChanged += (s, e) => OnEnableChanged();

            _startupCheck = new CheckBox { Text = "Iniciar com Windows", Left = 200, Top = 136, Width = 180 };
            _startupCheck.CheckedChanged += (s, e) => SetStartupEnabled(_startupCheck.Checked);

            _applyButton = new Button { Text = "Aplicar", Left = 200, Top = 172, Width = 90 };
            _applyButton.Click += (s, e) => ApplySettings();

            _closeButton = new Button { Text = "Fechar", Left = 300, Top = 172, Width = 90 };
            _closeButton.Click += (s, e) => Close();

            Controls.Add(lblPreset);
            Controls.Add(_presetCombo);
            Controls.Add(lblIntensity);
            Controls.Add(_intensityTrack);
            Controls.Add(lblSharpness);
            Controls.Add(_sharpnessTrack);
            Controls.Add(_enableCheck);
            Controls.Add(_startupCheck);
            Controls.Add(_applyButton);
            Controls.Add(_closeButton);
        }

        private void LoadSettings()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\DaltonismoFilter", writable: false);
                var preset = key?.GetValue("Preset") as string ?? "Deuteranopia";
                var enabledVal = key?.GetValue("Enabled");
                var intensityVal = key?.GetValue("Intensity");
                var sharpVal = key?.GetValue("Sharpness");

                _presetCombo.SelectedItem = preset;
                _enableCheck.Checked = (enabledVal is int iVal) && iVal != 0;
                _intensityTrack.Value = (int)(intensityVal is int iv ? Math.Max(0, Math.Min(100, iv)) : 100);
                _sharpnessTrack.Value = (int)(sharpVal is int sv ? Math.Max(0, Math.Min(100, sv)) : 0);

                // Habilita nitidez apenas quando preset for Tritanopia
                _sharpnessTrack.Enabled = string.Equals(preset, "Tritanopia", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                // ignorar falhas de leitura
            }
        }

        private void SaveSettingsToRegistry(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\DaltonismoFilter");
                key.SetValue("Preset", (_presetCombo.SelectedItem as string) ?? "Deuteranopia", RegistryValueKind.String);
                key.SetValue("Enabled", enabled ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("Intensity", _intensityTrack.Value, RegistryValueKind.DWord);
                key.SetValue("Sharpness", _sharpnessTrack.Value, RegistryValueKind.DWord);
            }
            catch
            {
                // não propagar
            }
        }

        private void ApplySettings()
        {
            var presetKey = (_presetCombo.SelectedItem as string) ?? "Deuteranopia";
            var preset = GetPresetByKey(presetKey);
            var intensity = _intensityTrack.Value;
            var sharpness = _sharpnessTrack.Value;
            var enabled = _enableCheck.Checked;

            var working = preset;

            if (string.Equals(presetKey, "Tritanopia", StringComparison.OrdinalIgnoreCase) && sharpness != 50)
            {
                working = AdjustPresetForSharpness(preset, sharpness);
            }

            // Interpola entre identidade e preset
            var result = new float[25];
            var t = intensity / 100f;
            for (var i = 0; i < 25; i++)
            {
                var identityVal = ((i % 6) == 0) ? 1f : 0f;
                result[i] = identityVal + t * (working[i] - identityVal);
            }

            MagnificationInterop.SetEffectMatrix(result);

            if (enabled)
            {
                if (!MagnificationInterop.SetCurrentEffect())
                {
                    MessageBox.Show("Falha ao aplicar efeito de cor. Verifique privilégios ou disponibilidade da API.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                MagnificationInterop.SetNone();
            }

            SaveSettingsToRegistry(enabled);
        }

        private void OnPresetChanged()
        {
            var preset = (_presetCombo.SelectedItem as string) ?? "Deuteranopia";
            _sharpnessTrack.Enabled = string.Equals(preset, "Tritanopia", StringComparison.OrdinalIgnoreCase);
        }

        private void OnIntensityChanged()
        {
            // Aplicação em tempo real se estiver habilitado
            if (_enableCheck.Checked)
            {
                ApplySettings();
            }
        }

        private void OnSharpnessChanged()
        {
            if (_enableCheck.Checked && string.Equals((_presetCombo.SelectedItem as string), "Tritanopia", StringComparison.OrdinalIgnoreCase))
            {
                ApplySettings();
            }
        }

        private void OnEnableChanged()
        {
            ApplySettings();
        }

        private void SetStartupEnabled(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
                if (key == null) return;
                if (enable)
                {
                    key.SetValue("DaltonismoFilter", $"\"{Application.ExecutablePath}\"");
                }
                else
                {
                    key.DeleteValue("DaltonismoFilter", false);
                }
            }
            catch
            {
                // ignorar
            }
        }

        private float[] GetPresetByKey(string key)
        {
            return key switch
            {
                "Protanopia" => Presets.Protanopia,
                "Tritanopia" => Presets.Tritanopia,
                _ => Presets.Deuteranopia
            };
        }

        private float[] AdjustPresetForSharpness(float[] basePreset, int sharpnessPercent)
        {
            if (basePreset == null || basePreset.Length != 25) return basePreset;
            var adjusted = basePreset.ToArray();

            var sharpFactor = 1f + sharpnessPercent / 100f;
            var contrastFactor = 1f + (sharpnessPercent / 100f);

            // reforça R (índices 0,1,2)
            adjusted[0] *= sharpFactor;
            adjusted[1] *= sharpFactor;
            adjusted[2] *= sharpFactor;

            // aplica contraste nas 3x3 principais
            for (var row = 0; row < 3; row++)
            {
                for (var col = 0; col < 3; col++)
                {
                    var idx = row * 5 + col;
                    adjusted[idx] *= contrastFactor;
                }
            }

            var offset = 0.5f * (1f - contrastFactor);
            adjusted[4] += offset;
            adjusted[9] += offset;
            adjusted[14] += offset;

            return adjusted;
        }
    }
}