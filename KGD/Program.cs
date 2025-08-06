using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;                   // Thread, ApartmentState
using System.Windows.Forms;               // OpenFileDialog
using Microsoft.Playwright;               // типы Playwright

internal static class Program
{
    static readonly string AppDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KnpAuto");
    static readonly string CfgFile = Path.Combine(AppDir, "config.json");
    static readonly string SecFile = Path.Combine(AppDir, "secret.bin");

    [STAThread]
    public static async Task Main(string[] args)
    {
        Directory.CreateDirectory(AppDir);

        if (args.Contains("--reset"))
        {
            if (File.Exists(CfgFile)) File.Delete(CfgFile);
            if (File.Exists(SecFile)) File.Delete(SecFile);
            Console.WriteLine("Сброшено.");
            return;
        }

        // мастер настройки в STA
        if (args.Contains("--setup") || !File.Exists(CfgFile) || !File.Exists(SecFile))
        {
            RunSetupSTA();
            Console.WriteLine("✓ Сохранено. Запускаю вход…");
        }

        // докачка браузеров (синхронный установщик у твоей версии Playwright)
        Microsoft.Playwright.Program.Main(new[] { "install" });

        var cfg = JsonSerializer.Deserialize<Config>(await File.ReadAllTextAsync(CfgFile))!;
        var p12Path = cfg.P12Path;
        var p12Pass = Decrypt(await File.ReadAllBytesAsync(SecFile));

        if (!File.Exists(p12Path))
        {
            Console.WriteLine($"Файл ключа не найден: {p12Path}\nЗапусти с --setup и выбери заново.");
            return;
        }

        using var pw = await Playwright.CreateAsync();
        var launch = new BrowserTypeLaunchOptions
        {
            Headless = false,
            Channel = DetectChrome() ? "chrome" : null
        };
        await using var browser = await pw.Chromium.LaunchAsync(launch);
        var page = await browser.NewPageAsync();

        await page.GotoAsync("https://cabinet.kgd.gov.kz/knp/main/index");

        await page.GetByText(new Regex("ВОЙТИ ПО ЭЦП|ЭЦҚ БОЙЫНША КІРУ", RegexOptions.IgnoreCase))
                  .ClickAsync();

        await AutoFillNucModalAsync(page, p12Path, p12Pass);

        await page.WaitForURLAsync("**/knp/*", new() { Timeout = 20000 });
        Console.WriteLine("✅ Вход выполнен. Окно оставлено открытым.");
        await Task.Delay(60000);
    }

    // ---------- Setup в STA ----------
    static void RunSetupSTA()
    {
        var t = new Thread(RunSetupBody);
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
    }

    static void RunSetupBody()
    {
        Console.WriteLine("Мастер настройки: выбери .p12 и введи пароль (пароль шифруется DPAPI).");

        var dlg = new OpenFileDialog
        {
            Filter = "PKCS#12 (*.p12)|*.p12",
            Title = "Выберите файл ЭЦП (.p12)"
        };
        if (dlg.ShowDialog() != DialogResult.OK)
        {
            Console.WriteLine("Файл не выбран. Выход.");
            Environment.Exit(1);
        }

        Console.Write("Пароль к .p12: ");
        var pass = ReadPassword();
        Console.WriteLine();

        File.WriteAllText(CfgFile, JsonSerializer.Serialize(
            new Config { P12Path = dlg.FileName },
            new JsonSerializerOptions { WriteIndented = true }));

        File.WriteAllBytes(SecFile, Encrypt(pass));
    }

    // ---------- Автозаполнение модалки НУЦ ----------
    static async Task AutoFillNucModalAsync(IPage page, string certPath, string certPass)
    {
        // ждём саму модалку
        var modal = page.Locator("div.modal-dialog");
        await modal.WaitForAsync(); // модалка появилась

        // файл .p12
        var fileInput = modal.Locator("input[type=file]");
        await fileInput.SetInputFilesAsync(certPath);

        // НАДЁЖНЫЙ ввод пароля: сначала пытаемся обычным Fill по видимому инпуту,
        // если не получилось — забиваем через JS и генерим события.
        var passInput = modal.Locator("input[type='password']");
        if (await passInput.CountAsync() > 0 && await passInput.First.IsVisibleAsync())
        {
            await passInput.First.FillAsync(certPass);
        }
        else
        {
            await page.EvaluateAsync(@"pwd => {
            const dlg = document.querySelector('div.modal-dialog');
            if (!dlg) return;
            const inp = dlg.querySelector('input[type=""password""]');
            if (!inp) return;
            inp.focus();
            inp.value = pwd;
            inp.dispatchEvent(new Event('input', { bubbles: true }));
            inp.dispatchEvent(new Event('change', { bubbles: true }));
        }", certPass);
        }

        // клик по локальной кнопке Ok возле поля пароля (внутри модалки)
        await modal.Locator("button:has-text('Ok'), button:has-text('Ок'), button:has-text('OK')").ClickAsync();

        // если список ключей появился — выбираем первый
        var select = modal.Locator("select");
        if (await select.CountAsync() > 0)
            await select.First.SelectOptionAsync(new[] { new SelectOptionValue { Index = 0 } });

        // финальная кнопка "Выбрать / Таңдау"
        await modal.Locator("button:has-text('Выбрать'), button:has-text('Таңдау')").ClickAsync();
    }


    // ---------- Утилиты ----------
    static bool DetectChrome()
    {
        var p1 = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        var p2 = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
        return File.Exists(p1) || File.Exists(p2);
    }

    static string ReadPassword()
    {
        var sb = new StringBuilder();
        while (true)
        {
            var k = Console.ReadKey(intercept: true);
            if (k.Key == ConsoleKey.Enter) break;
            if (k.Key == ConsoleKey.Backspace && sb.Length > 0) { sb.Length--; continue; }
            if (!char.IsControl(k.KeyChar)) sb.Append(k.KeyChar);
        }
        return sb.ToString();
    }

    static byte[] Encrypt(string plain)
    {
        var data = Encoding.UTF8.GetBytes(plain);
        return ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
    }

    static string Decrypt(byte[] blob)
    {
        var data = ProtectedData.Unprotect(blob, null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(data);
    }

    record Config { public string P12Path { get; set; } = ""; }
}
