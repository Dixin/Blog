using Examples.Common;
using Examples.IO;
using Examples.Linq;
using Examples.Net;
using Examples.Text;
using MediaManager;
using MediaManager.IO;
using MediaManager.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Spectre.Console;
using Xabe.FFmpeg;
using SearchOption = System.IO.SearchOption;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHttpClient();
builder.Services.AddLogging(loggingBuilder => loggingBuilder.AddConsole());
using IHost host = builder.Build();

IConfigurationBuilder configurationBuilder = new ConfigurationBuilder()
    .AddJsonFile("Settings.json", optional: false, reloadOnChange: true)
#if DEBUG
    .AddJsonFile("Settings.Debug.json", optional: true, reloadOnChange: true)
#endif
    .AddEnvironmentVariables();
IConfigurationRoot configuration = configurationBuilder.Build();
Settings settings = configuration.Get<Settings>() ?? throw new InvalidOperationException();
VideoMovieFileInfo.Settings = settings;
VideoEpisodeFileInfo.Settings = settings;

using CancellationTokenSource cancellationTokenSource = new();
CancellationToken cancellationToken = cancellationTokenSource.Token;
AppDomainData.DataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\Data");
using TextWriterTraceListener textTraceListener = new(Path.Combine(Path.GetTempPath(), "Trace.txt"));
//Trace.Listeners.Add(textTraceListener);
using ConsoleTraceListener consoleTraceListener = new();
Trace.Listeners.Add(consoleTraceListener);
Console.OutputEncoding = Encoding.UTF8; // Or Unicode.
//FFmpeg.SetExecutablesPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.1-full_build\bin"));
Action<string> log = Logger.WriteLine;
Action<string> logMarkup = Logger.MarkupLine;

DirectorySettings[][] mediaDrives = [
    [
        settings.MovieFranchise,
        settings.MovieMainstream1,
        settings.MovieTemp1
    ],
    [
        settings.MovieMainstream2,
        settings.MovieTemp2
    ],
    [
        settings.MovieMainstream3,
        settings.MovieTemp3
    ],
    [
        settings.Movie4KHdr,
        settings.MovieTemp4,
    ],
    [
        settings.Movie3D,
        settings.Movie4KHdrOverflow,
        settings.MovieControversial,
        settings.MovieControversialWithoutSubtitle,
        settings.MovieDisk,
        settings.MovieMusical,

        settings.TV4KHdr,
        settings.TVControversial,
        settings.TVDocumentary,
        settings.TVMainstreamChinese,
        settings.TVMainstreamOverflow,
        settings.TVTutorial,
        settings.TVTemp2
    ],
    [
        settings.TVMainstream,
        settings.TVTemp1
    ]
];

DirectorySettings[][] movieDrives = [
    [
        settings.MovieFranchise,
        settings.MovieMainstream1,
        settings.MovieTemp1
    ],
    [
        settings.MovieMainstream2,
        settings.MovieTemp2
    ],
    [
        settings.MovieMainstream3,
        settings.MovieTemp3
    ],
    [
        settings.Movie4KHdr,
        settings.MovieTemp4,
    ],
    [
        settings.Movie3D,
        settings.Movie4KHdrOverflow,
        settings.MovieControversial,
        settings.MovieControversialWithoutSubtitle,
        settings.MovieDisk,
        settings.MovieMusical
    ]
];

DirectorySettings[][] sdrMovieDrives = [
    [
        settings.MovieFranchise,
        settings.MovieMainstream1,
        settings.MovieTemp1
    ],
    [
        settings.MovieMainstream2,
        settings.MovieTemp2
    ],
    [
        settings.MovieMainstream3,
        settings.MovieTemp3
    ],
    [
        settings.MovieControversial,
        settings.MovieControversialWithoutSubtitle,
        settings.MovieMusical
    ]
];

DirectorySettings[][] tvDrives = [
    [
        settings.TVMainstream,
        settings.TVTemp1
    ],
    [
        settings.TV4KHdr,
        settings.TVControversial,
        settings.TVDocumentary,
        settings.TVMainstreamChinese,
        settings.TVMainstreamOverflow,
        settings.TVTutorial,
        settings.TVTemp2
    ]
];

DirectorySettings[][] metadataDrives = [
    [
        settings.DirectoryMetadataAllMovies,
        settings.DirectoryMetadataAllMoviesBackup,
        settings.DirectoryMetadataAllTV
    ]
];

//Video.PrintDirectoriesWithMultipleVideos(settings.MovieControversial);
//Video.PrintDirectoriesWithMultipleVideos(settings.MovieMainstream1);

//await Video.DownloadImdbMetadataAsync(settings.MovieLibrary1, settings.MovieLibrary1.Level, overwrite: true, useCache: false, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieLibrary2, settings.MovieLibrary2.Level, overwrite: true, useCache: false, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieLibrary3, settings.MovieLibrary3.Level, overwrite: true, useCache: false, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieLibrary4, settings.MovieLibrary4.Level, overwrite: true, useCache: false, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieLibrary5, settings.MovieLibrary5.Level, overwrite: true, useCache: false, useBrowser: true);

//await Video.DownloadImdbMetadataAsync(settings.TVLibrary1, settings.TVLibrary1.Level, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.TVLibrary2, settings.TVLibrary2.Level, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.TVMainstreamOverflow, settings.TVMainstreamOverflow.Level, overwrite: false, useCache: true, useBrowser: true);

//Video.MoveFanArt(settings.MovieLibrary1, settings.MovieLibrary1.Level);
//Video.MoveFanArt(settings.MovieLibrary2, settings.MovieLibrary2.Level);
//Video.MoveFanArt(settings.MovieLibrary3, settings.MovieLibrary3.Level);
//Video.MoveFanArt(settings.MovieLibrary4, settings.MovieLibrary4.Level);
//Video.MoveFanArt(settings.MovieLibrary5, settings.MovieLibrary5.Level);

//Video.MoveFanArt(settings.TVLibrary1, settings.TVLibrary1.Level);
//Video.MoveFanArt(settings.TVLibrary2, settings.TVLibrary2.Level);
//Video.MoveFanArt(settings.TVMainstreamOverflow, settings.TVMainstreamOverflow.Level);

//await Video.DownloadImdbMetadataAsync(
//    [
//        settings.MovieLibrary1,
//        settings.MovieLibrary2,
//        settings.MovieLibrary3,
//        settings.MovieLibrary4,
//        settings.MovieLibrary5,
//        settings.TVLibrary1,
//        settings.TVLibrary2,
//        settings.TVMainstreamOverflow
//    ],
//    movie => movie.Year is "2022" or "2021" or "2020", true, false, true);

//Video.PrintDirectoryTitleMismatch(settings.Movie3D);
//Video.PrintDirectoryTitleMismatch(settings.MovieControversial);
//Video.PrintDirectoryTitleMismatch(settings.MovieMainstream1);

//Video.PrintDirectoryTitleMismatch(settings.TVControversial, level: 1);
//Video.PrintDirectoryTitleMismatch(settings.TVDocumentary, level: 1);
//Video.PrintDirectoryTitleMismatch(settings.TVMainstream, level: 1);

//Video.PrintDirectoryOriginalTitleMismatch(settings.Movie3D);
//Video.PrintDirectoryOriginalTitleMismatch(settings.MovieControversial);
//Video.PrintDirectoryOriginalTitleMismatch(settings.MovieMainstream1);

//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.Movie3D);
//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.MovieControversial);
//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.MovieMainstream1);

//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieLibrary1, settings.MovieLibrary1.Level, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieLibrary2, settings.MovieLibrary2.Level, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieLibrary3, settings.MovieLibrary3.Level, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieLibrary4, settings.MovieLibrary4.Level, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieLibrary5, settings.MovieLibrary5.Level, isDryRun: true);

//Video.RenameDirectoriesWithImdbMetadata(settings, settings.TVLibrary1, settings.TVLibrary1.Level, isTV: true, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.TVLibrary2, settings.TVLibrary2.Level, isTV: true, isDryRun: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.TVMainstreamOverflow, settings.TVMainstreamOverflow.Level, isTV: true, isDryRun: true);

//Video.UpdateXmlRating(settings.MovieLibrary1, settings.MovieLibrary1.Level);
//Video.UpdateXmlRating(settings.MovieLibrary2, settings.MovieLibrary2.Level);
//Video.UpdateXmlRating(settings.MovieLibrary3, settings.MovieLibrary3.Level);
//Video.UpdateXmlRating(settings.MovieLibrary4, settings.MovieLibrary4.Level);
//Video.UpdateXmlRating(settings.MovieLibrary5, settings.MovieLibrary5.Level);

//Video.UpdateXmlRating(settings.TVLibrary1, settings.TVLibrary1.Level);
//Video.UpdateXmlRating(settings.TVLibrary2, settings.TVLibrary2.Level);
//Video.UpdateXmlRating(settings.TVMainstreamOverflow, settings.TVMainstreamOverflow.Level);

//await Video.RenameSubtitlesByLanguageAsync(settings.MovieTemp3, isDryRun: true);

//Video.DeleteFeaturettesMetadata(settings.Movie3D, isDryRun: true);

//Video.PrintDirectoriesWithMultipleVideos(settings.Movie3D);

//Video.PrintSubtitlesWithErrors(settings.DirectoryLibrary);

//Video.PrintMoviesWithoutSubtitle(settings.MovieMainstream1);

//Video.PrintDuplicateImdbId(log,
//   settings.MovieLibrary1,
//   settings.MovieLibrary2,
//   settings.MovieLibrary3,
//   settings.MovieLibrary4,
//   settings.MovieLibrary5);

//Video.PrintVideosWithErrors(settings, settings.DirectoryLibrary);

//await Video.WriteLibraryMovieMetadataAsync(settings, log, cancellationToken,
//    [settings.MovieLibrary1],
//    [settings.MovieLibrary2],
//    [settings.MovieLibrary3],
//    [settings.MovieLibrary4],
//    [settings.MovieControversial, settings.MovieMusical]);

//await Video.WriteExternalVideoMetadataAsync(settings);
//await Video.CompareAndMoveAsync(settings, @"", @"", @"", isDryRun: false);

//Video.MoveAllSubtitles(settings.MovieTemp3, settings.DirectoryMetadataAllMoviesSubtitles);

//await Video.PrintMovieImdbIdErrorsAsync(settings, false, log, cancellationTokenSource.Token,
//    settings.MovieControversial,
//    settings.MovieLibrary1,
//    settings.MovieLibrary2,
//    settings.MovieLibrary3,
//    settings.MovieLibrary4,
//    settings.MovieLibrary5
//);

//await Top.DownloadMetadataAsync(settings.UrlTopMoviesH264English, settings.MetadataTopMoviesX265X, index => index <= 5);
//await Top.DownloadMetadataAsync(settings.UrlTopMoviesX265Foreign, settings.MetadataTopMoviesX265X, index => index <= 5);
//await Top.DownloadMetadataAsync(settings.UrlTopMoviesH264English, settings.MetadataTopMoviesH264X, index => index <= 5);
//await Top.DownloadMetadataAsync(settings.UrlTopMoviesH264Foreign, settings.MetadataTopMoviesH264X, index => index <= 5);

//await Top.DownloadMetadataAsync(settings.UrlTopMoviesX265, settings.MetadataTopMoviesX265, index => index <= 5);
//await Top.DownloadMetadataAsync(settings.UrlTopMoviesH264, settings.MetadataTopMoviesH264, index => index <= 20);
//await Top.DownloadMetadataAsync(settings.UrlTopMoviesH264720P, settings.MetadataTopMoviesH264720P, index => index <= 10);
//await Top.DownloadMetadataAsync(settings.UrlTopTVX265, settings.MetadataTopTVX265, index => index <= 5);

//await Preferred.DownloadMetadataAsync(settings, index => index < 3547, cacheDirectory:@"");
//await Preferred.DownloadAllTorrentsAsync(settings, false);
//await Preferred.WriteFileMetadataAsync(settings, false);
//await Preferred.CleanUpMetadataErrorsAsync(settings);
//await Preferred.CleanUpFiles(settings);

//await Video.PrintMovieVersions(settings, log, cancellationTokenSource.Token,
//    settings.MovieLibrary1,
//    settings.MovieLibrary2,
//    settings.MovieLibrary3,
//    settings.MovieControversial,
//    settings.MovieMusical);

//await Video.PrintLibraryMovieVersions(settings, log, cancellationToken,
//    settings.MovieLibrary1,
//    settings.MovieLibrary2,
//    settings.MovieLibrary3,
//    settings.MovieControversial,
//    settings.MovieMusical);

//await Video.PrintTVVersions(settings, log, cancellationTokenSource.Token,
//    settings.TVControversial,
//    settings.TVDocumentary,
//    settings.TVMainstream,
//    settings.TVMainstreamOverflow);

//await Imdb.DownloadAllMoviesAsync(settings, length => .., null, log, cancellationToken);

//await Imdb.DownloadAllTVsAsync(settings, length => .., null, log, cancellationToken);

//string[] genres = ["family", "animation", "documentary"];
//string[] keywords = ["unsimulated sex", "labia", "vagina", "female full frontal nudity", "female pubic"];
//await Video.PrintTVLinks(
//    settings, [settings.TVMainstream, settings.TVMainstreamOverflow], settings.UrlTopTVX265,
//    imdbMetadata =>
//        !imdbMetadata.AllKeywords.Keys.Intersect(["test"], StringComparer.OrdinalIgnoreCase).Any()
//        && !imdbMetadata.Genres.Intersect(genres, StringComparer.OrdinalIgnoreCase).Any()
//        && (imdbMetadata
//            .Advisories
//                .Where(advisory => advisory.Key.ContainsIgnoreCase("sex") || advisory.Key.ContainsIgnoreCase("nudity"))
//                .SelectMany(advisory => advisory.Value)
//                .Any(advisory => advisory.Key.EqualsIgnoreCase(nameof(ImdbAdvisorySeverity.Severe)))
//    || imdbMetadata.AllKeywords.Keys.Intersect(keywords, StringComparer.OrdinalIgnoreCase).Any()), isDryRun: true);

//await Video.WriteMergedMovieMetadataAsync(settings);
//await Video.MergeMovieMetadataAsync(settings, log, cancellationToken);
//await Video.PrintMovieLinksAsync(
//    settings,
//    (imdbMetadata, keywords) =>
//        imdbMetadata.Advisories is not null && imdbMetadata.Advisories
//        .Where(advisory => advisory.Key.ContainsIgnoreCase("sex") || advisory.Key.ContainsIgnoreCase("nudity"))
//        .SelectMany(advisory => advisory.Value)
//        .Any(advisory => advisory.Key.ContainsIgnoreCase("Severe"))
//        || imdbMetadata.AllKeywords is not null && imdbMetadata.AllKeywords.Keys.Any(keywords.Contains),
//    isDryRun: true,
//    drives: [settings.MovieLibrary1, settings.MovieLibrary2, settings.MovieLibrary3, settings.MovieControversial]);

//Audio.ReplaceTraditionalChinese(settings.AudioMainstream, true);

//Audio.PrintDirectoriesWithErrors(settings.AudioControversial);
//Audio.PrintDirectoriesWithErrors(settings.AudioMainstream);
//Audio.PrintDirectoriesWithErrors(settings.AudioShow);
//Audio.PrintDirectoriesWithErrors(settings.AudioSoundtrack);

//Video.MoveAllSubtitles(settings.MovieTemp4, settings.DirectoryMetadataAllMoviesSubtitles);

//Video.RenameDirectoriesWithMetadata(settings, settings.TVTemp1, 2, isTV: true, isDryRun: false, skipRenamed: true);
//Video.RenameDirectoriesWithAdditionalMetadata(settings, settings.MovieTemp3, 2);
//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.MovieTemp3, isDryRun: false);

//Video.RenameEpisodes(@"", "");

//Video.CreateTVEpisodeMetadata(@"");

//Video.PrintMovieRegionsWithErrors(settings, log, [settings.MovieMainstream1]);

//Video.RenameEpisodesWithTitle(
//    @"",
//    @"",
//    rename: (f, t) =>
//    {
//        string postfix = $"{Video.VersionSeparator}{settings.KeywordContrast}";
//        string name = PathHelper.GetFileNameWithoutExtension(f);
//        Match match = Regex.Match(name, @"\.[2-9]Audio");
//        if (match.Success)
//        {
//            postfix += match.Value;
//        }

//        return name.EndsWithOrdinal(postfix) || name.EndsWithOrdinal($"{postfix}-thumb") || Regex.IsMatch(name, $@"{postfix.Replace(".", @"\.").Replace("-", @"\-")}\.[a-z]{{3}}(&[a-z]{{3}})?(\-[0-9]{{1,2}}|\-[a-z]+)?$")
//            ? PathHelper.ReplaceFileNameWithoutExtension(f, n => n.Replace(postfix, $"{postfix}.{t}"))
//            : f;
//    },
//    isDryRun: false);

//Video.PrintVideosWithErrors(settings, settings.MovieTemp1, searchOption: SearchOption.AllDirectories);
//Video.PrintVideosWithErrors(settings, settings.MovieTemp3, searchOption: SearchOption.AllDirectories);
//Video.PrintVideosWithErrors(settings, settings.TVTemp1, searchOption: SearchOption.AllDirectories);
//Video.PrintVideosWithErrors(settings, settings.TVTemp2, searchOption: SearchOption.AllDirectories);
//Video.CopyMovieMetadata(settings.MovieTemp1, 2, false);
//Video.CopyMovieMetadata(settings.MovieTemp3, 2, false);
//await Video.PrintMovieImdbIdErrorsAsync(settings, true, log, cancellationToken, settings.MovieTemp1);
//await Video.PrintMovieImdbIdErrorsAsync(settings, true, log, cancellationToken, settings.MovieTemp3);
//await Parallel.ForEachAsync<IEnumerable<string>>(
//    [
//        [settings.MovieLibrary1],
//        [settings.MovieLibrary2],
//        [settings.MovieLibrary3],
//        [settings.MovieLibrary4],
//        [
//            settings.MovieLibrary5,
//            settings.TVLibrary2,
//            settings.TVMainstreamOverflow,
//            settings.TVTutorial
//        ],
//        [settings.TVLibrary1]
//    ],
//    cancellationToken,
//    async (drive, token) => await drive.ForEachAsync(
//        async directory => await Video.ConvertToUtf8Async(directory, cancellationToken: token),
//        cancellationToken: token));
//await Video.ConvertToUtf8Async(settings.MovieTemp1, false);
//await Video.ConvertToUtf8Async(settings.MovieTemp3, false);
//await Video.ConvertToUtf8Async(settings.TVTemp1, false);
//await Video.ConvertToUtf8Async(settings.TVTemp2, false);
//Video.MoveMovieSubtitleToParent(settings.MovieTemp1, settings.DirectoryMetadataAllMoviesSubtitles, false);
//Video.MoveMovieSubtitleToParent(settings.MovieTemp3, settings.DirectoryMetadataAllMoviesSubtitles, false);
//Video.FormatSubtitleSuffix(settings.TVTemp1);
//Video.MoveMetadata(settings.MovieTemp1, settings.DirectoryMetadataAllMoviesCache, settings.DirectoryMetadataAllMovies);
//Video.MoveMetadata(settings.MovieTemp3, settings.DirectoryMetadataAllMoviesCache, settings.DirectoryMetadataAllMovies);
//await Video.DownloadImdbMetadataAsync(settings.MovieTemp1, 2, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieTemp2, 2, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.MovieTemp3, 2, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.TVTemp1, 1, overwrite: false, useCache: true, useBrowser: true);
//await Video.DownloadImdbMetadataAsync(settings.TVTemp2, 1, overwrite: false, useCache: true, useBrowser: true);
//FfmpegHelper.MergeAllDubbedMovies(settings.MovieTemp1, isDryRun: true);
//Video.PrintDuplicateImdbId(null, 
//    settings.MovieLibrary1,
//    settings.MovieLibrary2,
//    settings.MovieLibrary3,
//    settings.MovieControversial,
//    settings.MovieMusical);
//Video.BackupMetadata(settings.MovieTemp1);
//Video.BackupMetadata(settings.MovieTemp3);
//await Video.DownloadMissingTitlesFromDoubanAsync(settings, settings.MovieTemp1, skipFormatted: true);
//await Video.DownloadMissingTitlesFromDoubanAsync(settings, settings.MovieTemp3, skipFormatted: true);
//Video.CopyMovieMetadata(settings.MovieTemp1, 2, true);
//Video.CopyMovieMetadata(settings.MovieTemp3, 2, true);
//Video.RenameDirectoriesWithMetadata(settings, settings.MovieTemp1, isDryRun: false, skipRenamed: true);
//Video.RenameDirectoriesWithMetadata(settings, settings.MovieTemp3, isDryRun: false, skipRenamed: true);
//Video.RenameDirectoriesWithMetadata(settings, settings.TVTemp1, 1, isDryRun: false, skipRenamed: true, isTV: true);
//Video.RenameDirectoriesWithMetadata(settings, settings.TVTemp2, 1, isDryRun: false, skipRenamed: true, isTV: true);
//Video.SyncImdbMetadata(
//    [
//        settings.TVLibrary1,
//        settings.TVLibrary2,
//        settings.TVMainstreamOverflow
//    ],
//    log);
//Video.SyncImdbMetadata(
//    [
//        settings.MovieLibrary1,
//        settings.MovieLibrary2,
//        settings.MovieLibrary3,
//        settings.MovieLibrary4,
//        settings.MovieLibrary5
//    ],
//    log);
//Parallel.ForEach<DirectorySettings[]>(
//    [
//        [settings.MovieLibrary1],
//        [settings.MovieLibrary2],
//        [settings.MovieLibrary3],
//        [settings.MovieLibrary4],
//        [
//            settings.MovieLibrary5,
//            settings.TVLibrary2,
//            settings.TVMainstreamOverflow,
//            settings.TVTutorial
//        ],
//        [settings.TVLibrary1]
//    ],
//    drive => drive.ForEach(directory =>
//        Video.RenameDirectoriesWithImdbMetadata(settings, directory.Directory, directory.Level, isDryRun: true)));
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieTemp1);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.MovieTemp3);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.TVTemp1, 1, isDryRun: false, isTV: true);
//Video.RenameDirectoriesWithImdbMetadata(settings, settings.TVTemp2, 1, isDryRun: false, isTV: true);
//Video.MoveFanArt(settings.MovieTemp1);
//Video.RestoreMetadata(settings.MovieTemp1);
//Video.RestoreMetadata(settings.MovieTemp3);
//Video.DeleteSpecialCharacters(settings.TVTemp1);
//Video.DeleteSpecialCharacters(settings.TVTemp2);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieTemp1);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieTemp3);
//Video.PrintDirectoriesWithErrors(settings, settings.TVTemp1, 1, isTV: true);
//Video.PrintDirectoriesWithErrors(settings, settings.TVTemp2, 1, isTV: true);
//Video.RenameDirectoriesWithDigits(settings.MovieTemp1);
//Video.RenameDirectoriesWithDigits(settings.MovieTemp3);
//Video.RenameDirectoriesWithAdditionalMetadata(settings, settings.MovieTemp3);
//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.MovieTemp3);
//Video.RenameDirectoriesWithGraphicMetadata(settings, settings.MovieTemp3);
//Video.MoveDirectoriesByRegions(settings, settings.MovieTemp3, 2, isDryRun: false);
//Video.RenameDirectoriesWithoutAdditionalMetadata(settings.MovieTemp3);
//Parallel.ForEach<DirectorySettings>(
//    [
//        settings.MovieLibrary1,
//        settings.MovieLibrary2,
//        settings.MovieLibrary3,
//        settings.MovieLibrary4,
//        settings.MovieLibrary5
//    ],
//    directory => Video.RenameDirectoriesWithDigits(directory.Directory, directory.Level));
//Video.PrintDirectoriesWithErrors(settings, settings.MovieLibrary1, settings.MovieLibrary1.Level);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieLibrary2, settings.MovieLibrary2.Level);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieLibrary3, settings.MovieLibrary3.Level);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieLibrary4, settings.MovieLibrary4.Level);
//Video.PrintDirectoriesWithErrors(settings, settings.MovieLibrary5, settings.MovieLibrary5.Level);
//Video.PrintDirectoriesWithErrors(settings, settings.TVLibrary1, settings.TVLibrary1.Level, isTV: true);
//Video.PrintDirectoriesWithErrors(settings, settings.TVLibrary2, settings.TVLibrary2.Level, isTV: true);
//Video.PrintDirectoriesWithErrors(settings, settings.TVMainstreamOverflow, settings.TVMainstreamOverflow.Level, isTV: true);
//Video.PrintDirectoriesWithErrors(settings, settings.TVTutorial, settings.TVTutorial.Level, isTV: true);

//Directory.GetFiles(@"", "*", SearchOption.AllDirectories)
//    .ForEach(f => File.Move(f, f
//        .ReplaceIgnoreCase(".简体&英文.", ".chs&eng.")
//        .ReplaceIgnoreCase(".简体.", ".chs.")
//        .ReplaceIgnoreCase(".英文.", ".eng.")
//        .ReplaceIgnoreCase(".CHS&ENG.", ".chs&eng.")
//        .ReplaceIgnoreCase(".CHS.", ".chs.")
//        .ReplaceIgnoreCase(".ENG.", ".eng.")
//        .ReplaceIgnoreCase(".chs.eng.", ".chs&eng.")
//        .ReplaceIgnoreCase(".ChsEngA.", ".chs&eng.")
//        .ReplaceIgnoreCase(".ass", ".chs&eng.ass")
//        .Replace(".srt", ".chs&eng.srt")
//    ));

//Video.CreateTVEpisodeMetadata(@"", f => PathHelper.GetFileNameWithoutExtension(f).Split(".").Last());

//Video.MoveTopTVEpisodes(settings, @"", settings.DirectoryMetadataAllTVSubtitles, isDryRun: false);
//Video.FormatTV(
//    settings,
//    @"",
//    @"",
//    renameForTitle: (f, t) => f.Replace($"{Video.VersionSeparator}{settings.KeywordTopEnglish}", $"{Video.VersionSeparator}{settings.KeywordTopEnglish}.{t}"),
//    isDryRun: false);

//Directory.GetDirectories(@"", "*", SearchOption.TopDirectoryOnly)
//    .SelectMany(Directory.GetFiles)
//    .ForEach(f =>
//    {
//        //string metadata = Directory.GetFiles(d, "*.nfo").Single();
//        //string content = File.ReadAllText(metadata);

//        //string prefix = content switch
//        //{
//        //    _ when content.Contains("一本道") => "1PONDO",
//        //    _ when content.Contains("加勒比") => "CARIBBEAN",
//        //    _ when content.Contains("10musume") => "10musume".ToUpperInvariant(),
//        //    _ when content.Contains("PACOPACO MAMA") => "PACOPACOMAMA",
//        //    _ => ""
//        //};
//        //DirectoryHelper.AddPrefix(d, $"{prefix}-");
//        FileHelper.Move(f, f.ReplaceIgnoreCase("_hd", "")
//            .ReplaceIgnoreCase("-whole", "-cd").ReplaceIgnoreCase("-1080p", ""));
//    });

//await Entry.DownloadMetadataAsync(settings, settings.UrlSharedMovies, 1, 238, Path.Combine(settings.DirectoryLibrary, @"Movie.EntryMetadata.json"));

//await FfmpegHelper.EncodeAllAsync(
//    @"",
//    video => video switch
//    {
//        _ when video.ContainsIgnoreCase(@"\Crop\") => VideoCropMode.AdaptiveCropWithoutLimit,
//        _ when video.ContainsIgnoreCase(@"\NoCrop\") => VideoCropMode.NoCrop,
//        _ => throw new NotSupportedException($"Unsupported video crop mode for file: {video}")
//    },
//    getOutput: f => f.Replace(@"", @"Encoded").Replace(".mkv", ".mp4"),
//    maxDegreeOfParallelism: 2,
//    cancellationToken: cancellationToken);

//Video.PrintMoviesWithoutSubtitle(@"", 2, null, "eng");
//Video.MoveAllSubtitles(@"", @"");

//await Rare.PrintVersionsAsync(settings, log);
//await Rare.DownloadMetadataAsync(settings, settings.UrlRareMovies);

//Drive115.DownloadOfflineTasks(
//    settings.UrlDrive115,
//    (title, link) => title.Contains("A.History.of.Sex.2003")
//        || link.ContainsIgnoreCase("3fef3fb6764a95383c941db41b8a2522ac1cfcd3"),
//    (title, link) => Debugger.Break());
//await Drive115.WriteOfflineTasksAsync(settings.UrlDrive115, settings.MetadataDrive115Media);

//Video.RenameDirectoriesWithFormattedNumber(settings.DirectoryLibrary, SearchOption.AllDirectories, false, null, "Fast & Furious", "速度与激情");

//await TorrentHelper.AddDefaultTrackersAsync(@"", Logger.WriteLine);

//await TorrentHelper.DownloadAllFromCacheAsync(@"ToDownload.txt", @"");
//await TorrentHelper.DownloadAllFromCache2Async(@"ToDownload.txt", @"", "EBF23D9F32EBE73317A927E57C39A5FF23FE4297");
//await TorrentHelper.DownloadAllFromCache3Async(@"ToDownload.txt", @"");
//await TorrentHelper.DownloadAllAsync(@"ToDownload.txt", @"");
//await TorrentHelper.PrintNotDownloadedAsync(@"ToDownload.txt", @"");
//await TorrentHelper.AddDefaultTrackersAsync(@"");

//await Video.WriteNikkatsuMetadataAsync(
//    Path.Combine(settings.DirectoryLibrary, "Movie.Nikkatsu.txt"), 
//    Path.Combine(settings.DirectoryLibrary, "Movie.Nikkatsu.json"));

//Video.FormatVideoFileNames(@"", SearchOption.AllDirectories, isDryRun: true);

//Video.FormatVideoFileNames(@"", SearchOption.AllDirectories, false);

//Video.PrintDirectoriesWithMultipleVideos(@"");

//await FfmpegHelper.EncodeAllAsync(
//    @"", 
//    _ => VideoCropMode.AdaptiveCropWithoutLimit, 
//    "",
//    inputPredicate: input => true,
//    cropTimestampCount: 7, 
//    maxDegreeOfParallelism: 1, 
//    sample: true, 
//    cancellationToken: cancellationTokenSource.Token);

//await FfmpegHelper.ExtractAllAsync(
//    settings,
//    @"Remote",
//    isTV: true,
//    skipParsing: false,
//    outputVideos: [input => PathHelper.ReplaceExtension(input, ".mp4").ReplaceIgnoreCase(@"Remote", @"Local")]);
//await FfmpegHelper.ExtractAllAsync(
//    settings,
//    @"Remote",
//    isTV: false,
//    outputVideos: [input => PathHelper.ReplaceExtension(input, ".mp4").ReplaceIgnoreCase(@"Remote", @"Local")]);

//Video.FormatSubtitleSuffix(@"", 1);

//Media.SimplifyDirectories(@"");

//DirectoryHelper.DeleteEmptySubDirectory(@"");

//int lastPostId = await Cool.DownloadAllPostsAsync(14557981 + 1, 14557981 + 1000, @"\\box-t\F\Files\Chinese.Text.Cool18Raw\Posts", true);
//log(lastPostId.ToString());

//ConcurrentDictionary<string, List<string>> libraryFiles = await Video.WriteLibraryMovieMetadataFilesAsync(settings, log, cancellationToken, [
//    [settings.MovieLibrary1],
//    [settings.MovieLibrary2],
//    [settings.MovieLibrary3],
//    [settings.MovieControversial, settings.MovieMusical]
//]);

//await Skin.DownloadMemberMediaMetadataAsync(settings);
//await Skin.DownloadMemberCelebrityMetadataAsync(settings);

//await Video.MergeMovieMetadataAsync(settings);

//await Video.PrintPopularMoviesAsync(settings, log);

static void MoveSubtitles(string sourceDirectory, string destinationDirectory, bool isDryRun = false, Action<string>? log = null)
{
    log ??= Logger.WriteLine;

    string[] sourceFiles = Directory.GetFiles(sourceDirectory, PathHelper.AllSearchPattern, SearchOption.AllDirectories);
    Dictionary<string, string[]> sourceVideos = sourceFiles
        .Where(file => file.IsVideo())
        .ToLookup(file =>
        {
            Match match = Regex.Match(PathHelper.GetFileNameWithoutExtension(file), @"\.(?<seasonEpisode>S[0-9]{2}E[0-9]{2}(E[0-9]{2})?)\.", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups["seasonEpisode"].Value : string.Empty;
        })
        .ToDictionary(group => group.Key, group => group.ToArray());
    ILookup<string, string> sourceSubtitles = sourceFiles
        .Where(file => file.IsSubtitle())
        .ToLookup(file =>
        {
            Match match = Regex.Match(PathHelper.GetFileNameWithoutExtension(file), @"\.(?<seasonEpisode>S[0-9]{2}E[0-9]{2}(E[0-9]{2})?)\.", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups["seasonEpisode"].Value : string.Empty;
        });
    HashSet<string> destinationFiles = DirectoryHelper.GetFilesOrdinalIgnoreCase(destinationDirectory, PathHelper.AllSearchPattern, SearchOption.AllDirectories);
    Dictionary<string, string[]> destinationVideos = destinationFiles
        .Where(file => file.IsVideo())
        .ToLookup(file =>
        {
            Match match = Regex.Match(PathHelper.GetFileNameWithoutExtension(file), @"\.(?<seasonEpisode>S[0-9]{2}E[0-9]{2}(E[0-9]{2})?)\.", RegexOptions.IgnoreCase);
            string key = match.Success ? match.Groups["seasonEpisode"].Value : string.Empty;
            log(key);
            return key;
        })
        .ToDictionary(group => group.Key, group => group.ToArray());
    sourceSubtitles
        .Where(sourceSubtitles => sourceSubtitles.Key.IsNotNullOrWhiteSpace())
        .ForEach(sourceSubtitles =>
        {
            string seasonEpisode = sourceSubtitles.Key;
            Debug.Assert(sourceVideos.TryGetValue(seasonEpisode, out string[]? sourceVideoGroup));
            string sourceVideo = sourceVideoGroup.Single();
            string sourceVideoName = PathHelper.GetFileNameWithoutExtension(sourceVideo);
            sourceSubtitles.ForEach(sourceSubtitle =>
            {
                string sourceSubtitleName = PathHelper.GetFileNameWithoutExtension(sourceSubtitle);
                Debug.Assert(sourceSubtitleName.StartsWithIgnoreCase(sourceVideoName));
                string sourceSubtitleLanguage = sourceSubtitleName[sourceVideoName.Length..];
                Debug.Assert(destinationVideos.TryGetValue(seasonEpisode, out string[]? destinationVideoGroup));
                string destinationVideo = destinationVideoGroup.Single();
                string destinationSubtitle = PathHelper.AddFilePostfix(destinationVideo, sourceSubtitleLanguage);
                destinationSubtitle = PathHelper.ReplaceExtension(destinationSubtitle, PathHelper.GetExtension(sourceSubtitle));
                if (destinationFiles.Contains(destinationSubtitle))
                {
                    return;
                }

                log(sourceSubtitle);
                if (!isDryRun)
                {
                    File.Move(sourceSubtitle, destinationSubtitle);
                }

                log(destinationSubtitle);
            });
        });
}
