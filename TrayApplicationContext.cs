using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DaltonismoFilter
{
    internal sealed class TrayApplicationContext : ApplicationContext, IDisposable
    {
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _startupItem;
        private bool _enabled;
        private string _currentPresetKey = "Tritanopia";
        private int _intensity = 100; // 0-100
        private int _sharpness = 100; // 0-100 (aplica apenas em Tritanopia) -- padrão aumentado para 100%
        private ToolStripLabel? _intensityLabel;
        private ToolStripLabel? _sharpnessLabel;
        private TrackBar? _sharpnessTrack;
        private TrackBar? _intensityTrack;

        public TrayApplicationContext()
        {
            _tray = new NotifyIcon
            {
                Text = "DaltonismoFilter",
                Visible = true,
                Icon = System.Drawing.SystemIcons.Application
            };

            // Carrega estado salvo (preset, intensidade, nitidez e se está habilitado)
            LoadSettings();

            var menu = new ContextMenuStrip();

            _toggleItem = new ToolStripMenuItem("Ativar Filtro", null, ToggleClicked);
            var submenu = new ToolStripMenuItem("Tipo");
            submenu.DropDownItems.Add(new ToolStripMenuItem("Protanopia", null, (_, _) => ApplyPreset(Presets.Protanopia, "Protanopia")));
            submenu.DropDownItems.Add(new ToolStripMenuItem("Deuteranopia", null, (_, _) => ApplyPreset(Presets.Deuteranopia, "Deuteranopia")));
            submenu.DropDownItems.Add(new ToolStripMenuItem("Tritanopia", null, (_, _) => ApplyPreset(Presets.Tritanopia, "Tritanopia")));

            // Intensidade: TrackBar hospedado diretamente no menu (visível sem abrir submenu)
            _intensityTrack = new TrackBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = _intensity,
                TickStyle = TickStyle.None,
                Width = 140
            };
            _intensityTrack.ValueChanged += (s, e) => OnIntensityChanged(_intensityTrack.Value);
            var intensityHost = new ToolStripControlHost(_intensityTrack) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false, Width = 160 };
            _intensityLabel = new ToolStripLabel($"{_intensity}%");

            // Nitidez (sharpness) - específico para Tritanopia, também hospedado diretamente no menu
            _sharpnessTrack = new TrackBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = _sharpness,
                TickStyle = TickStyle.None,
                Width = 140,
                Enabled = _currentPresetKey == "Tritanopia"
            };
            _sharpnessTrack.ValueChanged += (s, e) => OnSharpnessChanged(_sharpnessTrack.Value);
            var sharpnessHost = new ToolStripControlHost(_sharpnessTrack) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false, Width = 160 };
            _sharpnessLabel = new ToolStripLabel($"{_sharpness}%");

            _startupItem = new ToolStripMenuItem("Iniciar com Windows", null, StartupClicked) { Checked = IsStartupEnabled() };
            var exitItem = new ToolStripMenuItem("Sair", null, ExitClicked);

            menu.Items.Add(_toggleItem);
            menu.Items.Add(submenu);

            // adiciona controles de intensidade e nitidez diretamente à lista principal do menu
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripLabel("Intensidade:"));
            menu.Items.Add(intensityHost);
            menu.Items.Add(_intensityLabel);

            menu.Items.Add(new ToolStripLabel("Nitidez (Tritanopia):"));
            menu.Items.Add(sharpnessHost);
            menu.Items.Add(_sharpnessLabel);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_startupItem);
            menu.Items.Add(exitItem);

            _tray.ContextMenuStrip = menu;

            // Aplica preset carregado por padrão (considerando intensidade e nitidez)
            ApplyPreset(GetPresetByKey(_currentPresetKey), _currentPresetKey);

            // Registrar eventos do sistema para reaplicar o efeito quando necessário
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;

            // Se estava habilitado na última sessão, reaplica
            if (_enabled)
            {
                if (!TryApplyCurrentEffect())
                {
                    // mensagem já mostrada por TryApplyCurrentEffect
                }
                _toggleItem.Text = "Desativar Filtro";
            }

            UpdateTrayTooltip();
        }

        private void OnIntensityChanged(int value)
        {
            _intensity = value;
            if (_intensityLabel != null) _intensityLabel.Text = $"{_intensity}%";

            // Reaplica o preset com a nova intensidade (considera nitidez se Tritanopia)
            var preset = GetPresetByKey(_currentPresetKey);
            SetEffectWithIntensityAndSharpness(preset, _intensity, _sharpness);

            // Atualiza tooltip e tenta aplicar se ativo
            UpdateTrayTooltip();
            if (_enabled && !TryApplyCurrentEffect()) { }

            SaveSettings();
        }

        private void OnSharpnessChanged(int value)
        {
            _sharpness = value;
            if (_sharpnessLabel != null) _sharpnessLabel.Text = $"{_sharpness}%";

            // Reaplica somente se estamos usando Tritanopia (preserva comportamento para outros presets)
            var preset = GetPresetByKey(_currentPresetKey);
            SetEffectWithIntensityAndSharpness(preset, _intensity, _sharpness);

            // Atualiza tooltip e tenta aplicar se ativo
            UpdateTrayTooltip();
            if (_enabled && !TryApplyCurrentEffect()) { }

            SaveSettings();
        }

        private void ToggleClicked(object? sender, EventArgs e)
        {
            if (_enabled)
            {
                MagnificationInterop.SetNone();
                _enabled = false;
                _toggleItem.Text = "Ativar Filtro";
            }
            else
            {
                // Ao ativar, tenta aplicar a matriz atual
                _enabled = true;
                _toggleItem.Text = "Desativar Filtro";
                if (!TryApplyCurrentEffect())
                {
                    // falha tratada dentro TryApplyCurrentEffect
                }
            }

            UpdateTrayTooltip();
            SaveSettings();
        }

        private void ApplyPreset(float[] matrix5x5, string presetKey)
        {
            _currentPresetKey = presetKey;

            // Ativa/desativa controle de nitidez conforme preset
            if (_sharpnessTrack != null) _sharpnessTrack.Enabled = presetKey == "Tritanopia";

            SetEffectWithIntensityAndSharpness(matrix5x5, _intensity, _sharpness);

            if (_enabled)
            {
                if (!TryApplyCurrentEffect())
                {
                    // falha tratada dentro TryApplyCurrentEffect
                }
            }

            UpdateTrayTooltip();
            SaveSettings();
        }

        private void SetEffectWithIntensityAndSharpness(float[] preset, int intensityPercent, int sharpnessPercent)
        {
            // Se for Tritanopia, ajuste o preset aplicando "nitidez" antes da interpolação
            float[] workingPreset = preset;
            if (_currentPresetKey == "Tritanopia" && sharpnessPercent != 0)
            {
                workingPreset = AdjustPresetForSharpness(preset, sharpnessPercent);
            }

            // Interpola entre identidade e preset: result = I + t*(preset - I)
            var result = new float[25];
            var t = intensityPercent / 100f;
            for (var i = 0; i < 25; i++)
            {
                var identityVal = ((i % 6) == 0) ? 1f : 0f; // diag indexes 0,6,12,18,24
                result[i] = identityVal + t * (workingPreset[i] - identityVal);
            }

            MagnificationInterop.SetEffectMatrix(result);
            // Não chamamos SetCurrentEffect aqui sem verificar _enabled; TryApplyCurrentEffect fará a tentativa se necessário.
        }

        /// <summary>
        /// Aplica um ajuste de "nitidez" e contraste específico para Tritanopia.
        /// Estratégia:
        /// - aumenta a contribuição das colunas que alimentam o canal R (índices 0,1,2) para reforçar vermelhos;
        /// - aplica ganho de contraste aos coeficientes RGB (3x3) e ajusta offset para manter o ponto médio.
        /// </summary>
        private float[] AdjustPresetForSharpness(float[] basePreset, int sharpnessPercent)
        {
            if (basePreset == null || basePreset.Length != 25) return basePreset;
            var adjusted = basePreset.ToArray();

            // sharpFactor: 1.0 (0%) .. 2.0 (100%) -> 50% => 1.5
            var sharpFactor = 1f + sharpnessPercent / 100f;

            // contrastFactor: aplica aumento de contraste proporcional (usar metade do ganho para suavizar)
            var contrastFactor = 1f + (sharpnessPercent / 100f);

            // 1) Aumenta levemente os coeficientes que contribuem para o canal R (Rout = índices 0,1,2)
            adjusted[0] = adjusted[0] * sharpFactor;
            adjusted[1] = adjusted[1] * sharpFactor;
            adjusted[2] = adjusted[2] * sharpFactor;

            // 2) Aplica ganho de contraste nos coeficientes 3x3 (R,G,B linhas, colunas 0..2)
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    var idx = row * 5 + col;
                    adjusted[idx] = adjusted[idx] * contrastFactor;
                }
            }

            // 3) Ajusta offsets (índices 4,9,14) para manter ponto médio após aumento de contraste:
            //    new = contrast*(old) + offset => offset = 0.5*(1 - contrast)
            var offset = 0.5f * (1f - contrastFactor);
            adjusted[4] = adjusted[4] + offset;
            adjusted[9] = adjusted[9] + offset;
            adjusted[14] = adjusted[14] + offset;

            return adjusted;
        }

        /// <summary>
        /// Tenta aplicar a matriz atual via Magnification API e exibe balloon em caso de falha.
        /// </summary>
        /// <returns>true se aplicado com sucesso, false caso contrário.</returns>
        private bool TryApplyCurrentEffect()
        {
            try
            {
                var ok = MagnificationInterop.SetCurrentEffect();
                if (!ok)
                {
                    _tray.ShowBalloonTip(3000, "DaltonismoFilter", "Falha ao aplicar efeito de cor. Execute o aplicativo com privilégios adequados.", ToolTipIcon.Warning);
                }

                return ok;
            }
            catch (Exception ex)
            {
                _tray.ShowBalloonTip(3000, "DaltonismoFilter", $"Erro ao aplicar efeito: {ex.Message}", ToolTipIcon.Error);
                return false;
            }
        }

        private void StartupClicked(object? sender, EventArgs e)
        {
            var enable = !IsStartupEnabled();
            SetStartupEnabled(enable);
            _startupItem.Checked = enable;
        }

        private bool IsStartupEnabled()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: false);
            if (key == null) return false;
            var val = key.GetValue("DaltonismoFilter") as string;
            return !string.IsNullOrEmpty(val);
        }

        private void SetStartupEnabled(bool enable)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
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

        private void ExitClicked(object? sender, EventArgs e)
        {
            _tray.Visible = false;
            MagnificationInterop.SetNone();
            Application.Exit();
        }

        private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
        {
            // Reaplica o efeito após mudança de display
            if (_enabled)
            {
                TryApplyCurrentEffect();
            }
        }

        private void SystemEvents_SessionSwitch(object? sender, SessionSwitchEventArgs e)
        {
            // Reaplica no logon/desbloqueio
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.SessionLogon)
            {
                if (_enabled)
                {
                    TryApplyCurrentEffect();
                }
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

        private void SaveSettings()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\DaltonismoFilter");
                key.SetValue("Enabled", _enabled ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("Preset", _currentPresetKey ?? "Deuteranopia", RegistryValueKind.String);
                key.SetValue("Intensity", _intensity, RegistryValueKind.DWord);
                key.SetValue("Sharpness", _sharpness, RegistryValueKind.DWord);
            }
            catch
            {
                // não propagar erros de gravação
            }
        }

        private void LoadSettings()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\DaltonismoFilter", writable: false);
                if (key == null) return;
                var enabledVal = key.GetValue("Enabled");
                if (enabledVal is int intVal) _enabled = intVal != 0;
                var presetVal = key.GetValue("Preset") as string;
                if (!string.IsNullOrEmpty(presetVal)) _currentPresetKey = presetVal;
                var intensityVal = key.GetValue("Intensity");
                if (intensityVal is int iVal) _intensity = Math.Max(0, Math.Min(100, iVal));
                var sharpVal = key.GetValue("Sharpness");
                if (sharpVal is int sVal) _sharpness = Math.Max(0, Math.Min(100, sVal));
            }
            catch
            {
                // ignorar falhas de leitura
            }
        }

        private void UpdateTrayTooltip()
        {
            try
            {
                var text = $"DaltonismoFilter - {_currentPresetKey} {_intensity}% {_sharpness}%";
                if (text.Length > 63) text = text.Substring(0, 63);
                _tray.Text = text;
            }
            catch
            {
                // ignorar erros ao atualizar tooltip
            }
        }

        public new void Dispose()
        {
            // desinscrever eventos do sistema
            SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;

            _tray.Dispose();
            base.Dispose();
        }
    }
}