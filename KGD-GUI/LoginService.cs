using Microsoft.Playwright;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace KGD_GUI;

static class LoginService
{
    // Держим живые ссылки, чтобы браузер не закрывался, когда метод вернётся
    private static IPlaywright? _pw;
    private static IBrowser? _browser;

    public static async Task LoginAsync(Profile p, Action<string>? appendLog)
    {
        var pass = p.Remember && p.Secret != null ? Crypto.Unprotect(p.Secret) : null;
        if (string.IsNullOrEmpty(pass))
            throw new InvalidOperationException("Пароль не сохранён. Смените пароль или включите «Запоминать».");

        EnsureBrowsersInstalled(appendLog);

        // 1) Поднимаем Playwright/Browser один раз и держим
        if (_pw == null)
            _pw = await Playwright.CreateAsync();

        if (_browser == null || _browser.IsConnected == false)
        {
            var launch = new BrowserTypeLaunchOptions
            {
                Headless = false,
                Channel = DetectChrome() ? "chrome" : null
            };
            _browser = await _pw.Chromium.LaunchAsync(launch);
        }

        // 2) Новая вкладка — и логин
        var page = await _browser.NewPageAsync();

        await page.GotoAsync("https://cabinet.kgd.gov.kz/knp/main/index");

        // кнопка RU/KZ
        await page.GetByText(new Regex("ВОЙТИ ПО ЭЦП|ЭЦҚ БОЙЫНША КІРУ", RegexOptions.IgnoreCase))
                  .ClickAsync();

        await AutoFillNucModalAsync(page, p.P12Path, pass);

        // 3) Ждём подтверждения входа по URL, без ожидания «закрытия»
        try
        {
            await page.WaitForURLAsync(u => u.Contains("/knp/", StringComparison.OrdinalIgnoreCase),
                                       new() { Timeout = 30000 });
            appendLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] Вход подтверждён: {page.Url}. Окно оставлено открытым.");
            // ВАЖНО: ничего не Dispose-им и не ждём событий — просто выходим из метода.
            // Браузер останется открытым, пока пользователь сам не закроет окно.
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("has been closed", StringComparison.OrdinalIgnoreCase))
        {
            // Если пользователь успел закрыть вкладку/браузер — не считаем это ошибкой входа
            appendLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] Предупреждение: окно закрыто во время ожидания. Считаю вход успешным.");
        }
    }

    static bool DetectChrome()
    {
        var p1 = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        var p2 = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
        return File.Exists(p1) || File.Exists(p2);
    }

    public static async Task AutoFillNucModalAsync(IPage page, string certPath, string certPass)
    {
        var modal = page.Locator("div.modal-dialog");
        await modal.WaitForAsync();

        await modal.Locator("input[type=file]").SetInputFilesAsync(certPath);

        var passInput = modal.Locator("input[type='password']");
        if (await passInput.CountAsync() > 0 && await passInput.First.IsVisibleAsync())
            await passInput.First.FillAsync(certPass);
        else
            await page.EvaluateAsync(@"pwd => {
                const dlg = document.querySelector('div.modal-dialog');
                const inp = dlg?.querySelector('input[type=""password""]');
                if(!inp) return;
                inp.value = pwd;
                inp.dispatchEvent(new Event('input',{bubbles:true}));
                inp.dispatchEvent(new Event('change',{bubbles:true}));
            }", certPass);

        await modal.Locator("button:has-text('Ok'), button:has-text('Ок'), button:has-text('OK')").ClickAsync();

        var select = modal.Locator("select");
        if (await select.CountAsync() > 0)
            await select.First.SelectOptionAsync(new[] { new SelectOptionValue { Index = 0 } });

        await modal.Locator("button:has-text('Выбрать'), button:has-text('Таңдау')").ClickAsync();
    }

    // Тихая докачка браузеров, вывод — в лог (спойлер)
    static void EnsureBrowsersInstalled(Action<string>? appendLog)
    {
        var oldOut = Console.Out;
        var oldErr = Console.Error;
        try
        {
            using var buf = new StringWriter();
            Console.SetOut(buf);
            Console.SetError(buf);

            Microsoft.Playwright.Program.Main(new[] { "install" });

            var text = buf.ToString();
            if (!string.IsNullOrWhiteSpace(text))
                appendLog?.Invoke(text.Trim());
        }
        finally
        {
            Console.SetOut(oldOut);
            Console.SetError(oldErr);
        }
    }
}
