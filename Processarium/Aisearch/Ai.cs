using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Processarium
{
    // отдельное окно с AI (duck.ai) для поиска информации о процессе
    public class AiSearch : Form
    {
        private readonly WebView2 _web = new WebView2 { Dock = DockStyle.Fill };
        private readonly string _context;

        public AiSearch(string processName)
        {
            _context = processName;
            Text = "AI поиск — " + processName;
            Size = new Size(1000, 720);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterScreen;

            var top = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            var lbl = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Процесс: " + processName + "   —   спроси AI ниже (duck.ai)",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };
            var btnCopy = new Button { Dock = DockStyle.Right, Width = 160, Text = "Скопировать вопрос" };
            btnCopy.Click += (s, e) => { try { Clipboard.SetText(BuildQuestion()); } catch { } };
            var btnBrowser = new Button { Dock = DockStyle.Right, Width = 150, Text = "Открыть в браузере" };
            btnBrowser.Click += (s, e) => OpenBrowser();
            top.Controls.Add(lbl);
            top.Controls.Add(btnCopy);
            top.Controls.Add(btnBrowser);

            Controls.Add(_web);
            Controls.Add(top);

            Load += async (s, e) =>
            {
                try
                {
                    // Используем отдельную папку профиля в LocalAppData (необходимо при запуске от администратора)
                    string userDataFolder = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Processarium",
                        "WebView2");
                    var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
                    if (IsDisposed) return;
                    await _web.EnsureCoreWebView2Async(env);
                    if (IsDisposed) return;
                    _web.CoreWebView2.Navigate("https://duck.ai/");
                }
                catch
                {
                    // если WebView2 недоступен — открываем в обычном браузере
                    OpenBrowser();
                    if (!IsDisposed) Close();
                }
            };
        }

        private string BuildQuestion() =>
            $"Что за процесс {_context} в Windows? Зачем он нужен, безопасен ли он, можно ли его завершить? Ответь кратко по-русски.";

        private void OpenBrowser()
        {
            try { Process.Start(new ProcessStartInfo("https://duck.ai/") { UseShellExecute = true }); }
            catch { }
        }
    }
}