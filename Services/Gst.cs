using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace TaskApp.Services;

public record GstInfo(string Gstin, string LegalName, string? TradeName, string? Status, string? Address,
    string? RegistrationDate, string? Constitution, string Source, DateTime FetchedAt);

public record GstStep(string Id, string? Captcha, GstInfo? Info);

public class GstException(string msg) : Exception(msg);

public interface IGstLookup
{
    Task<GstStep> Start(string gstin);
    Task<GstStep> Submit(string id, string captcha);
    Task Close(string id);
}

public class GstPortal(ILogger<GstPortal> log) : IGstLookup, IAsyncDisposable
{
    const string Url = "https://services.gst.gov.in/services/searchtp";
    const string GstinBox = "#for_gstin", Image = "#imgCaptcha", CaptchaBox = "#fo-captcha", SearchButton = "#lotsearch";
    const string Wrong = @"enter\s+(a\s+)?valid\s+(letters|captcha|characters)|(invalid|incorrect|wrong)\s+(captcha|letters|characters)|captcha\s*(is\s*)?(invalid|incorrect|wrong|mismatch)";
    const string Missing = @"no records? found|no taxpayers? found|no data found|invalid gstin";
    const int MaxSessions = 2, MaxAttempts = 3;

    class Session
    {
        public required string Gstin;
        public required IBrowser Browser;
        public IPage Page = null!;
        public int Attempts;
        public readonly SemaphoreSlim Lock = new(1, 1);
    }

    readonly ConcurrentDictionary<string, Session> sessions = new();
    readonly SemaphoreSlim slots = new(MaxSessions, MaxSessions);
    IPlaywright? playwright;

    public async Task<GstStep> Start(string gstin)
    {
        if (!await slots.WaitAsync(0))
            throw new GstException("Another lookup is in progress. Please try again in a few minutes.");

        var id = Guid.NewGuid().ToString("N");
        try
        {
            playwright ??= await Playwright.CreateAsync();
            var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var s = new Session { Gstin = gstin, Browser = browser };
            sessions[id] = s;
            s.Page = await browser.NewPageAsync(new() { Locale = "en-IN" });
            await s.Page.GotoAsync(Url, new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 60000 });

            var box = s.Page.Locator(GstinBox);
            await box.WaitForAsync(new() { Timeout = 30000 });
            await s.Page.WaitForTimeoutAsync(1500);
            await box.ClickAsync();
            await box.PressSequentiallyAsync(gstin, new() { Delay = 70 });
            await box.PressAsync("Tab");
            try { await s.Page.Locator(Image).WaitForAsync(new() { Timeout = 10000 }); }
            catch (TimeoutException)
            {
                await box.ClickAsync();
                await box.PressAsync("End");
                await box.PressAsync("Tab");
            }
            var image = await ReadCaptcha(s.Page);

            _ = Expire(id);
            return new GstStep(id, image, null);
        }
        catch (Exception e)
        {
            log.LogWarning(e, "GST portal page could not be opened");
            if (sessions.ContainsKey(id)) await Close(id);
            else slots.Release();
            throw new GstException("The GST portal could not be reached or did not show a CAPTCHA. Please try again.");
        }
    }

    public async Task<GstStep> Submit(string id, string captcha)
    {
        if (!sessions.TryGetValue(id, out var s))
            throw new GstException("The CAPTCHA session has expired. Please start again.");
        if (!await s.Lock.WaitAsync(0))
            throw new GstException("The CAPTCHA is already being submitted. Please start again.");

        var keepOpen = false;
        try
        {
            var oldSrc = await s.Page.Locator(Image).GetAttributeAsync("src");
            await s.Page.Locator(CaptchaBox).FillAsync(captcha);
            await s.Page.Locator(SearchButton).ClickAsync();
            s.Attempts++;

            string outcome;
            try
            {
                var handle = await s.Page.WaitForFunctionAsync(@"p => {
                    const text = document.body.innerText;
                    if (/legal name of (the )?business/i.test(text) && text.toUpperCase().includes(p.gstin)) return 'result';
                    if (new RegExp(p.missing, 'i').test(text)) return 'missing';
                    const img = document.querySelector(p.image);
                    if (new RegExp(p.wrong, 'i').test(text) && (p.first || (img && img.getAttribute('src') !== p.oldSrc))) return 'wrong';
                    return false;
                }", new { gstin = s.Gstin, missing = Missing, wrong = Wrong, image = Image, oldSrc, first = s.Attempts == 1 },
                    new() { Timeout = 45000, PollingInterval = 500 });

                outcome = await handle.JsonValueAsync<string>();
            }
            catch (TimeoutException)
            {
                var body = await s.Page.InnerTextAsync("body");
                if (!Regex.IsMatch(body, Wrong, RegexOptions.IgnoreCase)) throw;
                outcome = "wrong";
            }

            if (outcome == "missing") throw new GstException("The GST portal found no taxpayer for this GSTIN.");
            if (outcome == "wrong")
            {
                if (s.Attempts >= MaxAttempts) throw new GstException("Too many wrong CAPTCHA answers. Please start again.");
                var image = await ReadCaptcha(s.Page);
                keepOpen = true;
                return new GstStep(id, image, null);
            }

            return new GstStep(id, null, Parse(s.Gstin, await s.Page.InnerTextAsync("body")));
        }
        catch (GstException) { throw; }
        catch (TimeoutException) { throw new GstException("The GST portal did not respond in time. Please try again."); }
        catch (Exception e)
        {
            log.LogWarning("GST lookup failed: {Type}", e.GetType().Name);
            throw new GstException("The GST lookup failed. Please start again.");
        }
        finally
        {
            s.Lock.Release();
            if (!keepOpen) await Close(id);
        }
    }

    public async Task Close(string id)
    {
        if (!sessions.TryRemove(id, out var s)) return;
        try { await s.Browser.CloseAsync(); }
        catch (PlaywrightException) { }
        finally { slots.Release(); }
    }

    async Task Expire(string id)
    {
        await Task.Delay(TimeSpan.FromMinutes(5));
        await Close(id);
    }

    static async Task<string> ReadCaptcha(IPage page)
    {
        await page.WaitForFunctionAsync(
            "sel => { const i = document.querySelector(sel); return i && i.complete && i.naturalWidth > 0; }",
            Image, new() { Timeout = 30000 });
        var png = await page.Locator(Image).ScreenshotAsync();
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }

    static GstInfo Parse(string gstin, string text)
    {
        var lines = text.Split('\n').Select(l => Regex.Replace(l, @"\s+", " ").Trim()).Where(l => l != "").ToArray();
        const string labels = @"^(legal name( of (the )?business)?|trade name|effective date of registration|constitution of business|gstin ?(/ ?uin)?( status)?|(address of )?principal place of business|taxpayer type|state jurisdiction.*|centre jurisdiction.*|date of cancellation.*|administrative office|other office|nature of business activities|dealing in goods and services.*)\s*(:.*)?$";

        string? Field(string label)
        {
            for (var i = 0; i < lines.Length; i++)
            {
                var m = Regex.Match(lines[i], $@"^(?:{label})\s*(?::\s*(.*))?$", RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                if (m.Groups[1].Value != "") return m.Groups[1].Value;
                if (i + 1 < lines.Length && !Regex.IsMatch(lines[i + 1], labels, RegexOptions.IgnoreCase)) return lines[i + 1];
            }
            return null;
        }

        var name = Field("legal name(?: of (?:the )?business)?")
            ?? throw new GstException("The portal result could not be read. Please try again.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

        return new GstInfo(gstin, name, Field("trade name"), Field("gstin ?(?:/ ?uin)? status"),
            Field("(?:address of )?principal place of business"), Field("effective date of registration"),
            Field("constitution of business"), $"{Url} | page sha256:{hash}", DateTime.UtcNow);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var id in sessions.Keys) await Close(id);
        playwright?.Dispose();
    }
}