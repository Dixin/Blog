namespace MediaManager.Net;

using Examples.Common;
using Microsoft.Playwright;

internal class PlayWrightWrapper : IPlayWrightWrapper, ICreatable<PlayWrightWrapper, string, string, bool, string>
{
    private readonly string initialUrl;

    private readonly string cookieFile;

    private readonly bool loadMedia;

    private readonly string userDataDirectory;

    private readonly Lock @lock = new();

    private IPlaywright? playwright;

    private IBrowser? browser;

    private IBrowserContext? context;

    private PlayWrightWrapper(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "")
    {
        this.initialUrl = initialUrl;
        this.cookieFile = cookieFile;
        this.loadMedia = loadMedia;
        this.userDataDirectory = userDataDirectory;
    }

    public static PlayWrightWrapper Create(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "") =>
        new(initialUrl, cookieFile, loadMedia, userDataDirectory);

    public async Task<IPage> NewPageAsync(string url = "", CancellationToken cancellationToken = default)
    {
        if (!Path.Exists(this.userDataDirectory))
        {
            Directory.CreateDirectory(this.userDataDirectory);
        }

        lock (@lock)
        {
            this.playwright ??= Playwright.CreateAsync().Result;
            if (this.context is null)
            {
                this.context = this.playwright.Chromium.LaunchPersistentContextAsync(this.userDataDirectory, new BrowserTypeLaunchPersistentContextOptions() { Headless = false }).Result;
                this.browser = this.context.Browser;
                if (this.cookieFile.IsNotNullOrWhiteSpace())
                {
                    Cookie[] cookies = JsonHelper.DeserializeFromFile<Cookie[]>(this.cookieFile);
                    this.context.AddCookiesAsync(cookies).Wait();
                }
            }
        }

        IPage page = await this.context.NewPageAsync();
        if (!this.loadMedia)
        {
            await page.AbortMediaAsync();
        }

        if (url.IsNotNullOrWhiteSpace())
        {
            IResponse? response = await page.GotoAsync(url);
            Debug.Assert(response is not null && response.Ok);
        }

        return page;
    }

    public async ValueTask DisposeAsync()
    {
        try { }
        finally
        {
            if (this.context is not null)
            {
                await this.context.DisposeAsync();
            }
        }

        try { }
        finally
        {
            if (this.browser is not null)
            {
                await this.browser.DisposeAsync();
            }
        }

        try { }
        finally
        {
            this.playwright?.Dispose();
        }
    }

    internal static async Task ConvertCookies(string cookieFile)
    {
        string text = await File.ReadAllTextAsync(cookieFile);
        text = text
            .ReplaceIgnoreCase(@"""sameSite"": ""no_restriction""", @"""sameSite"": ""none""")
            .ReplaceIgnoreCase(@"""sameSite"": ""unspecified""", @"""sameSite"": null");
        await File.WriteAllTextAsync(cookieFile, text);
    }
}
