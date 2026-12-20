using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CWAccess.Installer
{
    /// <summary>
    /// Checks a downloaded release before it is installed. Each release carries SHA256SUMS.txt (the SHA-256 of the zip
    /// and of the setup) and SHA256SUMS.txt.sig, an RSA signature of that file made with the private key that only the
    /// maintainer has (tools\new-signing-key.ps1, tools\package.ps1). The public key is built into the setup, so a file
    /// someone swapped on the way, or put on the releases page without the key, is refused before anything is written.
    /// </summary>
    public static class UpdateSignature
    {
        public const string SumsName = "SHA256SUMS.txt";
        public const string SignatureName = "SHA256SUMS.txt.sig";
        public const string KeyResource = "update-key.xml";

        /// <summary>SHA256SUMS.txt and its signature are small; anything bigger is not one.</summary>
        public const int MaxSmallFile = 64 * 1024;

        /// <summary>Smallest RSA key accepted.</summary>
        public const int MinKeyBits = 2048;

        /// <summary>The public key built into this setup (RSA key XML), or null when it was built without one.</summary>
        public static string BuiltInKey()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(KeyResource))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8))
                {
                    string xml = r.ReadToEnd();
                    return xml.Trim().Length == 0 ? null : xml;
                }
            }
        }

        /// <summary>True when sig is a valid RSA PKCS#1 v1.5 SHA-256 signature of data by publicKeyXml.</summary>
        public static bool SignatureValid(byte[] data, byte[] sig, string publicKeyXml)
        {
            if (data == null || sig == null || sig.Length == 0 || string.IsNullOrEmpty(publicKeyXml)) return false;
            try
            {
                using (RSA rsa = RSA.Create())
                {
                    rsa.FromXmlString(publicKeyXml);
                    if (rsa.KeySize < MinKeyBits) return false;
                    return rsa.VerifyData(data, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// The lines of SHA256SUMS.txt ("hash  name", as sha256sum writes them; a "*" before the name is allowed) as
        /// file name to lower-case hash. Names compare without case, as Windows does. Lines that are not such a pair
        /// are skipped.
        /// </summary>
        public static Dictionary<string, string> ParseSums(byte[] sums)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (sums == null) return result;
            string text = new UTF8Encoding(false).GetString(sums).TrimStart('﻿');
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                int space = line.IndexOf(' ');
                if (space != 64) continue;
                string hash = line.Substring(0, 64).ToLowerInvariant();
                if (!IsHex(hash)) continue;
                string name = line.Substring(space).TrimStart(' ');
                if (name.StartsWith("*")) name = name.Substring(1);
                if (name.Length == 0) continue;
                result[name] = hash;
            }
            return result;
        }

        private static bool IsHex(string s)
        {
            foreach (char c in s)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        /// <summary>SHA-256 of a file, as lower-case hex.</summary>
        public static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream f = File.OpenRead(path))
            {
                var sb = new StringBuilder(64);
                foreach (byte b in sha.ComputeHash(f)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Throws when the file downloaded as assetName is not in the signed sums or does not match them.</summary>
        public static void CheckFile(Dictionary<string, string> sums, string assetName, string path)
        {
            if (sums == null || assetName == null || !sums.TryGetValue(assetName, out string expected) || Sha256(path) != expected)
                throw new UpdateVerificationException(SetupText.F("err_bad_hash", "{0} does not match the signed checksums of the release, so nothing was installed. Download the release from the releases page instead.", assetName));
        }

        /// <summary>
        /// Throws when the version in a release file's name is not the release's own version. The names are in the signed
        /// checksums (ChainsawWarriorAccess-v0.3.10.zip), but the version offered comes from the release's tag, which the
        /// signature does not cover: old signed files put up again under a newer tag would otherwise be installed as an
        /// update, and offered again every time.
        /// </summary>
        public static void CheckVersion(string assetName, Version release)
        {
            Version named = Versions.Parse(assetName);
            if (named == null || release == null || Versions.Normalize(named) != Versions.Normalize(release))
                throw new UpdateVerificationException(SetupText.F("err_wrong_version", "{0} is not version {1}, the version of the release, so nothing was installed. Download the release from the releases page instead.", assetName, release != null ? Versions.Show(release) : "?"));
        }
    }

    /// <summary>A downloaded release that could not be shown to come from the maintainer.</summary>
    public sealed class UpdateVerificationException : Exception
    {
        public UpdateVerificationException(string message) : base(message)
        {
        }
    }
}
