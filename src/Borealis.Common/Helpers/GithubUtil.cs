using Octokit;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Borealis.Common.Helpers
{
    public static class GithubUtil
    {
        /// <summary>
        /// Get latest release from github after given delay.
        /// </summary>
        public static async Task<Release> GetLatestRelease(string userName, string repositoryName)
        {
            var client = new GitHubClient(new ProductHeaderValue(repositoryName));
            var releases = await client.Repository.Release.GetAll(userName, repositoryName);
            return releases.FirstOrDefault();
        }

        public static (string fileName, string url) GetAssetUrl(Release release, string assetName)
        {
            if (release?.Assets == null)
                return (null, null);

            var asset = release.Assets.FirstOrDefault(x => Contains(x.Name, assetName, StringComparison.OrdinalIgnoreCase));
            return (asset?.Name, asset?.BrowserDownloadUrl);
        }

        public static Version GetVersion(Release release)
        {
            if (release == null)
                return null;

            var raw = !string.IsNullOrWhiteSpace(release.TagName) ? release.TagName : release.Name;
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            var cleaned = Regex.Replace(raw.Trim(), "[A-Za-z ]", "");
            return Version.TryParse(cleaned, out var version) ? version : null;
        }

        public static int CompareAssemblyVersion(Version version)
        {
            var appVersion = System.Reflection.Assembly.GetEntryAssembly().GetName().Version;
            var remoteSemVer = new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
            var localSemVer = new Version(appVersion.Major, appVersion.Minor, Math.Max(appVersion.Build, 0));
            return remoteSemVer.CompareTo(localSemVer);
        }

        /// <summary>
        /// String Contains method with StringComparison property.
        /// </summary>
        private static bool Contains(String str, String substring,
                                    StringComparison comp)
        {
            if (substring == null)
                throw new ArgumentNullException("substring",
                                             "substring cannot be null.");
            else if (!Enum.IsDefined(typeof(StringComparison), comp))
                throw new ArgumentException("comp is not a member of StringComparison",
                                         "comp");

            return str.IndexOf(substring, comp) >= 0;
        }
    }
}
