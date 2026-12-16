using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AccountCataloger.Core.Serialization;

namespace AccountCataloger.Core.Services
{
    public enum ImageLookupKind
    {
        Default = 0,
        Style = 1,
        Recipe = 2,
    }

    public sealed class UespImageService : IDisposable
    {
        private static readonly HttpClient SharedHttp = CreateClient();
        private static readonly Regex EsoSuffixRegex = new Regex(@"\^[a-zA-Z]+", RegexOptions.Compiled);
        private static readonly Regex EsoColorRegex = new Regex(@"\|c[0-9a-fA-F]{6}|\|r", RegexOptions.Compiled);
        private static readonly Regex MotifNumberPrefixRegex = new Regex(@"^(?:Crafting\s+Motif\s+\d+|Motif)\s*:\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly string[] CraftingPrefixes =
        {
            "Recipe: ", "Blueprint: ", "Diagram: ", "Pattern: ", "Praxis: ",
            "Formula: ", "Design: ", "Sketch: ", "Talisman: ", "Style Page: ",
        };
        private static readonly string[] IgnoredStyleImageTokens =
        {
            "ActiveFrame", "ON-icon-Gold", "Transparent_Logo", "ON-icon-Wrothgar",
            "ON-icon-Dragonhold", "ON-icon-Blackwood", "ON-icon-Sotha", "ON-icon-Thieves",
            "ON-icon-alliance-", "ON-icon-book-Generic", "ON-icon-quest-", "ON-icon-stolen-",
            "ON-icon-Crowns", "ON-icon-DLC", "ON-icon-Chapter", "Wiki_",
        };

        private readonly SemaphoreSlim _throttle = new SemaphoreSlim(2, 2);
        private readonly string _cacheDir;
        private readonly string _indexFilePath;
        private readonly ConcurrentDictionary<string, string> _knownUrls = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, long> _negativeCache = new ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, Task<string?>> _inFlight = new ConcurrentDictionary<string, Task<string?>>(StringComparer.OrdinalIgnoreCase);
        private readonly object _indexWriteLock = new object();
        private int _pendingIndexWrites;
        private bool _disposed;

        private const long NegativeCacheTtlSeconds = 600;

        public UespImageService(string? cacheDirectory = null, IEnumerable<string>? seedJsonPaths = null)
        {
            _cacheDir = string.IsNullOrWhiteSpace(cacheDirectory)
                ? EsoPathDiscovery.ImageCacheDirectory
                : cacheDirectory!;
            _indexFilePath = Path.Combine(_cacheDir, "eso_image_cache.json");

            if (seedJsonPaths != null)
            {
                foreach (string seedPath in seedJsonPaths)
                    LoadSeedFile(seedPath);
            }
            LoadSeedFile(_indexFilePath);
        }

        private static HttpClient CreateClient()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                if (System.Net.ServicePointManager.DefaultConnectionLimit < 16)
                    System.Net.ServicePointManager.DefaultConnectionLimit = 16;
            }
            catch
            {
            }

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/128.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json, image/png, image/jpeg, image/gif;q=0.9, */*;q=0.5");
            return client;
        }

        public static string CleanLookupName(string? rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return string.Empty;

            string s = EsoColorRegex.Replace(rawName!, string.Empty);
            s = EsoSuffixRegex.Replace(s, string.Empty).Trim();

            foreach (string prefix in CraftingPrefixes)
            {
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(prefix.Length).Trim();
                    break;
                }
            }

            return s;
        }

        public static string CleanStyleLookupName(string? rawName)
        {
            string s = CleanLookupName(rawName);
            if (string.IsNullOrEmpty(s))
                return string.Empty;

            s = MotifNumberPrefixRegex.Replace(s, string.Empty).Trim();
            if (!string.IsNullOrEmpty(s) && !s.EndsWith(" Style", StringComparison.OrdinalIgnoreCase))
                s += " Style";
            return s;
        }

        public static string BuildUespWikiUrl(string? rawName, ImageLookupKind kind = ImageLookupKind.Default)
        {
            string clean = kind == ImageLookupKind.Style
                ? CleanStyleLookupName(rawName)
                : CleanLookupName(rawName);

            if (string.IsNullOrEmpty(clean))
                return "https://en.uesp.net/wiki/Online:Online";

            string slug = Uri.EscapeDataString(clean.Replace(' ', '_'))
                .Replace("%3A", ":")
                .Replace("%2F", "/");
            return "https://en.uesp.net/wiki/Online:" + slug;
        }

        public static string? PickBestStyleImageTitle(IEnumerable<string>? fileTitles)
        {
            if (fileTitles == null)
                return null;

            string? bestTitle = null;
            int bestScore = int.MinValue;

            foreach (string rawTitle in fileTitles)
            {
                if (string.IsNullOrWhiteSpace(rawTitle))
                    continue;

                string title = rawTitle.Trim();
                if (title.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                    continue;

                bool ignored = false;
                foreach (string tok in IgnoredStyleImageTokens)
                {
                    if (title.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ignored = true;
                        break;
                    }
                }
                if (ignored)
                    continue;

                int score = 0;
                if (title.IndexOf("ON-crown store-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-concept-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 100;
                else if (title.IndexOf("ON-card-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 80;
                else if (title.IndexOf("ON-item-armor-", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score += 60;
                    if (title.IndexOf("Heavy", StringComparison.OrdinalIgnoreCase) >= 0) score += 10;
                    if (title.IndexOf("Male", StringComparison.OrdinalIgnoreCase) >= 0) score += 5;
                }
                else if (title.IndexOf("ON-item-weapon-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 40;
                else if (title.IndexOf("ON-icon-style", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 15;
                else if (title.IndexOf("ON-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 5;
                else
                    continue;

                if (title.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    score += 10;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTitle = title;
                }
            }

            return bestTitle;
        }

        public static string? PickBestItemImageTitle(IEnumerable<string>? fileTitles, string? cleanName = null)
        {
            if (fileTitles == null)
                return null;

            string[] nameTokens = string.IsNullOrWhiteSpace(cleanName)
                ? Array.Empty<string>()
                : cleanName!
                    .Split(new[] { ' ', ':', '-', ',', '\'' }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(t => t.Length >= 3)
                    .ToArray();

            string? bestTitle = null;
            int bestScore = int.MinValue;

            foreach (string rawTitle in fileTitles)
            {
                if (string.IsNullOrWhiteSpace(rawTitle))
                    continue;

                string title = rawTitle.Trim();
                if (title.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (title.IndexOf("ON-", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (title.IndexOf("ActiveFrame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("Transparent_Logo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-Gold", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-alliance-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-achievement-Blank", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-quest-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-mapicon-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-book-Generic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-Crowns", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-icon-DLC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("Wiki_", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                int score = 0;
                if (title.IndexOf("ON-crown store-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-concept-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf("ON-card-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 100;
                else if (title.IndexOf("ON-mount-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-pet-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-house-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-npc-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-furnishing-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-load-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 95;
                else if (title.IndexOf("ON-item-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-costume-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-place-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 80;
                else if (title.IndexOf("ON-icon-armor-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-weapon-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-jewelry-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-assistant-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-furnishing-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-mount-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-pet-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-house-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         title.IndexOf("ON-icon-collectible-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 65;
                else if (title.IndexOf("ON-icon-achievement-", StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 30;
                else
                    score += 10;

                foreach (string tok in nameTokens)
                {
                    if (title.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 25;
                }

                if (title.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    title.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    score += 10;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTitle = title;
                }
            }

            return bestTitle;
        }

        public static IReadOnlyList<string> BuildCandidateDownloadUrls(string rawUrl)
        {
            string url = NormalizeImageUrl(rawUrl);
            var list = new List<string>(2);
            if (url.IndexOf("images.uesp.net", StringComparison.OrdinalIgnoreCase) >= 0 &&
                url.IndexOf("i0.wp.com", StringComparison.OrdinalIgnoreCase) < 0 &&
                Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                list.Add($"https://i0.wp.com/{uri.Host}{uri.PathAndQuery}");
                list.Add(url);
            }
            else
            {
                list.Add(url);
            }
            return list;
        }

        public static bool IsTransientStatusCode(int statusCode) =>
            statusCode == 403 || statusCode == 408 || statusCode == 429 || statusCode >= 500;

        private void LoadSeedFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var obj = JsonCodec.ParseObject(json);
                foreach (var kv in obj)
                {
                    string? url = kv.Value?.ToString();
                    if (!string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(url))
                        _knownUrls[kv.Key.Trim()] = url!.Trim();
                }
            }
            catch
            {
            }
        }

        public string GetDiskCachePath(string name)
        {
            string key = ComputeHashKey(name);
            return Path.Combine(_cacheDir, key + ".img");
        }

        public string GetHighResDiskCachePath(string name)
        {
            string key = ComputeHashKey(name);
            return Path.Combine(_cacheDir, key + "_hd.img");
        }

        public string? TryGetCachedImagePath(string? name, ImageLookupKind kind = ImageLookupKind.Default)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            if (kind == ImageLookupKind.Style)
            {
                string styleName = CleanStyleLookupName(name);
                if (string.IsNullOrEmpty(styleName)) return null;
                string stylePath = GetDiskCachePath("style:" + styleName);
                return File.Exists(stylePath) && new FileInfo(stylePath).Length > 0 ? stylePath : null;
            }

            string path = GetDiskCachePath(name!);
            if (File.Exists(path) && new FileInfo(path).Length > 0)
                return path;

            string clean = CleanLookupName(name);
            if (!string.IsNullOrEmpty(clean) && !string.Equals(clean, name!.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                string cleanPath = GetDiskCachePath(clean);
                if (File.Exists(cleanPath) && new FileInfo(cleanPath).Length > 0)
                    return cleanPath;
            }

            return null;
        }

        public string? TryGetHighResCachedImagePath(string? name, ImageLookupKind kind = ImageLookupKind.Default)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            if (kind == ImageLookupKind.Style)
            {
                string styleName = CleanStyleLookupName(name);
                if (string.IsNullOrEmpty(styleName)) return null;
                string stylePath = GetHighResDiskCachePath("style:" + styleName);
                return File.Exists(stylePath) && new FileInfo(stylePath).Length > 0 ? stylePath : null;
            }

            string path = GetHighResDiskCachePath(name!);
            if (File.Exists(path) && new FileInfo(path).Length > 0)
                return path;

            string clean = CleanLookupName(name);
            if (!string.IsNullOrEmpty(clean) && !string.Equals(clean, name!.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                string cleanPath = GetHighResDiskCachePath(clean);
                if (File.Exists(cleanPath) && new FileInfo(cleanPath).Length > 0)
                    return cleanPath;
            }

            return null;
        }

        public string? TryGetKnownUrl(string? name, ImageLookupKind kind = ImageLookupKind.Default)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            if (kind == ImageLookupKind.Style)
            {
                string styleName = CleanStyleLookupName(name);
                return !string.IsNullOrEmpty(styleName) && _knownUrls.TryGetValue("style:" + styleName, out string? styleUrl)
                    ? styleUrl
                    : null;
            }

            if (_knownUrls.TryGetValue(name!.Trim(), out string? url))
                return url;

            string clean = CleanLookupName(name);
            return !string.IsNullOrEmpty(clean) && _knownUrls.TryGetValue(clean, out string? cleanUrl) ? cleanUrl : null;
        }

        public async Task<string?> ResolveAndCacheAsync(string name, CancellationToken cancellationToken = default, ImageLookupKind kind = ImageLookupKind.Default)
        {
            if (_disposed || string.IsNullOrWhiteSpace(name))
                return null;

            string clean = kind == ImageLookupKind.Style ? CleanStyleLookupName(name) : CleanLookupName(name);
            if (string.IsNullOrEmpty(clean))
                return null;

            string cacheKey = kind == ImageLookupKind.Style ? "style:" + clean : clean;

            string? cached = TryGetCachedImagePath(name, kind);
            if (cached != null)
                return cached;

            if (IsNegativeCached(cacheKey))
                return null;

            string inFlightKey = $"thumb|{cacheKey}";
            Task<string?> sharedTask = _inFlight.GetOrAdd(inFlightKey, _ => ResolveAndCacheCoreAsync(name, clean, cacheKey, kind));
            return await AwaitWithCancellationAsync(sharedTask, cancellationToken).ConfigureAwait(false);
        }

        private async Task<string?> ResolveAndCacheCoreAsync(string name, string clean, string cacheKey, ImageLookupKind kind)
        {
            string inFlightKey = $"thumb|{cacheKey}";
            try
            {
                await _throttle.WaitAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                _inFlight.TryRemove(inFlightKey, out _);
                return null;
            }

            try
            {
                string? cached = TryGetCachedImagePath(name, kind);
                if (cached != null)
                    return cached;

                string? url = TryGetKnownUrl(name, kind);
                bool transientError = false;

                if (string.IsNullOrEmpty(url))
                {
                    var queryResult = kind == ImageLookupKind.Style
                        ? await QueryStyleUrlAsync(clean, 400, CancellationToken.None).ConfigureAwait(false)
                        : await QueryUespUrlAsync(clean, 400, CancellationToken.None).ConfigureAwait(false);
                    url = queryResult.Url;
                    transientError = queryResult.TransientError;
                    if (!string.IsNullOrEmpty(url))
                    {
                        _knownUrls[cacheKey] = url!;
                        MarkIndexDirtyAndMaybePersist();
                    }
                }

                if (string.IsNullOrEmpty(url))
                {
                    if (!transientError)
                        SetNegativeCache(cacheKey);
                    return null;
                }

                var dlResult = await DownloadImageBytesAsync(url!, CancellationToken.None).ConfigureAwait(false);
                if (dlResult.Bytes == null || dlResult.Bytes.Length < 16)
                {
                    if (!dlResult.TransientError)
                        SetNegativeCache(cacheKey);
                    return null;
                }

                Directory.CreateDirectory(_cacheDir);
                string target = GetDiskCachePath(kind == ImageLookupKind.Style ? cacheKey : name.Trim());
                string temp = $"{target}.{Guid.NewGuid():N}.tmp";
                File.WriteAllBytes(temp, dlResult.Bytes);
                File.Copy(temp, target, overwrite: true);
                try { File.Delete(temp); } catch { }
                return target;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                _inFlight.TryRemove(inFlightKey, out _);
                try
                {
                    if (!_disposed)
                        _throttle.Release();
                }
                catch
                {
                }
            }
        }

        public async Task<string?> ResolveHighResAsync(string name, CancellationToken cancellationToken = default, ImageLookupKind kind = ImageLookupKind.Default)
        {
            if (_disposed || string.IsNullOrWhiteSpace(name))
                return null;

            string clean = kind == ImageLookupKind.Style ? CleanStyleLookupName(name) : CleanLookupName(name);
            if (string.IsNullOrEmpty(clean))
                return null;

            string cacheKey = kind == ImageLookupKind.Style ? "style:" + clean : clean;
            string hdKey = "hd:" + cacheKey;

            string? cached = TryGetHighResCachedImagePath(name, kind);
            if (cached != null)
                return cached;

            if (IsNegativeCached(hdKey))
                return TryGetCachedImagePath(name, kind);

            string? hdResult = await AwaitWithCancellationAsync(
                _inFlight.GetOrAdd(hdKey, _ => ResolveHighResCoreAsync(name, clean, cacheKey, hdKey, kind)),
                cancellationToken).ConfigureAwait(false);

            return hdResult ?? TryGetCachedImagePath(name, kind);
        }

        private async Task<string?> ResolveHighResCoreAsync(string name, string clean, string cacheKey, string hdKey, ImageLookupKind kind)
        {
            try
            {
                await _throttle.WaitAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                _inFlight.TryRemove(hdKey, out _);
                return null;
            }

            try
            {
                string? cached = TryGetHighResCachedImagePath(name, kind);
                if (cached != null)
                    return cached;

                _knownUrls.TryGetValue(hdKey, out string? url);
                bool transientError = false;

                if (string.IsNullOrEmpty(url))
                {
                    string? seedUrl = TryGetKnownUrl(name, kind);
                    if (!string.IsNullOrEmpty(seedUrl) &&
                        seedUrl!.IndexOf("/thumb/", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        url = seedUrl;
                    }
                    else
                    {
                        var queryResult = kind == ImageLookupKind.Style
                            ? await QueryStyleUrlAsync(clean, 1000, CancellationToken.None).ConfigureAwait(false)
                            : await QueryUespUrlAsync(clean, 1000, CancellationToken.None).ConfigureAwait(false);
                        url = queryResult.Url;
                        transientError = queryResult.TransientError;
                        if (!string.IsNullOrEmpty(url))
                        {
                            _knownUrls[hdKey] = url!;
                            MarkIndexDirtyAndMaybePersist();
                        }
                    }
                }

                if (string.IsNullOrEmpty(url))
                {
                    if (!transientError)
                        SetNegativeCache(hdKey);
                    return TryGetCachedImagePath(name, kind);
                }

                var dlResult = await DownloadImageBytesAsync(url!, CancellationToken.None).ConfigureAwait(false);
                if (dlResult.Bytes == null || dlResult.Bytes.Length < 16)
                {
                    if (!dlResult.TransientError)
                        SetNegativeCache(hdKey);
                    return TryGetCachedImagePath(name, kind);
                }

                Directory.CreateDirectory(_cacheDir);
                string target = GetHighResDiskCachePath(kind == ImageLookupKind.Style ? cacheKey : name.Trim());
                string temp = $"{target}.{Guid.NewGuid():N}.tmp";
                File.WriteAllBytes(temp, dlResult.Bytes);
                File.Copy(temp, target, overwrite: true);
                try { File.Delete(temp); } catch { }
                return target;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
            catch
            {
                return TryGetCachedImagePath(name, kind);
            }
            finally
            {
                _inFlight.TryRemove(hdKey, out _);
                try
                {
                    if (!_disposed)
                        _throttle.Release();
                }
                catch
                {
                }
            }
        }

        private bool IsNegativeCached(string key)
        {
            if (!_negativeCache.TryGetValue(key, out long cachedAt))
                return false;

            long ageSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - cachedAt;
            if (ageSeconds >= 0 && ageSeconds < NegativeCacheTtlSeconds)
                return true;

            _negativeCache.TryRemove(key, out _);
            return false;
        }

        private void SetNegativeCache(string key)
        {
            _negativeCache[key] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private static async Task<string?> AwaitWithCancellationAsync(Task<string?> sharedTask, CancellationToken ct)
        {
            if (!ct.CanBeCanceled)
                return await sharedTask.ConfigureAwait(false);

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (ct.Register(() => tcs.TrySetResult(true)))
            {
                var completed = await Task.WhenAny(sharedTask, tcs.Task).ConfigureAwait(false);
                if (completed != sharedTask)
                    return null;
            }
            return await sharedTask.ConfigureAwait(false);
        }

        private void MarkIndexDirtyAndMaybePersist()
        {
            if (Interlocked.Increment(ref _pendingIndexWrites) % 8 == 0)
                PersistIndexBestEffort();
        }

        private static async Task<HttpResponseMessage> SendWithRetryAsync(string url, CancellationToken ct)
        {
            const int maxAttempts = 3;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                HttpResponseMessage? resp = null;
                try
                {
                    resp = await SharedHttp.GetAsync(url, ct).ConfigureAwait(false);
                    int code = (int)resp.StatusCode;
                    if (resp.IsSuccessStatusCode || !IsTransientStatusCode(code) || attempt == maxAttempts - 1)
                    {
                        var result = resp;
                        resp = null;
                        return result;
                    }

                    TimeSpan delay = resp.Headers.RetryAfter?.Delta is TimeSpan retryDelta && retryDelta > TimeSpan.Zero
                        ? TimeSpan.FromMilliseconds(Math.Min(4000, Math.Max(250, retryDelta.TotalMilliseconds)))
                        : TimeSpan.FromMilliseconds(350 * (attempt + 1));

                    resp.Dispose();
                    resp = null;
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    resp?.Dispose();
                    throw;
                }
                catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) && attempt < maxAttempts - 1)
                {
                    resp?.Dispose();
                    await Task.Delay(TimeSpan.FromMilliseconds(350 * (attempt + 1)), ct).ConfigureAwait(false);
                }
                catch
                {
                    resp?.Dispose();
                    throw;
                }
            }

            throw new InvalidOperationException("Unreachable retry loop exit.");
        }

        private static async Task<(string? Url, bool TransientError)> QueryStyleUrlAsync(string styleName, int widthPx, CancellationToken ct)
        {
            string escaped = Uri.EscapeDataString(styleName);
            string urlImages = $"https://en.uesp.net/w/api.php?action=query&titles=Online:{escaped}&redirects=1&prop=images&imlimit=100&format=json";
            bool sawTransient = false;

            try
            {
                using (var resp = await SendWithRetryAsync(urlImages, ct).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        string? pickedFile = PickBestStyleImageTitle(ExtractPageImageTitles(json));
                        if (!string.IsNullOrEmpty(pickedFile))
                        {
                            var info = await QueryFileImageInfoUrlAsync(pickedFile!, widthPx, ct).ConfigureAwait(false);
                            sawTransient = sawTransient || info.TransientError;
                            if (!string.IsNullOrEmpty(info.Url))
                                return (info.Url, false);
                        }
                    }
                    else if (IsTransientStatusCode((int)resp.StatusCode))
                    {
                        sawTransient = true;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { sawTransient = true; }

            ct.ThrowIfCancellationRequested();

            string coreName = styleName.EndsWith(" Style", StringComparison.OrdinalIgnoreCase)
                ? styleName.Substring(0, styleName.Length - 6).Trim()
                : styleName;
            string escapedCardQuery = Uri.EscapeDataString($"ON-card- {coreName}");
            string urlCardSearch = $"https://en.uesp.net/w/api.php?action=query&generator=search&gsrsearch={escapedCardQuery}&gsrnamespace=6&prop=imageinfo&iiprop=url&iiurlwidth={widthPx}&format=json";

            try
            {
                using (var resp = await SendWithRetryAsync(urlCardSearch, ct).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        string? cardUrl = ExtractBestRankedImageInfoUrl(json, preferStyleRanking: true, cleanName: styleName);
                        if (!string.IsNullOrEmpty(cardUrl))
                            return (cardUrl, false);
                    }
                    else if (IsTransientStatusCode((int)resp.StatusCode))
                    {
                        sawTransient = true;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { sawTransient = true; }

            var fallback = await QueryUespUrlAsync(styleName, widthPx, ct).ConfigureAwait(false);
            return (fallback.Url, sawTransient || fallback.TransientError);
        }

        private static async Task<(string? Url, bool TransientError)> QueryFileImageInfoUrlAsync(string fileTitle, int widthPx, CancellationToken ct)
        {
            string escapedFile = Uri.EscapeDataString(fileTitle);
            string url = $"https://en.uesp.net/w/api.php?action=query&titles={escapedFile}&prop=imageinfo&iiprop=url&iiurlwidth={widthPx}&format=json";
            try
            {
                using (var resp = await SendWithRetryAsync(url, ct).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        return (ExtractUespImageInfoUrl(json), false);
                    }
                    return (null, IsTransientStatusCode((int)resp.StatusCode));
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                return (null, true);
            }
        }

        private static List<string> ExtractPageImageTitles(string json)
        {
            var result = new List<string>();
            var root = JsonCodec.ParseObject(json);
            if (!(root.TryGetValue("query", out var qObj) && qObj is Dictionary<string, object?> query)) return result;
            if (!(query.TryGetValue("pages", out var pObj) && pObj is Dictionary<string, object?> pages)) return result;

            foreach (var pageObj in pages.Values)
            {
                if (!(pageObj is Dictionary<string, object?> page)) continue;
                if (page.TryGetValue("images", out var imgsObj) && imgsObj is System.Collections.IEnumerable seq)
                {
                    foreach (var img in seq)
                    {
                        if (img is Dictionary<string, object?> dict && dict.TryGetValue("title", out var t) && t != null)
                        {
                            string s = t.ToString() ?? string.Empty;
                            if (!string.IsNullOrWhiteSpace(s))
                                result.Add(s);
                        }
                    }
                }
            }
            return result;
        }

        private static string? ExtractBestRankedImageInfoUrl(string json, bool preferStyleRanking, string? cleanName)
        {
            var root = JsonCodec.ParseObject(json);
            if (!(root.TryGetValue("query", out var qObj) && qObj is Dictionary<string, object?> query)) return null;
            if (!(query.TryGetValue("pages", out var pObj) && pObj is Dictionary<string, object?> pages)) return null;

            var byTitle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pageObj in pages.Values)
            {
                if (!(pageObj is Dictionary<string, object?> page)) continue;
                string? title = page.TryGetValue("title", out var titleObj) ? titleObj?.ToString() : null;
                if (string.IsNullOrWhiteSpace(title)) continue;
                if (page.TryGetValue("imageinfo", out var infoObj) && infoObj is System.Collections.IEnumerable seq)
                {
                    foreach (var item in seq)
                    {
                        if (!(item is Dictionary<string, object?> dict)) continue;
                        string? url = (dict.TryGetValue("thumburl", out var t) && t != null)
                            ? t.ToString()
                            : (dict.TryGetValue("url", out var u) && u != null ? u.ToString() : null);
                        if (!string.IsNullOrWhiteSpace(url))
                        {
                            byTitle[title!] = url!;
                            break;
                        }
                    }
                }
            }

            string? picked = preferStyleRanking
                ? PickBestStyleImageTitle(byTitle.Keys)
                : PickBestItemImageTitle(byTitle.Keys, cleanName);
            return picked != null && byTitle.TryGetValue(picked, out string? pickedUrl) ? pickedUrl : null;
        }

        private static readonly string[] EquipmentSlotSuffixes =
        {
            "Battle Axe", "War Axe", "Greatsword", "Pauldrons", "Epaulets", "Arm Cops",
            "Gauntlets", "Bracers", "Sabatons", "Greaves", "Breeches", "Cuirass",
            "Girdle", "Jerkin", "Guards", "Helmet", "Gloves", "Boots", "Shoes",
            "Shield", "Dagger", "Sword", "Staff", "Mace", "Maul", "Sash", "Belt",
            "Jack", "Robe", "Helm", "Hat", "Axe", "Bow"
        };

        private static async Task<(string? Url, bool TransientError)> ResolvePageQueryAsync(string apiUrl, string cleanName, int widthPx, CancellationToken ct)
        {
            bool sawTransient = false;
            try
            {
                using (var resp = await SendWithRetryAsync(apiUrl, ct).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        string? thumb = ExtractUespThumbnailUrl(json);
                        if (!string.IsNullOrEmpty(thumb))
                            return (thumb, false);

                        string? bestTitle = PickBestItemImageTitle(ExtractPageImageTitles(json), cleanName);
                        if (!string.IsNullOrEmpty(bestTitle))
                        {
                            var info = await QueryFileImageInfoUrlAsync(bestTitle!, widthPx, ct).ConfigureAwait(false);
                            sawTransient = sawTransient || info.TransientError;
                            if (!string.IsNullOrEmpty(info.Url))
                                return (info.Url, false);
                        }
                    }
                    else if (IsTransientStatusCode((int)resp.StatusCode))
                    {
                        sawTransient = true;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { sawTransient = true; }

            return (null, sawTransient);
        }

        private static async Task<(string? Url, bool TransientError)> QueryUespUrlAsync(string cleanName, int widthPx, CancellationToken ct)
        {
            string escaped = Uri.EscapeDataString(cleanName);
            bool sawTransient = false;

            string exactUrl = $"https://en.uesp.net/w/api.php?action=query&titles=Online:{escaped}&redirects=1&prop=pageimages|images&pithumbsize={widthPx}&imlimit=30&format=json";
            var exact = await ResolvePageQueryAsync(exactUrl, cleanName, widthPx, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(exact.Url))
                return (exact.Url, false);
            sawTransient |= exact.TransientError;

            ct.ThrowIfCancellationRequested();

            string prefixUrl = $"https://en.uesp.net/w/api.php?action=query&generator=prefixsearch&gpssearch=Online:{escaped}&gpslimit=4&redirects=1&prop=pageimages|images&pithumbsize={widthPx}&imlimit=20&format=json";
            var prefix = await ResolvePageQueryAsync(prefixUrl, cleanName, widthPx, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(prefix.Url))
                return (prefix.Url, false);
            sawTransient |= prefix.TransientError;

            ct.ThrowIfCancellationRequested();

            string searchUrl = $"https://en.uesp.net/w/api.php?action=query&generator=search&gsrsearch=ON%20{escaped}&gsrnamespace=6&gsrlimit=12&prop=imageinfo&iiprop=url&iiurlwidth={widthPx}&format=json";
            try
            {
                using (var resp = await SendWithRetryAsync(searchUrl, ct).ConfigureAwait(false))
                {
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        string? ranked = ExtractBestRankedImageInfoUrl(json, preferStyleRanking: false, cleanName: cleanName);
                        string? extracted = !string.IsNullOrEmpty(ranked) ? ranked : ExtractUespImageInfoUrl(json);
                        if (!string.IsNullOrEmpty(extracted))
                            return (extracted, false);
                    }
                    else if (IsTransientStatusCode((int)resp.StatusCode))
                    {
                        sawTransient = true;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { sawTransient = true; }

            foreach (string suffix in EquipmentSlotSuffixes)
            {
                if (cleanName.Length > suffix.Length + 2 &&
                    cleanName.EndsWith(" " + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    string styleBase = cleanName.Substring(0, cleanName.Length - suffix.Length - 1).Trim();
                    if (!string.IsNullOrWhiteSpace(styleBase))
                    {
                        ct.ThrowIfCancellationRequested();
                        var slotStyle = await QueryStyleUrlAsync(styleBase + " Style", widthPx, ct).ConfigureAwait(false);
                        sawTransient |= slotStyle.TransientError;
                        if (!string.IsNullOrEmpty(slotStyle.Url))
                            return (slotStyle.Url, false);
                    }
                    break;
                }
            }

            return (null, sawTransient);
        }

        private static string? ExtractUespThumbnailUrl(string json)
        {
            var root = JsonCodec.ParseObject(json);
            if (!(root.TryGetValue("query", out var qObj) && qObj is Dictionary<string, object?> query)) return null;
            if (!(query.TryGetValue("pages", out var pObj) && pObj is Dictionary<string, object?> pages)) return null;

            foreach (var pageObj in pages.Values)
            {
                if (!(pageObj is Dictionary<string, object?> page)) continue;
                if (page.TryGetValue("thumbnail", out var tObj) && tObj is Dictionary<string, object?> thumb &&
                    thumb.TryGetValue("source", out var srcObj) && srcObj != null)
                {
                    return srcObj.ToString();
                }
            }
            return null;
        }

        private static string? ExtractUespImageInfoUrl(string json)
        {
            var root = JsonCodec.ParseObject(json);
            if (!(root.TryGetValue("query", out var qObj) && qObj is Dictionary<string, object?> query)) return null;
            if (!(query.TryGetValue("pages", out var pObj) && pObj is Dictionary<string, object?> pages)) return null;

            foreach (var pageObj in pages.Values)
            {
                if (!(pageObj is Dictionary<string, object?> page)) continue;
                if (page.TryGetValue("imageinfo", out var infoObj) && infoObj is System.Collections.IEnumerable seq)
                {
                    foreach (var item in seq)
                    {
                        if (!(item is Dictionary<string, object?> dict)) continue;
                        if (dict.TryGetValue("thumburl", out var t) && t != null) return t.ToString();
                        if (dict.TryGetValue("url", out var u) && u != null) return u.ToString();
                    }
                }
            }
            return null;
        }

        private static async Task<(byte[]? Bytes, bool TransientError)> DownloadImageBytesAsync(string rawUrl, CancellationToken ct)
        {
            bool transient = false;
            foreach (string candidateUrl in BuildCandidateDownloadUrls(rawUrl))
            {
                ct.ThrowIfCancellationRequested();
                var attempt = await TryFetchBytesAsync(candidateUrl, ct).ConfigureAwait(false);
                if (attempt.Bytes != null && LooksLikeImage(attempt.Bytes))
                    return (attempt.Bytes, false);
                transient |= attempt.TransientError;
            }

            return (null, transient);
        }

        private static string NormalizeImageUrl(string url)
        {
            if (url.IndexOf("/wiki/File:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int idx = url.IndexOf("File:", StringComparison.OrdinalIgnoreCase);
                string filePart = url.Substring(idx);
                return "https://en.uesp.net/wiki/Special:FilePath/" + Uri.EscapeDataString(filePart.Substring(5));
            }
            return url;
        }

        private static async Task<(byte[]? Bytes, bool TransientError)> TryFetchBytesAsync(string url, CancellationToken ct)
        {
            try
            {
                using (var resp = await SendWithRetryAsync(url, ct).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        return (null, IsTransientStatusCode((int)resp.StatusCode));

                    return (await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false), false);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                return (null, true);
            }
        }

        public static bool LooksLikeImage(byte[]? bytes)
        {
            if (bytes == null || bytes.Length < 4) return false;
            return (bytes[0] == 0xFF && bytes[1] == 0xD8) ||
                   (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) ||
                   (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46);
        }

        private void PersistIndexBestEffort()
        {
            lock (_indexWriteLock)
            {
                try
                {
                    Directory.CreateDirectory(_cacheDir);
                    var snapshot = _knownUrls.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                    string json = JsonCodec.Serialize(snapshot, indented: false);
                    string temp = _indexFilePath + ".tmp";
                    File.WriteAllText(temp, json, Encoding.UTF8);
                    File.Copy(temp, _indexFilePath, overwrite: true);
                    try { File.Delete(temp); } catch { }
                    Interlocked.Exchange(ref _pendingIndexWrites, 0);
                }
                catch
                {
                }
            }
        }

        private static string ComputeHashKey(string name)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(name.Trim().ToLowerInvariant()));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString().Substring(0, 32);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Interlocked.Exchange(ref _pendingIndexWrites, 0) > 0)
                PersistIndexBestEffort();
            _throttle.Dispose();
        }
    }
}
