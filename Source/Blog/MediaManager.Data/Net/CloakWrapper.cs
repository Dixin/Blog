namespace MediaManager.Net;

using CloakBrowser;
using Examples.Common;
using Microsoft.Playwright;

internal class CloakWrapper : IPlayWrightWrapper, ICreatable<CloakWrapper, string, string, bool, string>
{
    private readonly string initialUrl;

    private readonly string cookieFile;

    private readonly bool loadMedia;

    private readonly string userDataDirectory;

    private readonly Lock @lock = new();

    private CloakContextHandle? browser;

    private IBrowserContext? context;

    private CloakWrapper(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "")
    {
        this.initialUrl = initialUrl;
        this.cookieFile = cookieFile;
        this.loadMedia = loadMedia;
        this.userDataDirectory = userDataDirectory.IfNullOrWhiteSpace(@"D:\Temp\CloakBrowser00");
    }

    public static CloakWrapper Create(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "") =>
        new(initialUrl, cookieFile, loadMedia, userDataDirectory);

    public async Task<IPage> NewPageAsync(string url = "", CancellationToken cancellationToken = default)
    {
        if (!Path.Exists(this.userDataDirectory))
        {
            Directory.CreateDirectory(this.userDataDirectory);
        }

        lock (@lock)
        {
            this.browser ??= CloakLauncher.LaunchPersistentContextAsync(this.userDataDirectory, new LaunchContextOptions
            {
                Headless = false,
                Humanize = true,
                //HumanPreset = HumanPreset.Careful,
                LicenseKey = "cb_b821f4283c7b4db5893b463cc9d6ed97",
            }).Result;

            if (this.context is null)
            {
                this.context = this.browser.Context;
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
    }
}