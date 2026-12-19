namespace MediaManager.Net;

using CsQuery;
using Examples.Common;
using Examples.IO;
using Examples.Linq;
using Examples.Net;
using MediaManager.IO;
using Microsoft.Playwright;
using Microsoft.Practices.EnterpriseLibrary.TransientFaultHandling;
using MonoTorrent;
using Spectre.Console;

internal static class Preferred
{
    private const int WriteCount = 800;

    private static readonly int MaxDegreeOfParallelism = int.Min(12, Environment.ProcessorCount);

    private const string CookieFile = "Metadata.Preferred.Cookies.json";

    internal static async Task<ConcurrentQueue<PreferredSummary>> DownloadSummariesAsync(
        ISettings settings, Func<int, bool>? predicate = null, int initialPageIndex = 1, int? degreeOfParallelism = null, string cacheDirectory = "", Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        log ??= Logger.WriteLine;
        degreeOfParallelism ??= MaxDegreeOfParallelism;
        predicate ??= _ => true;
        ConcurrentDictionary<string, PreferredSummary> allSummaries = await settings.LoadMetadataPreferredMoviesSummariesAsync(cancellationToken);
        ConcurrentQueue<PreferredSummary> downloadedSummaries = [];
        ConcurrentQueue<int> pageIndexes = new(Enumerable.Range(initialPageIndex, int.MaxValue).Where(predicate));
        log($"All summary count: {allSummaries.Count}");

        Lock writeJsonLock = new();
        await Enumerable
            .Range(0, degreeOfParallelism.Value)
            .ParallelForEachAsync(
                async (index, _, token) =>
                {
                    await using PlayWrightWrapper playWrightWrapper = PlayWrightWrapper.Create(cookieFile: Path.Combine(settings.DirectoryLibrary, CookieFile), loadMedia: true);
                    IPage page = await playWrightWrapper.PageAsync();
                    while (pageIndexes.TryDequeue(out int pageIndex))
                    {
                        CQ cq;
                        if (cacheDirectory.IsNullOrWhiteSpace())
                        {
                            string url = $"{settings.UrlPreferredMovies}/browse-movies?page={pageIndex}";
                            log($"Start {url}");
                            string html = await Retry.FixedIntervalAsync(async () => await page.GetStringAsync(url, ".browse-content .row", cancellationToken: token), cancellationToken: token);
                            cq = CQ.CreateDocument(html);
                        }
                        else
                        {
                            cq = CQ.CreateDocumentFromFile(Path.Combine(cacheDirectory, $"Preferred{Video.Delimiter}Summary{Video.Delimiter}{pageIndex}{Video.ImdbCacheExtension}"));
                        }

                        if (cq[".browse-movie-wrap"].IsEmpty())
                        {
                            log($"! Summary page {pageIndex} is unavailable.");
                            break;
                        }

                        PreferredSummary[] summaries = cq
                            .Find(".browse-movie-wrap")
                            .Select(dom =>
                            {
                                CQ cqMovie = dom.Cq();
                                return new PreferredSummary(
                                    Link: cqMovie.Find(".browse-movie-title").Attr("href"),
                                    Title: cqMovie.Find(".browse-movie-title").Text(),
                                    ImdbRating: cqMovie.Find(".rating").Text().Replace(" / 10", string.Empty),
                                    Genres: cqMovie.Find("""h4[class!="rating"]""").Select(genre => genre.TextContent).ToArray(),
                                    Year: int.TryParse(cqMovie.Find(".browse-movie-year").Text(), out int year) ? year : -1,
                                    Image: cqMovie.Find("img.img-responsive").Attr("src"));
                            })
                            .ToArray();

                        summaries
                            .Do(downloadedSummaries.Enqueue)
                            .ForEach(summary => allSummaries[summary.Link.GetUrlPath()] = summary);

                        if (pageIndex % WriteCount == 0)
                        {
                            JsonHelper.SerializeToFile(allSummaries, settings.MetadataPreferredMoviesSummaries, ref writeJsonLock);
                        }

                        log($"End summary page {pageIndex}");
                    }
                },
                degreeOfParallelism.Value,
                cancellationToken);

        log($"Downloaded {downloadedSummaries.Count}");

        log($"All summary count: {allSummaries.Count}");
        await settings.WriteMetadataPreferredMoviesSummariesAsync(allSummaries, cancellationToken);
        return downloadedSummaries;
    }

    internal static async Task DownloadMetadataAsync(ISettings settings, Func<int, bool>? @continue = null, int index = 1, int? degreeOfParallelism = null, bool skipSummaries = false, string cacheDirectory = "", Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        degreeOfParallelism ??= MaxDegreeOfParallelism;
        ConcurrentQueue<PreferredSummary> downloadedSummaries = skipSummaries
            ? new((await settings.LoadMetadataPreferredMoviesSummariesAsync(cancellationToken)).Values)
            : await DownloadSummariesAsync(settings, @continue, index, degreeOfParallelism, cacheDirectory, log, cancellationToken);
        await DownloadMetadataAsync(settings, downloadedSummaries, degreeOfParallelism, cacheDirectory, log, cancellationToken);
    }

    private static async Task DownloadMetadataAsync(ISettings settings, ConcurrentQueue<PreferredSummary>? summaries = null, int? degreeOfParallelism = null, string cacheDirectory = "", Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        degreeOfParallelism ??= MaxDegreeOfParallelism;
        log ??= Logger.WriteLine;

        ConcurrentDictionary<string, PreferredSummary> existingSummaries = await settings.LoadMetadataPreferredMoviesSummariesAsync(cancellationToken);
        summaries ??= new ConcurrentQueue<PreferredSummary>(existingSummaries.Values);
        summaries = new ConcurrentQueue<PreferredSummary>(summaries.OrderBy(summary => summary.Link));
        ConcurrentDictionary<string, List<PreferredMetadata>> details = await settings.LoadMetadataPreferredMoviesAsync(cancellationToken);

        PreferredSummary[] missingSummaries = existingSummaries
            .Values
            .ExceptBy(details.Values.Concat().Select(metadata => metadata.Link), summary => summary.Link)
            .ToArray();

        missingSummaries.ForEach(summaries.Enqueue);

        int summaryIndex = 0;
        int summaryCount = summaries.Count;
        Lock writeJsonLock = new();
        await Enumerable
            .Range(0, degreeOfParallelism.Value)
            .ParallelForEachAsync(
                async (index, _, token) =>
                {
                    await using PlayWrightWrapper playWrightWrapper = PlayWrightWrapper.Create(cookieFile: Path.Combine(settings.DirectoryLibrary, CookieFile), loadMedia: true);
                    IPage page = await playWrightWrapper.PageAsync();
                    while (summaries.TryDequeue(out PreferredSummary? summary))
                    {
                        token.ThrowIfCancellationRequested();
                        //log($"Start {summaryIndex}/{summaryCount}: {summary.Link}");
                        try
                        {
                            CQ cq;
                            if (cacheDirectory.IsNullOrWhiteSpace())
                            {
                                string html = await Retry.FixedIntervalAsync(
                                    async () => await page.GetStringAsync(summary.Link, "#movie-content", cancellationToken: token),
                                    isTransient: exception => exception is not HttpRequestException { StatusCode: HttpStatusCode.NotFound },
                                    cancellationToken: token);
                                cq = CQ.CreateDocument(html);
                            }
                            else
                            {
                                string file = Path.Combine(cacheDirectory, $"Preferred{Video.Delimiter}Movie{Video.Delimiter}{summary.Link.Split("/", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Last()}{Video.ImdbCacheExtension}");
                                if (File.Exists(file))
                                {
                                    cq = CQ.CreateDocumentFromFile(file);
                                }
                                else
                                {
                                    continue;
                                }
                            }

                            string title = cq.Find("head title").TextTrimDecode();
                            if (title.ContainsIgnoreCase("not found") && title.ContainsIgnoreCase("(Error 404)") || cq.Find("h2.heading-center:Contains(') not available.')").Any())
                            {
                                continue;
                            }

                            CQ info = cq.Find("#movie-info");
                            CQ specsCQ = cq.Find("#movie-tech-specs");
                            string[] qualities = specsCQ
                                .Find(".tech-quality")
                                .Select(qualityDom => qualityDom.TextContent.Trim())
                                .ToArray();
                            (string FileSize, string Resolution, string Language, string MpaRating, string Subtitles, string FrameRate, string Runtime, string Seeds)[] specs = specsCQ
                                .Find(".tech-spec-info")
                                .Select(specDom => specDom.Cq())
                                .Select(specCQ => (FileSize: specCQ.Find(".tech-spec-element span[title='File Size']")[0].NextSibling.NodeValue.Trim(),
                                    Resolution: specCQ.Find(".tech-spec-element span[title='Resolution']")[0].NextSibling.NodeValue.Trim(),
                                    Language: specCQ.Find(".tech-spec-element span[title='Language']")[0].NextSibling.NodeValue.Trim(),
                                    MpaRating: specCQ.Find(".tech-spec-element span[title='MPA Rating']")[0].NextSibling.NodeValue.Trim(),
                                    Subtitles: specCQ.Find(".tech-spec-element span[title='Subtitles']").Next("a").Attr("href"),
                                    FrameRate: specCQ.Find(".tech-spec-element span[title='Frame Rate']")[0].NextSibling.NodeValue.Trim(),
                                    Runtime: specCQ.Find(".tech-spec-element span[title='Runtime']")[0].NextSibling.NodeValue.Trim(),
                                    Seeds: specCQ.Find(".tech-spec-element span[title='Seeds']").Next().Text().Trim().IfNullOrWhiteSpace(specCQ.Find(".tech-spec-element span[title='Seeds']")[0].NextSibling.NodeValue.Trim())))
                                .ToArray();
                            Debug.Assert(qualities.Length == specs.Length);
                            PreferredMetadata newDetail = new(
                                Link: summary.Link,
                                Title: summary.Title,
                                ImdbId: info.Find("a.icon[title='IMDb Rating']").Attr("href").Replace("https://www.imdb.com/title/", string.Empty).Trim('/'),
                                ImdbRating: summary.ImdbRating,
                                Genres: summary.Genres,
                                Image: summary.Image,
                                Year: summary.Year,
                                Language: info.Find("h2 a span").Text().Trim().TrimStart('[').TrimEnd(']'),
                                Subtitle: info.Find("p.hidden-sm a.button").Attr("href"),
                                Availabilities: info.Find("p.hidden-sm a[rel='nofollow']").ToDictionary(link => link.TextContent.Trim(), link => link.GetAttribute("href")),
                                Remarks: info.Find("p.hidden-sm > span").Select(remarkDom => remarkDom.TextContent.Trim()).ToArray(),
                                Specs: qualities
                                    .Zip(specs)
                                    .Select(qualitySpec => new PreferredSpec(
                                        Quality: qualitySpec.First,
                                        FileSize: qualitySpec.Second.FileSize,
                                        Resolution: qualitySpec.Second.Resolution,
                                        Language: qualitySpec.Second.Language,
                                        MpaRating: qualitySpec.Second.MpaRating,
                                        Subtitles: qualitySpec.Second.Subtitles,
                                        FrameRate: qualitySpec.Second.FrameRate,
                                        Runtime: qualitySpec.Second.Runtime,
                                        Seeds: qualitySpec.Second.Seeds))
                                    .ToArray());

                            if (newDetail.Availabilities.Count <= 0)
                            {
                                Debugger.Break();
                            }

                            details.AddOrUpdate(
                                newDetail.ImdbId,
                                key => [newDetail],
                                (key, group) =>
                                {
                                    PreferredMetadata? oldDetail = group.SingleOrDefault(detail => detail.Link.GetUrlPath().EqualsIgnoreCase(newDetail.Link.GetUrlPath()));
                                    if (oldDetail is null)
                                    {
                                        group.Add(newDetail);
                                        return group;
                                    }

                                    Dictionary<string, string> mergedAvailabilities = new(oldDetail.Availabilities, StringComparer.OrdinalIgnoreCase);
                                    newDetail.Availabilities.ForEach(newAvailability =>
                                    {
                                        mergedAvailabilities
                                            .Keys
                                            .Where(key => mergedAvailabilities[key].GetUrlPath().EqualsIgnoreCase(newAvailability.Value.GetUrlPath()))
                                            .ToArray()
                                            .ForEach(key => Debug.Assert(mergedAvailabilities.Remove(key)));

                                        mergedAvailabilities[newAvailability.Key] = newAvailability.Value;
                                    });
                                    newDetail.Availabilities.Clear();
                                    mergedAvailabilities.ForEach(mergedAvailability => newDetail.Availabilities.Add(mergedAvailability.Key, mergedAvailability.Value));
                                    group.RemoveAll(detail =>
                                    {
                                        if (detail is null)
                                        {
                                            Debugger.Break();
                                            throw new InvalidOperationException();
                                        }

                                        return detail.Link.GetUrlPath().EqualsIgnoreCase(newDetail.Link.GetUrlPath());
                                    });
                                    group.Add(newDetail);
                                    return group;
                                });
                        }
                        catch (Exception exception) when (exception.IsNotCritical())
                        {
                            log($"{summary.Link} {exception}");
                        }

                        if (Interlocked.Increment(ref summaryIndex) % WriteCount == 0)
                        {
                            log($"{summaryIndex}/{summaryCount}: {summary.Link}");
                            JsonHelper.SerializeToFile(details, settings.MetadataPreferredMovies, ref writeJsonLock);
                        }
                    }
                },
                degreeOfParallelism,
                cancellationToken);

        await settings.WriteMetadataPreferredMoviesAsync(details, cancellationToken);
    }

    internal static void CleanupMetadata(ConcurrentDictionary<string, List<PreferredMetadata>> details)
    {
        details
            .Where(g => g.Value.Count > 1)
            .Do(g => Debug.Assert(g.Value.All(m => m.PreferredAvailabilities.Count <= 1)))
            .Where(g => g
                .Value
                .SelectMany(m => m.PreferredAvailabilities)
                .DistinctBy(v => v.Value, StringComparer.OrdinalIgnoreCase)
                .Count() == 1)
            .Do(g => g.Value.Select(m => $"{m.Link} {m.Title} {string.Join("|", m.PreferredAvailabilities.Select(v => $"{v.Key} {v.Value}"))}").Append("").Prepend($"https://www.imdb.com/title/{g.Key}").ForEach(Logger.WriteLine))
            .ToArray()
            .AsParallel()
            .WithDegreeOfParallelism(MaxDegreeOfParallelism)
            .ForAll(g =>
            {
                using HttpClient httpClient = new HttpClient().AddEdgeHeaders();
                g.Value.AsEnumerable().Reverse().ToArray().ForEach(m =>
                {
                    if (details[g.Key].Count > 1)
                    {
                        HttpResponseMessage response = Retry.FixedInterval(() => httpClient.GetAsync(m.Link, HttpCompletionOption.ResponseHeadersRead).Result);
                        switch (response.StatusCode)
                        {
                            case HttpStatusCode.NotFound:
                                details[g.Key].RemoveAll(mm => mm.Link.GetUrlPath().EqualsOrdinal(m.Link.GetUrlPath()));
                                Logger.WriteLine($"Remove {m.Link}");
                                break;
                            case HttpStatusCode.OK:
                                Logger.WriteLine($"Keep {m.Link}");
                                break;
                        }
                    }
                });
            });

        details
    .Where(g => g.Value.Count > 1)
    .Do(g => Debug.Assert(g.Value.All(m => m.PreferredAvailabilities.Count <= 1)))
    //.Where(g => g
    //    .Value
    //    .SelectMany(m => m.PreferredAvailabilities)
    //    .DistinctBy(v => v.Value, StringComparer.OrdinalIgnoreCase)
    //    .Count() == 1)
    .Do(g => g.Value.Select(m => $"{m.Link} {m.Title} {string.Join("|", m.PreferredAvailabilities.Select(v => $"{v.Key} {v.Value}"))}").Append("").Prepend($"https://www.imdb.com/title/{g.Key}").ForEach(Logger.WriteLine))
    .ToArray()
    .AsParallel()
    .ForAll(g =>
    {
        using HttpClient httpClient = new HttpClient().AddEdgeHeaders();
        g
            .Value
            .ToArray()
            .ForEach(m =>
            {
                if (details[g.Key].Count > 1)
                {
                    HttpResponseMessage response = Retry.FixedInterval(() => httpClient.GetAsync(m.Link, HttpCompletionOption.ResponseHeadersRead).Result);
                    switch (response.StatusCode)
                    {
                        case HttpStatusCode.NotFound:
                            if (g.Value
                                .Where(mm => !mm.Link.GetUrlPath().EqualsOrdinal(m.Link.GetUrlPath()))
                                .Any(mm => m.PreferredAvailabilities.All(a => mm.Availabilities.ContainsValue(a.Value))))
                            {
                                details[g.Key].RemoveAll(mm => mm.Link.GetUrlPath().EqualsOrdinal(m.Link.GetUrlPath()));
                                Logger.WriteLine($"Remove {m.Link}");
                            }
                            else if (m.PreferredAvailabilities
                                     .All(a => Retry.FixedInterval(() => httpClient.GetAsync(a.Value, HttpCompletionOption.ResponseHeadersRead).Result.StatusCode == HttpStatusCode.NotFound)))
                            {
                                details[g.Key].RemoveAll(mm => mm.Link.GetUrlPath().EqualsOrdinal(m.Link.GetUrlPath()));
                                Logger.WriteLine($"Remove {m.Link}");
                            }
                            break;
                        case HttpStatusCode.OK:
                            Logger.WriteLine($"Keep {m.Link}");
                            break;
                    }
                }
            });
    });
    }

    internal static async Task WriteImdbSpecialTitles(ISettings settings, string imdbBasicsPath, CancellationToken cancellationToken = default)
    {
        string[] specialTitles = File.ReadLines(imdbBasicsPath)
            .Skip(1)
            .Select(line => line.Split('\t'))
            .Where(line => !"0".EqualsOrdinal(line.ElementAtOrDefault(4)))
            .Select(line => line[0])
            .ToArray();
        await settings.WriteMetadataAllMoviesSpecialAsync(specialTitles, cancellationToken);
    }

    internal static async Task WritePreferredSpecialTitles(string directory, string jsonPath, Action<string>? log = null)
    {
        log ??= Logger.WriteLine;

        string[] titles = Directory
            .GetFiles(directory)
            .Select(file =>
            {
                string url = CQ.CreateDocumentFromFile(file)?.Find("""a.icon[title="IMDb Rating"]""")?.Attr<string>("href")?.Replace("../../external.html?link=", string.Empty) ?? string.Empty;
                if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
                {
                    try
                    {
                        string imdbId = PathHelper.GetFileName(uri.LocalPath.TrimEnd('/'));
                        if (!imdbId.IsImdbId())
                        {
                            log($"Invalid IMDB Id: {file}, {url}.");
                        }

                        return imdbId;
                    }
                    catch
                    {
                        log($"Invalid IMDB Id: {file}, {url}.");
                        return string.Empty;
                    }
                }

                log($"Invalid IMDB Id: {file}, {url}.");
                return string.Empty;
            })
            .Where(imdbId => imdbId.IsNotNullOrWhiteSpace())
            .ToArray();
        await JsonHelper.SerializeToFileAsync(titles, jsonPath);
    }

    internal static async Task DownloadAllTorrentsAsync(ISettings settings, bool isDryRun = false, Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        log ??= Logger.WriteLine;

        HashSet<string> existingFiles = DirectoryHelper.GetFilesOrdinalIgnoreCase(settings.DirectoryMetadataAllMoviesFile, TorrentHelper.TorrentSearchPattern);

        ConcurrentDictionary<string, List<PreferredMetadata>> preferredMetadata = await settings.LoadMetadataPreferredMoviesAsync(cancellationToken);

        ConcurrentQueue<(PreferredMetadata Metadata, string Link, string File)> metadataToDownload = new(preferredMetadata
            .SelectMany(group => group.Value)
            .SelectMany(metadata => metadata
                .PreferredAvailabilities
                .Select(availability =>
                    (
                        metadata,
                        Link: availability.Value,
                        File: Path.Combine(settings.DirectoryMetadataAllMoviesFile, $"{metadata.ImdbId}{Video.Delimiter}{availability.Value.GetPreferredExtractTopic()}{TorrentHelper.TorrentExtension}")
                    )))
            .Where(task => !existingFiles.Contains(task.File)));
        int count = metadataToDownload.Count;
        log($"Estimation {count} files.");
        await Parallel.ForEachAsync(
            Enumerable.Range(0, MaxDegreeOfParallelism),
            new ParallelOptions() { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = cancellationToken },
            async (taskIndex, token) =>
            {
                using HttpClient httpClient = new HttpClient().AddEdgeHeaders();
                while (metadataToDownload.TryDequeue(out (PreferredMetadata Metadata, string Link, string File) task))
                {
                    try
                    {
                        await Retry.FixedIntervalAsync(
                            async () => await httpClient.GetFileAsync(task.Link, task.File, token),
                            isTransient: exception => exception is not HttpRequestException { StatusCode: HttpStatusCode.NotFound },
                            cancellationToken: token);
                        log($"""
                             Download {task.File}

                             """);
                    }
                    catch (Exception exception) when (exception.IsNotCritical())
                    {
                        log($"""
                             magnet:?xt=urn:btih:{task.Link.GetPreferredExtractTopic()}

                             """);
                    }
                }
            });
    }

    internal static async Task WriteFileMetadataAsync(ISettings settings, bool isDryRun = false, Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        log ??= Logger.WriteLine;

        ConcurrentDictionary<string, List<PreferredFileMetadata>> allFileMetadata = await settings.LoadMetadataPreferredMoviesFilesAsync(cancellationToken);

        HashSet<string> existingFiles = DirectoryHelper.GetFilesOrdinalIgnoreCase(settings.DirectoryMetadataAllMoviesFile, TorrentHelper.TorrentSearchPattern);

        ConcurrentDictionary<string, List<PreferredMetadata>> allMetadata = await settings.LoadMetadataPreferredMoviesAsync(cancellationToken);

        (string Quality, string Link, PreferredMetadata Metadata)[] allVideos = allMetadata
            .SelectMany(group => group.Value)
            .SelectMany(
                preferredMetadata => preferredMetadata.PreferredAvailabilities,
                (preferredMetadata, video) => (Quality: video.Key, Link: video.Value, Metadata: preferredMetadata))
            .ToArray();
        int length = allVideos.Length;
        log(length.ToString());

        ILookup<string, string> existingImdbIds = existingFiles
            .Select(file => PathHelper.GetFileNameWithoutExtension(file).Split(Video.Delimiter))
            .ToLookup(
                fileNameSegments => fileNameSegments.First(),
                fileNameSegments => fileNameSegments.Last());

        allFileMetadata
            .Keys
            .Where(imdbId => !existingImdbIds.Contains(imdbId))
            .ToArray()
            .Do(imdbId => log($"Remove {imdbId}."))
            .ForEach(imdbId => Debug.Assert(allFileMetadata.TryRemove(imdbId, out _)));

        allFileMetadata
            .Keys
            .Where(imdbId => allFileMetadata[imdbId]
                .RemoveAll(metadata => !existingImdbIds[imdbId].ContainsIgnoreCase(metadata.FileLink.GetPreferredExtractTopic())) > 0)
            .ForEach(imdbId => log($"Remove under {imdbId}."));

        await allVideos
            .ParallelForEachAsync(
                async (video, index, token) =>
                {
                    if (index % 100 == 0)
                    {
                        log($"{index * 100 / length}% - {index}/{length}");
                    }

                    string linkExactTopic = video.Link.GetPreferredExtractTopic();
                    string file = Path.Combine(settings.DirectoryMetadataAllMoviesFile, $"{video.Metadata.ImdbId}{Video.Delimiter}{linkExactTopic}{TorrentHelper.TorrentExtension}");
                    if (!existingFiles.Contains(file))
                    {
                        Debugger.Break(); // Missing file.
                        return;
                    }

                    if (allFileMetadata.TryGetValue(video.Metadata.ImdbId, out List<PreferredFileMetadata>? group) && group.Any(metadata => metadata.ExactTopic.EqualsIgnoreCase(linkExactTopic)))
                    {
                        return;
                    }

                    Torrent torrent;
                    try
                    {
                        torrent = await Torrent.LoadAsync(file);
                    }
                    catch (TorrentException exception)
                    {
                        log(file);
                        log(exception.ToString());
                        throw;
                    }

                    string torrentVideoPath = torrent.Files.OrderByDescending(file => file.Length).First().Path;
                    Debug.Assert(torrentVideoPath.HasAnyExtension(Video.VideoExtension, ".mkv"));
                    string torrentVideoName = PathHelper.GetFileNameWithoutExtension(torrentVideoPath);
                    Debug.Assert(torrentVideoName.ContainsIgnoreCase("samples") || !torrentVideoName.ContainsIgnoreCase("sample"));
                    Debug.Assert(!torrentVideoName.ContainsOrdinal("@"));
                    string actualExactTopic = torrent.InfoHashes.V1OrV2.ToHex().ToUpperInvariant();
                    //Debug.Assert(actualExactTopic.EqualsOrdinal(linkExactTopic));
                    ITorrentFile[] torrentVideos = torrent
                        .Files
                        .Where(file => file.Path.IsVideo() && !PathHelper.GetFileNameWithoutExtension(file.Path).ContainsIgnoreCase("sample"))
                        .ToArray();
                    if (torrentVideos.Length != 1)
                    {
                        log($"Videos {torrentVideos.Length}: {string.Join("|", torrentVideos.Select(f => f.Path))}");
                    }
                    else
                    {
                        Debug.Assert(torrentVideoPath.EqualsIgnoreCase(torrentVideos.Select(file => file.Path).Single()));
                    }

                    PreferredFileMetadata fileMetadata = new(
                        video.Metadata.Link, video.Metadata.Title, video.Metadata.ImdbRating, video.Metadata.Genres, video.Metadata.Image, video.Metadata.ImdbId,
                        video.Metadata.Year, video.Metadata.Language,
                        video.Link, actualExactTopic, torrent.Name, torrent.AnnounceUrls.Concat().Where(tracker => tracker.IsNotNullOrWhiteSpace()).ToArray(),
                        torrent.Files.ToDictionary(file => file.Path, file => file.Length), torrentVideoName, torrent.CreationDate, torrent.Size);
                    allFileMetadata.AddOrUpdate(video.Metadata.ImdbId,
                        key => [fileMetadata],
                        (key, group) =>
                        {
                            group.RemoveAll(metadata => metadata.ExactTopic.EqualsIgnoreCase(actualExactTopic));
                            group.Add(fileMetadata);
                            return group;
                        });
                },
                Video.IOMaxDegreeOfParallelism,
                cancellationToken);

        allFileMetadata
            .Where(group => group.Value.IsEmpty())
            .ToArray()
            .ForEach(group => Debug.Assert(allFileMetadata.TryRemove(group)));

        if (!isDryRun)
        {
            await settings.WriteMetadataPreferredMoviesFilesAsync(allFileMetadata, cancellationToken);
        }
    }

    internal static async Task CleanUpMetadataErrorsAsync(ISettings settings, bool isDryRun = false, Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        log ??= Logger.WriteLine;

        using HttpClient httpClient = new HttpClient().AddEdgeHeaders();
        ConcurrentDictionary<string, List<PreferredMetadata>> details = await settings.LoadMetadataPreferredMoviesAsync(cancellationToken);

        details
            .Values
            .SelectMany(group => group)
            .SelectMany(metadata => metadata.PreferredAvailabilities, (metadata, availability) => (Metadata: metadata, Availability: availability))
            .GroupBy(availability => availability.Availability.Value.GetPreferredExtractTopic())
            .Where(groupByExactTopic => groupByExactTopic.Count() > 1)
            .Do(groupByExactTopic => groupByExactTopic
                .Select(a => $"{a.Availability.Key} {a.Metadata.Title.EscapeMarkup()} {a.Metadata.Link} https://www.imdb.com/title/{a.Metadata.ImdbId} {a.Availability.Value}")
                .Append(string.Empty)
                .Prepend(groupByExactTopic.Key)
                .ForEach(log))
            .ToArray()
            .ForEach(groupByExactTopic =>
            {
                PreferredMetadata[] metadataNotFound = groupByExactTopic
                    .Select(a => a.Metadata)
                    .Where(metadata => ReadStatus(metadata.Link, httpClient) == HttpStatusCode.NotFound)
                    .ToArray();
                if (metadataNotFound.IsEmpty())
                {
                    return;
                }

                Debug.Assert(metadataNotFound.Length < groupByExactTopic.Count());
                metadataNotFound.ForEach(metadata =>
                {
                    details[metadata.ImdbId].RemoveAll(item => item.Link.GetUrlPath().EqualsIgnoreCase(metadata.Link.GetUrlPath()));
                    log($"Remove not found: {metadata.Link}");
                    Debug.Assert(details[metadata.ImdbId].Any());
                    // if (details[metadata.ImdbId].IsEmpty())
                    // {
                    //     Debug.Assert(details.Remove(metadata.ImdbId, out _));
                    // }
                });
            });

        if (!isDryRun)
        {
            await settings.WriteMetadataPreferredMoviesAsync(details, cancellationToken);
        }

        details
            .Where(group => group.Value.Count > 1)
            .Do(group => group
                .Value
                .Select(metadata => $"{metadata.Title.EscapeMarkup()} {metadata.Link}")
                .Append(string.Empty)
                .Prepend($"https://www.imdb.com/title/{group.Key}")
                .ForEach(log))
            .ToArray()
            .ForEach(groupByImdbId =>
            {
                PreferredMetadata[] metadataNotFound = groupByImdbId
                    .Value
                    .Where(metadata => ReadStatus(metadata.Link, httpClient) == HttpStatusCode.NotFound)
                    .ToArray();
                Debug.Assert(metadataNotFound.Length < groupByImdbId.Value.Count);
                if (metadataNotFound.IsEmpty())
                {
                    return;
                }
                metadataNotFound.ForEach(metadata =>
                {
                    details[metadata.ImdbId].RemoveAll(item => item.Link.GetUrlPath().EqualsIgnoreCase(metadata.Link.GetUrlPath()));
                    log($"Remove not found: {metadata.Link}");
                    Debug.Assert(details[metadata.ImdbId].Any());
                });
            });

        details
            .Values
            .SelectMany(group => group)
            .GroupBy(metadata => metadata.Link.GetUrlPath())
            .Where(groupByLink => groupByLink.Count() > 1)
            .ForEach(groupByLink => groupByLink
                .Select(metadata => $"{metadata.Title.EscapeMarkup()} https://www.imdb.com/title/{metadata.ImdbId}")
                .Append(string.Empty)
                .Prepend(groupByLink.Key)
                .ForEach(log));

        if (!isDryRun)
        {
            await settings.WriteMetadataPreferredMoviesAsync(details, cancellationToken);
        }
    }

    private static HttpStatusCode ReadStatus(string url, HttpClient httpClient)
    {
        using HttpRequestMessage request = new(HttpMethod.Head, url);
        return Retry.FixedInterval(() => httpClient.Send(request).StatusCode);
    }

    internal static async Task CleanUpFiles(ISettings settings, bool isDryRun = false, Action<string>? log = null, CancellationToken cancellationToken = default)
    {
        log ??= Logger.WriteLine;

        ILookup<string, string> exactTopicToFiles = Directory
            .EnumerateFiles(settings.DirectoryMetadataAllMoviesFile, TorrentHelper.TorrentSearchPattern)
            .ToLookup(file => PathHelper.GetFileNameWithoutExtension(file).Split(Video.Delimiter)[1]);

        ConcurrentDictionary<string, List<PreferredMetadata>> details = await settings.LoadMetadataPreferredMoviesAsync(cancellationToken);
        Dictionary<string, string> exactTopicToImdbIds = details
                .Values
                .SelectMany(group => group)
                .SelectMany(metadata => metadata.PreferredAvailabilities, (metadata, availability) => (Metadata: metadata, Availability: availability))
                .GroupBy(availability => availability.Availability.Value.GetPreferredExtractTopic())
                .ToDictionary(
                    groupByExactTopic => groupByExactTopic.Key,
                    groupByExactTopic => groupByExactTopic.Select(item => item.Metadata.ImdbId).Distinct().Single());

        exactTopicToFiles.ForEach(fileGroup =>
        {
            if (!exactTopicToImdbIds.TryGetValue(fileGroup.Key, out string? imdbId))
            {
                log($"Delete {string.Join("|", fileGroup)}.");
                if (!isDryRun)
                {
                    fileGroup.ForEach(file => FileHelper.MoveToDirectory(file, settings.DirectoryMetadataAllMoviesCacheBackup, true, true));
                }

                return;
            }

            fileGroup.ForEach(file =>
            {
                if (PathHelper.GetFileNameWithoutExtension(file).Split(Video.Delimiter)[0].EqualsIgnoreCase(imdbId))
                {
                    return;
                }

                log($"Rename {file} to {imdbId}{Video.Delimiter}{fileGroup.Key}");
                if (!isDryRun)
                {
                    FileHelper.ReplaceFileNameWithoutExtension(file, $"{imdbId}{Video.Delimiter}{fileGroup.Key}", true);
                }
            });
        });
    }

    internal static string GetPreferredExtractTopic(this string url) =>
        new Uri(url).Segments.Last().Trim().ToUpperInvariant();
}