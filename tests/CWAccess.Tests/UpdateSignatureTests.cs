using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>An online update is installed only when its checksums are signed with the maintainer's key and match.</summary>
    public sealed class UpdateSignatureTests : IDisposable
    {
        private readonly string dir = TestPaths.NewTempDir();
        private readonly RSACryptoServiceProvider key = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };

        public void Dispose()
        {
            key.Dispose();
            Directory.Delete(dir, true);
        }

        private string PublicKey => key.ToXmlString(false);

        private byte[] Sign(byte[] data) => key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        private string Write(string name, string content)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllText(path, content);
            return path;
        }

        private static byte[] Sums(params string[] lines) => Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");

        [Fact]
        public void ASignatureByTheKeyIsValid()
        {
            byte[] sums = Sums(new string('a', 64) + "  a.zip");
            Assert.True(UpdateSignature.SignatureValid(sums, Sign(sums), PublicKey));
        }

        [Fact]
        public void AChangedFileOrAnotherKeyIsNotValid()
        {
            byte[] sums = Sums(new string('a', 64) + "  a.zip");
            byte[] sig = Sign(sums);
            byte[] changed = Sums(new string('b', 64) + "  a.zip");
            Assert.False(UpdateSignature.SignatureValid(changed, sig, PublicKey));
            using (var other = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false })
            {
                Assert.False(UpdateSignature.SignatureValid(sums, sig, other.ToXmlString(false)));
            }
        }

        [Fact]
        public void NothingOrRubbishIsNotValid()
        {
            byte[] sums = Sums(new string('a', 64) + "  a.zip");
            Assert.False(UpdateSignature.SignatureValid(sums, new byte[0], PublicKey));
            Assert.False(UpdateSignature.SignatureValid(sums, new byte[] { 1, 2, 3 }, PublicKey));
            Assert.False(UpdateSignature.SignatureValid(sums, Sign(sums), null));
            Assert.False(UpdateSignature.SignatureValid(sums, Sign(sums), "<RSAKeyValue>nonsense</RSAKeyValue>"));
        }

        [Fact]
        public void AKeyTooSmallIsNotAccepted()
        {
            using (var small = new RSACryptoServiceProvider(1024) { PersistKeyInCsp = false })
            {
                byte[] sums = Sums(new string('a', 64) + "  a.zip");
                byte[] sig = small.SignData(sums, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                Assert.False(UpdateSignature.SignatureValid(sums, sig, small.ToXmlString(false)));
            }
        }

        [Fact]
        public void ChecksumLinesAreReadAsSha256sumWritesThem()
        {
            string a = new string('a', 64), b = new string('B', 64);
            Dictionary<string, string> sums = UpdateSignature.ParseSums(Sums(a + "  ChainsawWarriorAccess-v0.3.9.zip", b + " *CWAccess-Setup-v0.3.9.exe", "not a line", "abc  short.zip"));
            Assert.Equal(2, sums.Count);
            Assert.Equal(a, sums["chainsawwarrioraccess-v0.3.9.zip"]);
            Assert.Equal(b.ToLowerInvariant(), sums["CWAccess-Setup-v0.3.9.exe"]);
        }

        [Fact]
        public void AFileMatchingItsChecksumPassesAndAnyOtherIsRefused()
        {
            string zip = Write("a.zip", "the package");
            var sums = UpdateSignature.ParseSums(Sums(UpdateSignature.Sha256(zip) + "  a.zip"));
            UpdateSignature.CheckFile(sums, "a.zip", zip);
            File.WriteAllText(zip, "the package, changed");
            Assert.Throws<UpdateVerificationException>(() => UpdateSignature.CheckFile(sums, "a.zip", zip));
            Assert.Throws<UpdateVerificationException>(() => UpdateSignature.CheckFile(sums, "setup.exe", zip));
        }

        [Fact]
        public void TheChecksumFilesAreFoundByTheirExactNames()
        {
            var r = new Release
            {
                Assets = new List<ReleaseAsset>
                {
                    new ReleaseAsset { Name = "SHA256SUMS.txt.sig" },
                    new ReleaseAsset { Name = "sha256sums.TXT" },
                    new ReleaseAsset { Name = "x.zip" },
                },
            };
            Assert.Equal("sha256sums.TXT", r.FindNamed(UpdateSignature.SumsName).Name);
            Assert.Equal("SHA256SUMS.txt.sig", r.FindNamed(UpdateSignature.SignatureName).Name);
            Assert.Null(r.FindNamed("other.txt"));
            Assert.Null(new Release { Assets = null }.FindNamed(UpdateSignature.SumsName));
        }

        /// <summary>
        /// The tag of a release is not signed, the names in its checksums are: a release whose signed files carry another
        /// version than its tag (old files put up again as a newer version) is refused, so it is not installed as an update.
        /// </summary>
        [Fact]
        public void AReleaseFileOfAnotherVersionThanItsTagIsRefused()
        {
            UpdateSignature.CheckVersion("ChainsawWarriorAccess-v0.3.10.zip", Versions.Parse("v0.3.10"));
            UpdateSignature.CheckVersion("CWAccess-Setup-v0.3.10.exe", new Version(0, 3, 10, 0));
            Assert.Throws<UpdateVerificationException>(() => UpdateSignature.CheckVersion("ChainsawWarriorAccess-v0.3.9.zip", Versions.Parse("v9.9.9")));
            Assert.Throws<UpdateVerificationException>(() => UpdateSignature.CheckVersion("ChainsawWarriorAccess.zip", Versions.Parse("v0.3.10")));
            Assert.Throws<UpdateVerificationException>(() => UpdateSignature.CheckVersion("ChainsawWarriorAccess-v0.3.10.zip", null));
        }

        /// <summary>
        /// The setup finds the public key built into it, the one in src\CWAccess.Installer\update-key.xml. It holds no
        /// private part (the private key must never be built into the setup) and is big enough to be accepted.
        /// </summary>
        [Fact]
        public void TheSetupHasThePublicKeyOfTheRepositoryBuiltIn()
        {
            string file = Path.Combine(TestPaths.InstallerSource, UpdateSignature.KeyResource);
            string builtIn = UpdateSignature.BuiltInKey();
            Assert.NotNull(builtIn);
            Assert.Equal(File.ReadAllText(file).Trim(), builtIn.Trim());
            Assert.DoesNotMatch("<(D|P|Q|DP|DQ|InverseQ)>", builtIn);
            using (RSA rsa = RSA.Create())
            {
                rsa.FromXmlString(builtIn);
                Assert.True(rsa.KeySize >= UpdateSignature.MinKeyBits);
            }
        }
    }
}
