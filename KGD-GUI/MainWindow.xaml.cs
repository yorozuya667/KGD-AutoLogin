using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace KGD_GUI
{
    public partial class MainWindow : Window
    {
        private List<Profile> _profiles = ProfileStore.Load();

        public MainWindow()
        {
            InitializeComponent();
            LogExpander.IsExpanded = false;        // журнал скрыт по умолчанию
            ProfilesList.ItemsSource = _profiles;
            RememberBox.IsChecked = true;
        }

        async void Login_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesList.SelectedItem is not Profile p)
            {
                Toast("Выберите профиль");
                return;
            }

            try
            {
                Status.Text = $"Входим в «{p.Name}»…";
                await LoginService.LoginAsync(p, AppendLog); // всё в спойлер
                Status.Text = "Вход выполнен.";
                await OnLoginSuccessAsync(p);
            }
            catch (Exception ex)
            {
                Status.Text = "Ошибка входа. Подробности — в журнале.";
                LogExpander.IsExpanded = true;

                AppendLog($"[{DateTime.Now:HH:mm:ss}] {ShortError(ex)}");
                AppendLog(new string('-', 60));
                AppendLog(ex.ToString());
            }
        }

        private static string ShortError(Exception ex)
        {
            var msg = ex?.Message ?? string.Empty;
            const string marker = "============================";
            var i = msg.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i >= 0) msg = msg[..i];
            msg = msg.Replace("\r", " ").Replace("\n", " ").Trim();
            return msg.Length == 0 ? ex.GetType().Name : msg;
        }

        void Add_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "PKCS#12 (*.p12)|*.p12", Title = "Выберите файл .p12" };
            if (dlg.ShowDialog() != true) return;

            var pass = PasswordPrompt.Show("Пароль к .p12:");
            if (string.IsNullOrEmpty(pass)) return;

            var (display, thumb, _) = CertInfo.Read(dlg.FileName, pass);

            var prof = new Profile
            {
                Id = thumb ?? Guid.NewGuid().ToString("N"),
                Name = string.IsNullOrWhiteSpace(display) ? Path.GetFileNameWithoutExtension(dlg.FileName) : display,
                P12Path = dlg.FileName,
                Remember = RememberBox.IsChecked == true,
                Secret = (RememberBox.IsChecked == true) ? Crypto.Protect(pass) : null
            };

            _profiles.Add(prof);
            ProfileStore.Save(_profiles);
            RefreshList();
            ProfilesList.SelectedItem = prof;
            Toast("Профиль добавлен.");
        }

        void ChangePass_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesList.SelectedItem is not Profile p) { Toast("Выберите профиль"); return; }
            var pass = PasswordPrompt.Show("Новый пароль к .p12:");
            if (string.IsNullOrEmpty(pass)) return;

            p.Remember = true;
            p.Secret = Crypto.Protect(pass);
            ProfileStore.Save(_profiles);
            Toast("Пароль обновлён.");
        }

        void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesList.SelectedItem is not Profile p) return;
            if (MessageBox.Show($"Удалить профиль «{p.Name}»?", "Удаление",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            _profiles.Remove(p);
            ProfileStore.Save(_profiles);
            RefreshList();
        }

        void Rename_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesList.SelectedItem is not Profile p) { Toast("Выберите профиль"); return; }
            var name = InputDialog.Show(this, "Переименование профиля", "Новое имя:", p.Name);
            if (!string.IsNullOrWhiteSpace(name))
            {
                p.Name = name.Trim();
                ProfileStore.Save(_profiles);
                RefreshList();
            }
        }

        void ChangeCert_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesList.SelectedItem is not Profile p) { Toast("Выберите профиль"); return; }
            var dlg = new OpenFileDialog { Filter = "PKCS#12 (*.p12)|*.p12", Title = "Выберите новый файл ЭЦП" };
            if (dlg.ShowDialog() == true)
            {
                p.P12Path = dlg.FileName;
                p.Secret = null; // новый ключ — пароль сбрасываем
                ProfileStore.Save(_profiles);
                RefreshList();
                Toast("Файл ЭЦП обновлён.");
            }
        }

        void ProfilesList_MouseDoubleClick(object s, MouseButtonEventArgs e) => Login_Click(s, e);

        void Toast(string msg) => Status.Text = msg;

        private async Task OnLoginSuccessAsync(Profile p)
        {
            await Task.Delay(100);
            var suggested = Path.GetFileNameWithoutExtension(p.P12Path);
            var needName = string.IsNullOrWhiteSpace(p.Name) || p.Name == suggested;

            if (needName)
            {
                var name = InputDialog.Show(this, "Имя профиля", "Как назвать профиль?", p.Name ?? suggested);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    p.Name = name.Trim();
                    ProfileStore.Save(_profiles);
                    RefreshList();
                }
            }
        }

        private void RefreshList()
        {
            ProfilesList.ItemsSource = null;
            ProfilesList.ItemsSource = _profiles;
        }

        private void AppendLog(string line)
        {
            if (LogBox == null) return;
            _ = Dispatcher.InvokeAsync(() =>
            {
                LogBox.AppendText(line + Environment.NewLine);
                if (LogExpander.IsExpanded) LogBox.ScrollToEnd();
            });
        }
    }
}
