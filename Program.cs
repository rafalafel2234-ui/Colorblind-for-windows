using System;
using System.Windows.Forms;

namespace DaltonismoFilter
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (!MagnificationInterop.MagInitialize())
            {
                MessageBox.Show("Falha ao inicializar Magnification API.", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Cria o contexto de bandeja (mantém o ícone/menu)
            var trayContext = new TrayApplicationContext();

            // Abre a janela de configurações uma vez quando o app é iniciado (por exemplo via Menu Iniciar)
            using (var settings = new SettingsForm())
            {
                settings.ShowDialog();
            }

            // Executa o loop de mensagem com o contexto de bandeja
            Application.Run(trayContext);

            MagnificationInterop.MagUninitialize();
        }
    }
}