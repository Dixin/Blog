namespace MediaManager.Net;

using Examples.Common;
using Microsoft.Playwright;

public interface IPlayWrightWrapper<TSelf> : IAsyncDisposable, ICreatable<TSelf, string, string, bool, string> where TSelf : IPlayWrightWrapper<TSelf>
{
    ValueTask<IPage> PageAsync();

    Task<IPage> RestartAsync(TimeSpan? wait = null, string initialUrl = "", CancellationToken cancellationToken = default);

    Task<string> GetUrlAsync();
}
