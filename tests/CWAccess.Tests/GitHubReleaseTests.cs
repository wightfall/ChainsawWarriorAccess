using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Reading GitHub's list of releases and comparing versions, without the network: the setup offers the newest real
    /// release, never a draft or a test version, and no answer from GitHub makes it fail.
    /// </summary>
    public class GitHubReleaseTests
    {
        private static string Release(string tag, bool draft = false, bool prerelease = false, string assets = ",\"assets\":[]")
        {
            return "{\"tag_name\":\"" + tag + "\",\"name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":" + (prerelease ? "true" : "false") + ",\"body\":\"\"" + assets + "}";
        }

        [Fact]
        public void TheNewestReleaseIsChosenByVersionNotByOrder()
        {
            string json = "[" + Release("v0.3.9") + "," + Release("v0.3.10") + "," + Release("v0.3.8") + "]";
            Assert.Equal(new Version(0, 3, 10, 0), ReleaseJson.Newest(ReleaseJson.ParseReleases(json)).Version);
        }

        [Fact]
        public void DraftsTestVersionsAndTagsWithoutANumberAreNeverOffered()
        {
            string json = "[" + Release("v0.4.0", draft: true) + "," + Release("v0.3.9", prerelease: true) + "," + Release("latest") + "," + Release("v0.3.8") + "]";
            Assert.Equal(new Version(0, 3, 8, 0), ReleaseJson.Newest(ReleaseJson.ParseReleases(json)).Version);
            Assert.Null(ReleaseJson.Newest(ReleaseJson.ParseReleases("[" + Release("v1.0", draft: true) + "]")));
            Assert.Null(ReleaseJson.Newest(ReleaseJson.ParseReleases("[]")));
        }

        /// <summary>A release without its "assets" list offers nothing to download instead of stopping the setup.</summary>
        [Fact]
        public void AReleaseWithoutAssetsOffersNothingToDownload()
        {
            Release r = ReleaseJson.Newest(ReleaseJson.ParseReleases("[" + Release("v0.3.8", assets: string.Empty) + "]"));
            Assert.Null(r.Find(AssetKind.Package));
            Assert.Null(r.Find(AssetKind.Setup));
        }

        /// <summary>GitHub's real answer has many more fields, nested objects, escaped characters and empty notes.</summary>
        [Fact]
        public void GitHubsFullAnswerIsRead()
        {
            string json = "[{\"url\":\"https://api.github.com/repos/wightfall/ChainsawWarriorAccess/releases/2\",\"id\":2,\"author\":{\"login\":\"wightfall\",\"id\":5}," +
                          "\"tag_name\":\"v0.3.8\",\"target_commitish\":\"main\",\"name\":\"Chainsaw Warrior Access 0.3.8\",\"draft\":false,\"prerelease\":false," +
                          "\"created_at\":\"2026-12-01T10:00:00Z\",\"assets\":[{\"url\":\"x\",\"id\":7,\"name\":\"ChainsawWarriorAccess-v0.3.8.ZIP\",\"label\":null," +
                          "\"uploader\":{\"login\":\"wightfall\"},\"content_type\":\"application/zip\",\"size\":123456,\"download_count\":3," +
                          "\"browser_download_url\":\"https://github.com/wightfall/ChainsawWarriorAccess/releases/download/v0.3.8/ChainsawWarriorAccess-v0.3.8.ZIP\"}," +
                          "{\"name\":\"CWAccess-Setup-v0.3.8.EXE\",\"browser_download_url\":\"https://example.invalid/setup\",\"size\":2}]," +
                          "\"body\":\"## New\\r\\n- Thai \\u0026 English \\u0e44\\u0e17\\u0e22\",\"reactions\":{\"+1\":2}}," +
                          "{\"tag_name\":\"v0.3.7\",\"draft\":false,\"prerelease\":false,\"body\":null,\"assets\":[]}]";
            Release r = ReleaseJson.Newest(ReleaseJson.ParseReleases(json));
            Assert.Equal(new Version(0, 3, 8, 0), r.Version);
            Assert.Equal(123456, r.Find(AssetKind.Package).Size);
            Assert.Equal("https://example.invalid/setup", r.Find(AssetKind.Setup).Url);
            Assert.Equal(new[] { "New", "- Thai & English ไทย" }, ReleaseNotes.Lines(r.Body));
            Assert.Empty(ReleaseNotes.Lines(ReleaseJson.ParseReleases(json)[1].Body));
        }

        /// <summary>An error page, a rate-limit message or a cut-off answer gives no releases ("no release yet"), never a crash.</summary>
        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("[")]
        [InlineData("{}")]
        [InlineData("[1,2]")]
        [InlineData("{\"message\":\"API rate limit exceeded\"}")]
        [InlineData("<html><body>Unicorn!</body></html>")]
        [InlineData("[{\"tag_name\":\"v0.3.8\",\"draft\":\"maybe\"}]")]
        public void AnswersThatAreNoListOfReleasesGiveNone(string json)
        {
            Assert.Empty(ReleaseJson.ParseReleases(json));
        }

        [Theory]
        [InlineData("CWAccess-Setup-v0.3.8.exe", "0.3.8.0")]
        [InlineData("v1.2.3.4.5", "1.2.3.4")]
        [InlineData("v0.3.10", "0.3.10.0")]
        [InlineData("v2", "2.0.0.0")]
        [InlineData("v01.02", "1.2.0.0")]
        public void VersionsAreReadFromTagsAndFileNames(string text, string expected)
        {
            Assert.Equal(new Version(expected), Versions.Parse(text));
        }

        [Fact]
        public void AVersionNumberTooBigIsNoVersion()
        {
            Assert.Null(Versions.Parse("v99999999999"));
        }

        [Fact]
        public void VersionsCompareByNumber()
        {
            Assert.True(Versions.IsNewer(new Version(0, 3, 10), new Version(0, 3, 9)));
            Assert.False(Versions.IsNewer(new Version(0, 3, 8), new Version(0, 3, 8, 0)));
            Assert.False(Versions.IsNewer(new Version(0, 3, 7), new Version(0, 3, 8)));
            Assert.Equal("0.3.8.1", Versions.Show(new Version(0, 3, 8, 1)));
            Assert.Equal("0.3.8", Versions.Show(new Version(0, 3, 8, 0)));
            Assert.Equal("not installed", Versions.Show(null));
        }

        /// <summary>A download keeps only the file's own name, in the temporary folder, whatever GitHub calls it.</summary>
        [Theory]
        [InlineData("ChainsawWarriorAccess-v0.3.8.zip", "-ChainsawWarriorAccess-v0.3.8.zip")]
        [InlineData("..\\..\\evil.exe", "-evil.exe")]
        [InlineData("a/b:c?.zip", "-b_c_.zip")]
        [InlineData("..", "-download")]
        [InlineData(null, "-download")]
        public void ADownloadStaysInTheTemporaryFolder(string name, string ending)
        {
            string path = GitHubClient.DownloadPath(new ReleaseAsset { Name = name });
            Assert.Equal(Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'), Path.GetDirectoryName(Path.GetFullPath(path)));
            Assert.EndsWith(ending, path);
        }

        [Fact]
        public async Task ARequestThatStopsAnsweringIsGivenUp()
        {
            // A server that takes the connection and then never answers, as a stalled network does.
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                using (var wc = new WebClient())
                {
                    Task<string> get = wc.DownloadStringTaskAsync("http://127.0.0.1:" + port + "/");
                    DateTime start = DateTime.UtcNow;
                    WebException e = await Assert.ThrowsAsync<WebException>(() => GitHubClient.WithStallTimeout(wc, get, TimeSpan.FromMilliseconds(300)));
                    Assert.Equal(WebExceptionStatus.Timeout, e.Status);
                    Assert.True(DateTime.UtcNow - start < TimeSpan.FromSeconds(10));
                }
            }
            finally
            {
                server.Stop();
            }
        }

        /// <summary>A download that fails leaves no file behind in the temporary folder (its path never reaches the caller).</summary>
        [Fact]
        public async Task ADownloadThatFailsLeavesNoFileBehind()
        {
            // A port nothing listens on: the request fails after the file was opened.
            var free = new TcpListener(IPAddress.Loopback, 0);
            free.Start();
            int port = ((IPEndPoint)free.LocalEndpoint).Port;
            free.Stop();
            string name = "failed-" + Guid.NewGuid().ToString("N") + ".zip";
            var asset = new ReleaseAsset { Name = name, Url = "http://127.0.0.1:" + port + "/" + name };
            await Assert.ThrowsAnyAsync<Exception>(() => new GitHubClient().DownloadAsync(asset, null));
            Assert.Empty(Directory.GetFiles(Path.GetTempPath(), "CWAccess-*-" + name));
        }

        /// <summary>A download stopped half way (the setup is closed) leaves no file behind either.</summary>
        [Fact]
        public async Task ADownloadThatIsStoppedLeavesNoFileBehind()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                string name = "stopped-" + Guid.NewGuid().ToString("N") + ".zip";
                var github = new GitHubClient();
                Task<string> download = github.DownloadAsync(new ReleaseAsset { Name = name, Url = "http://127.0.0.1:" + port + "/" + name }, null);
                using (TcpClient c = await server.AcceptTcpClientAsync())
                {
                    // Far less than the size it names, and then nothing more: the download is under way.
                    NetworkStream s = c.GetStream();
                    await s.ReadAsync(new byte[4096], 0, 4096);
                    byte[] half = Encoding.ASCII.GetBytes("HTTP/1.0 200 OK\r\nContent-Length: 1000000\r\n\r\nhalf a file");
                    await s.WriteAsync(half, 0, half.Length);
                    Assert.Single(Directory.GetFiles(Path.GetTempPath(), "CWAccess-*-" + name));
                    github.StopDownloads();
                    Assert.Empty(Directory.GetFiles(Path.GetTempPath(), "CWAccess-*-" + name));
                    await Assert.ThrowsAnyAsync<Exception>(() => download);
                }
            }
            finally
            {
                server.Stop();
            }
        }

        [Fact]
        public async Task ARequestThatAnswersIsNotGivenUp()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                Task answer = Task.Run(() =>
                {
                    using (TcpClient c = server.AcceptTcpClient())
                    {
                        NetworkStream s = c.GetStream();
                        var buffer = new byte[4096];
                        s.Read(buffer, 0, buffer.Length);
                        byte[] reply = Encoding.ASCII.GetBytes("HTTP/1.0 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok");
                        s.Write(reply, 0, reply.Length);
                    }
                });
                using (var wc = new WebClient())
                {
                    Task<string> get = wc.DownloadStringTaskAsync("http://127.0.0.1:" + port + "/");
                    await GitHubClient.WithStallTimeout(wc, get, TimeSpan.FromSeconds(10));
                    Assert.Equal("ok", await get);
                }
                await answer;
            }
            finally
            {
                server.Stop();
            }
        }

        /// <summary>A server on this computer that answers the next request with this body.</summary>
        private static Task Answer(TcpListener server, byte[] body)
        {
            return Task.Run(() =>
            {
                using (TcpClient c = server.AcceptTcpClient())
                {
                    NetworkStream s = c.GetStream();
                    var buffer = new byte[4096];
                    s.Read(buffer, 0, buffer.Length);
                    byte[] head = Encoding.ASCII.GetBytes("HTTP/1.0 200 OK\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                    s.Write(head, 0, head.Length);
                    s.Write(body, 0, body.Length);
                }
            });
        }

        /// <summary>The checksums and their signature are downloaded whole, into memory.</summary>
        [Fact]
        public async Task ASmallReleaseFileIsDownloadedWhole()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                byte[] body = Encoding.ASCII.GetBytes(new string('a', 64) + "  ChainsawWarriorAccess-v0.3.9.zip\n");
                Task answer = Answer(server, body);
                var asset = new ReleaseAsset { Name = "SHA256SUMS.txt", Url = "http://127.0.0.1:" + port + "/sums", Size = body.Length };
                Assert.Equal(body, await new GitHubClient().DownloadSmallAsync(asset, 1024));
                await answer;
            }
            finally
            {
                server.Stop();
            }
        }

        /// <summary>A file GitHub lists as bigger than allowed is not downloaded at all.</summary>
        [Fact]
        public async Task AReleaseFileListedAsTooBigIsNotDownloaded()
        {
            var asset = new ReleaseAsset { Name = "SHA256SUMS.txt", Url = "http://127.0.0.1:9/never-asked", Size = 65 };
            await Assert.ThrowsAsync<InvalidDataException>(() => new GitHubClient().DownloadSmallAsync(asset, 64));
        }

        /// <summary>A file that arrives bigger than allowed is refused, whatever size GitHub listed for it.</summary>
        [Fact]
        public async Task AReleaseFileThatArrivesTooBigIsRefused()
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                Task answer = Answer(server, new byte[65]);
                var asset = new ReleaseAsset { Name = "SHA256SUMS.txt.sig", Url = "http://127.0.0.1:" + port + "/sig", Size = 10 };
                await Assert.ThrowsAsync<InvalidDataException>(() => new GitHubClient().DownloadSmallAsync(asset, 64));
                await answer;
            }
            finally
            {
                server.Stop();
            }
        }
    }
}
