namespace MediaManager.Net;

using CloakBrowser;
using Examples.Common;
using Microsoft.Playwright;

internal class CloakWrapper : IPlayWrightWrapper<CloakWrapper>
{
    private readonly string initialUrl;

    private readonly string cookieFile;

    private readonly bool loadMedia;

    private readonly string userDataDirectory;

    private CloakContextHandle? browser;

    private IBrowserContext? context;

    private IPage? page;

    private CloakWrapper(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "")
    {
        this.initialUrl = initialUrl;
        this.cookieFile = cookieFile;
        this.loadMedia = loadMedia;
        this.userDataDirectory = userDataDirectory.IfNullOrWhiteSpace(@"D:\Temp\CloakBrowser00");
    }

    public static CloakWrapper Create(string initialUrl = "", string cookieFile = "", bool loadMedia = false, string userDataDirectory = "") => 
        new(initialUrl, cookieFile, loadMedia, userDataDirectory);

    public ValueTask<IPage> PageAsync() => this.page is null ? this.InitializeAsync(this.initialUrl) : ValueTask.FromResult(this.page);

    private async ValueTask<IPage> InitializeAsync(string url)
    {
        if (!Path.Exists(this.userDataDirectory))
        {
            Directory.CreateDirectory(this.userDataDirectory);
        }

        this.browser = await CloakLauncher.LaunchPersistentContextAsync(this.userDataDirectory, new LaunchContextOptions
        {
            Headless = false,
            Humanize = true,
            //HumanPreset = HumanPreset.Careful,
            LicenseKey = "",
        });
        this.context = this.browser.Context;
        if (this.cookieFile.IsNotNullOrWhiteSpace())
        {
            Cookie[] cookies = await JsonHelper.DeserializeFromFileAsync<Cookie[]>(this.cookieFile);
            await this.context.AddCookiesAsync(cookies);
        }

        this.page = await this.context.NewPageAsync();
        if (!this.loadMedia)
        {
            await this.page.AbortMediaAsync();
        }

        if (url.IsNotNullOrWhiteSpace())
        {
            IResponse? response = await this.page.GotoAsync(url);
            Debug.Assert(response is not null && response.Ok);
        }

        return this.page;
    }

    public async ValueTask DisposeAsync()
    {
        try { }
        finally
        {
            if (this.page is not null)
            {
                await this.page.CloseAsync();
            }
        }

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

    public async Task<IPage> RestartAsync(TimeSpan? wait = null, string initialUrl = "", CancellationToken cancellationToken = default)
    {
        await this.DisposeAsync();
        await Task.Delay(wait ??= PageHelper.DefaultErrorWait, cancellationToken);
        return await this.InitializeAsync(initialUrl);
    }

    public async Task<string> GetUrlAsync() => (await this.PageAsync()).Url;
}