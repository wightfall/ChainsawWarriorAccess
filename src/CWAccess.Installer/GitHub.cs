using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CWAccess.Installer
{
    /// <summary>The mod's GitHub releases: newest version, its notes and its files.</summary>
    public sealed class GitHubClient
    {
        public const string Owner = "wightfall";
        public const string Repo = "ChainsawWarriorAccess";

        public static string ReleasesPage => "https://github.com/" + Owner + "/" + Repo + "/releases";

        static GitHubClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        private static WebClient NewClient()
        {
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "CWAccessSetup/" + Assembly.GetExecutingAssembly().GetName().Version;
            wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            wc.Encoding = Encoding.UTF8;
            return wc;
        }

        /// <summary>How long a request may go without receiving anything before it is given up.</summary>
        public static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Waits for a request of wc, and gives it up (WebException, status Timeout) once nothing has arrived for stall.
        /// WebClient has no timeout of its own for these requests: a connection that stops answering would leave the
        /// setup checking or downloading for ever. A slow download that still moves is never given up.
        /// </summary>
        public static async Task WithStallTimeout(WebClient wc, Task work, TimeSpan stall)
        {
            DateTime last = DateTime.UtcNow;
            wc.DownloadProgressChanged += (s, e) => last = DateTime.UtcNow;
            TimeSpan poll = TimeSpan.FromMilliseconds(Math.Max(10, Math.Min(1000, stall.TotalMilliseconds / 4)));
            while (await Task.WhenAny(work, Task.Delay(poll)).ConfigureAwait(false) != work)
            {
                if (DateTime.UtcNow - last <= stall) continue;
                wc.CancelAsync();
                // The cancelled request ends on its own; its outcome is not wanted any more.
                var ignored = work.ContinueWith(t => t.Exception, TaskContinuationOptions.ExecuteSynchronously);
                throw new WebException("No answer for " + stall.TotalSeconds + " seconds.", WebExceptionStatus.Timeout);
            }
            await work.ConfigureAwait(false);
        }

        /// <summary>Newest published release, or null when nothing is published.</summary>
        public async Task<Release> GetLatestAsync()
        {
            using (WebClient wc = NewClient())
            {
                Task<string> get = wc.DownloadStringTaskAsync("https://api.github.com/repos/" + Owner + "/" + Repo + "/releases?per_page=20");
                await WithStallTimeout(wc, get, StallTimeout).ConfigureAwait(false);
                string json = get.Result;
                return ReleaseJson.Newest(ReleaseJson.ParseReleases(json));
            }
        }

        /// <summary>The files this client has downloaded or is downloading, and its newest request, for StopDownloads.</summary>
        private readonly List<string> files = new List<string>();
        private WebClient request;

        /// <summary>
        /// For a setup closed during a download: gives the request up and deletes what was downloaded so far. The code
        /// that waits for the download, and deletes its files at the end, does not run on once the window is gone.
        /// </summary>
        public void StopDownloads()
        {
            request?.CancelAsync();
            foreach (string path in files) DeleteQuietly(path);
        }

        /// <summary>Downloads a release file to a temporary file and returns its path.</summary>
        public async Task<string> DownloadAsync(ReleaseAsset asset, IProgress<int> progress)
        {
            string path = DownloadPath(asset);
            files.Add(path);
            try
            {
                using (WebClient wc = NewClient())
                {
                    request = wc;
                    wc.Headers[HttpRequestHeader.Accept] = "application/octet-stream";
                    if (progress != null) wc.DownloadProgressChanged += (s, e) => progress.Report(e.ProgressPercentage);
                    await WithStallTimeout(wc, wc.DownloadFileTaskAsync(new Uri(asset.Url), path), StallTimeout).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                // The caller never gets the path of a download that failed or was given up: the half-written file is
                // removed here, or it would stay in the temporary folder.
                DeleteQuietly(path);
                throw;
            }
            return path;
        }

        /// <summary>
        /// Deletes a file that may not be there. A request given up may hold it for a moment while it ends: tried a few
        /// times, then left, as other temporary files are.
        /// </summary>
        private static void DeleteQuietly(string path)
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        /// <summary>Downloads a small release file (the checksums or their signature) into memory.</summary>
        public async Task<byte[]> DownloadSmallAsync(ReleaseAsset asset, int maxBytes)
        {
            if (asset.Size > maxBytes) throw new InvalidDataException(asset.Name + " is too big.");
            using (WebClient wc = NewClient())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/octet-stream";
                Task<byte[]> get = wc.DownloadDataTaskAsync(new Uri(asset.Url));
                await WithStallTimeout(wc, get, StallTimeout).ConfigureAwait(false);
                byte[] data = get.Result;
                if (data.Length > maxBytes) throw new InvalidDataException(asset.Name + " is too big.");
                return data;
            }
        }

        /// <summary>
        /// Where a release file is downloaded: the temporary folder, under a new name ending in the file's own name.
        /// Only the name counts: folders or characters Windows does not allow in it cannot send the file elsewhere.
        /// </summary>
        public static string DownloadPath(ReleaseAsset asset)
        {
            string name = asset?.Name ?? string.Empty;
            name = name.Substring(name.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            if (name.Trim('.', ' ').Length == 0) name = "download";
            return Path.Combine(Path.GetTempPath(), "CWAccess-" + Guid.NewGuid().ToString("N") + "-" + name);
        }
    }

    [DataContract]
    public sealed class ReleaseAsset
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "browser_download_url")] public string Url;
        [DataMember(Name = "size")] public long Size;
    }

    public enum AssetKind
    {
        Package,
        Setup,
    }

    [DataContract]
    public sealed class Release
    {
        [DataMember(Name = "tag_name")] public string Tag;
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "body")] public string Body;
        [DataMember(Name = "draft")] public bool Draft;
        [DataMember(Name = "prerelease")] public bool Prerelease;
        [DataMember(Name = "assets")] public List<ReleaseAsset> Assets = new List<ReleaseAsset>();

        public Version Version => Versions.Parse(Tag);

        /// <summary>The release file with exactly this name (case ignored), or null.</summary>
        public ReleaseAsset FindNamed(string name)
        {
            if (Assets == null) return null;
            foreach (ReleaseAsset a in Assets)
            {
                if (a != null && string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) return a;
            }
            return null;
        }

        /// <summary>The mod zip or the setup exe of this release.</summary>
        public ReleaseAsset Find(AssetKind kind)
        {
            // The JSON reader leaves the list out (null) when a release has no "assets" at all.
            if (Assets == null) return null;
            foreach (ReleaseAsset a in Assets)
            {
                if (a == null || a.Name == null) continue;
                string n = a.Name.ToLowerInvariant();
                if (kind == AssetKind.Package && n.EndsWith(".zip")) return a;
                if (kind == AssetKind.Setup && n.EndsWith(".exe")) return a;
            }
            return null;
        }
    }

    public static class Versions
    {
        /// <summary>"v1.2.3", "1.2", "CWAccess 1.2.0" ... as a Version, null when there is none.</summary>
        public static Version Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match m = Regex.Match(text, @"\d+(\.\d+){0,3}");
            if (!m.Success) return null;
            string s = m.Value.Contains(".") ? m.Value : m.Value + ".0";
            return Version.TryParse(s, out Version v) ? Normalize(v) : null;
        }

        /// <summary>1.2 and 1.2.0.0 compare equal.</summary>
        public static Version Normalize(Version v)
        {
            if (v == null) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
        }

        public static bool IsNewer(Version candidate, Version current)
        {
            if (candidate == null) return false;
            if (current == null) return true;
            return Normalize(candidate) > Normalize(current);
        }

        public static string Show(Version v)
        {
            if (v == null) return SetupText.T("not_installed", "not installed");
            v = Normalize(v);
            return v.Revision > 0 ? v.ToString(4) : v.ToString(3);
        }
    }

    public static class ReleaseJson
    {
        public static List<Release> ParseReleases(string json)
        {
            return Parse<List<Release>>(json) ?? new List<Release>();
        }

        /// <summary>Newest non-draft, non-prerelease release by version number.</summary>
        public static Release Newest(IEnumerable<Release> releases)
        {
            Release best = null;
            foreach (Release r in releases)
            {
                if (r == null || r.Draft || r.Prerelease || r.Version == null) continue;
                if (best == null || r.Version > best.Version) best = r;
            }
            return best;
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            var serializer = new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                try
                {
                    return serializer.ReadObject(ms) as T;
                }
                catch (SerializationException)
                {
                    return null;
                }
            }
        }
    }

    /// <summary>GitHub release notes (Markdown) as plain lines for a list a screen reader reads line by line.</summary>
    public static class ReleaseNotes
    {
        private static readonly Regex Heading = new Regex(@"^\s{0,3}#+\s*");
        private static readonly Regex Link = new Regex(@"!?\[([^\]]*)\]\(([^)]*)\)");
        private static readonly Regex Bullet = new Regex(@"^(\s*)[-*+]\s+");
        private static readonly Regex Rule = new Regex(@"^\s*([-*_]\s*){3,}$");
        private static readonly Regex Html = new Regex(@"<[^>]+>");

        public static List<string> Lines(string markdown)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(markdown)) return result;
            foreach (string raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Trim().Length == 0 || Rule.IsMatch(line)) continue;
                line = Heading.Replace(line, string.Empty);
                line = Link.Replace(line, m => m.Groups[1].Value.Trim().Length > 0 ? m.Groups[1].Value : m.Groups[2].Value);
                line = Html.Replace(line, string.Empty);
                line = line.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty);
                Match b = Bullet.Match(line);
                if (b.Success) line = b.Groups[1].Value + "- " + line.Substring(b.Length);
                if (line.Trim().Length > 0) result.Add(line.Trim());
            }
            return result;
        }
    }
}
