namespace MediaManager.Net;

using Examples.Common;
using Microsoft.Playwright;

public interface IPlayWrightWrapper: IAsyncDisposable
{
    //ValueTask<IPage> PageAsync();
    Task<IPage> NewPageAsync(string url, CancellationToken cancellationToken);

    async Task<IPage> RestartAsync(TimeSpan? wait = null, string initialUrl = "", CancellationToken cancellationToken = default)
    {
        await this.DisposeAsync();
        await Task.Delay(wait ??= PageHelper.DefaultErrorWait, cancellationToken);
        return await this.NewPageAsync(initialUrl, cancellationToken);
    }

    async Task<IPage> RestartPageAsync(IPage page, TimeSpan? wait = null, string initialUrl = "", CancellationToken cancellationToken = default)
    {
        if (page is not null)
        {
            await page.CloseAsync();
        }

        await Task.Delay(wait ??= PageHelper.DefaultErrorWait, cancellationToken);
        return await this.NewPageAsync(initialUrl, cancellationToken);
    }
}
