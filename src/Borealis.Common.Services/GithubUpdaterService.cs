using Borealis.Common.Helpers;
using Borealis.Models.Services;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Timer = System.Timers.Timer;

namespace Borealis.Common.Services
{
    public sealed class GithubUpdaterService : IAppUpdaterService
    {
        //in milliseconds
        private readonly int fetchDelayError = 30 * 60 * 1000; //30min
        private readonly int fetchDelayRepeat = 12 * 60 * 60 * 1000; //12hr
        private readonly Timer retryTimer = new Timer();
        private static Architecture ProcessArch => RuntimeInformation.ProcessArchitecture;

        //public
        public AppUpdateStatus Status { get; private set; } = AppUpdateStatus.notchecked;
        public DateTime LastCheckTime { get; private set; } = DateTime.MinValue;
        public Version LastCheckVersion { get; private set; } = new Version(0, 0, 0, 0);
        public string LastCheckChangelog { get; private set; }
        public Uri LastCheckUri { get; private set; }
        public string LastCheckFileName { get; private set; }

        public event EventHandler<AppUpdaterEventArgs> UpdateChecked;

        public GithubUpdaterService()
        {
            retryTimer.Elapsed += RetryTimer_Elapsed;
            //giving the retry delay is not reliable since it will reset if system sleeps/suspends.
            retryTimer.Interval = 5 * 60 * 1000;

            Debug.WriteLine("App Update checking is disabled in DEBUG mode.");
        }

        /// <summary>
        /// Check for updates periodically.
        /// </summary>
        public void Start()
        {
            retryTimer.Start();
        }

        /// <summary>
        /// Stops periodic updates check.
        /// </summary>
        public void Stop()
        {
            if (retryTimer.Enabled)
            {
                retryTimer.Stop();
            }
        }

        private void RetryTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if ((DateTime.Now - LastCheckTime).TotalMilliseconds > (Status != AppUpdateStatus.error ? fetchDelayRepeat : fetchDelayError))
            {
                _ = CheckUpdate(0);
            }
        }

        public async Task<AppUpdateStatus> CheckUpdate(int fetchDelay)
        {
            // msix already has built-in updater.
            if (PackageUtil.IsRunningAsPackaged)
                return AppUpdateStatus.notchecked;

            try
            {
                if (fetchDelay > 0)
                    await Task.Delay(fetchDelay);
                var (SetupUri, SetupFileName, SetupVersion) = await GetLatestRelease(Constants.ApplicationType.IsTestBuild);
                if (SetupVersion == null)
                {
                    // If no releases are on GitHub yet, app is on current version.
                    Status = AppUpdateStatus.uptodate;
                    SetupVersion = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0, 0);
                }
                else
                {
                    int verCompare = GithubUtil.CompareAssemblyVersion(SetupVersion);
                    if (verCompare > 0)
                    {
                        //update available.
                        Status = AppUpdateStatus.available;
                    }
                    else if (verCompare < 0)
                    {
                        //beta / newer local build.
                        Status = AppUpdateStatus.invalid;
                    }
                    else
                    {
                        //up-to-date.
                        Status = AppUpdateStatus.uptodate;
                    }
                }
                LastCheckUri = SetupUri;
                LastCheckVersion = SetupVersion;
                LastCheckFileName = SetupFileName;
            }
            catch (Exception e)
            {
                Debug.WriteLine("Update fetch error:" + e.ToString());
                Status = AppUpdateStatus.error;
            }
            LastCheckTime = DateTime.Now;

            UpdateChecked?.Invoke(this,
                new AppUpdaterEventArgs(Status,
                    LastCheckVersion,
                    LastCheckTime,
                    LastCheckUri,
                    LastCheckFileName));
            return Status;
        }

        public async Task<(Uri Url, string FileName, Version AppVersion)> GetLatestRelease(bool isBeta)
        {
            var userName = "SpoiledUnknown";
            var repositoryName = "Borealis";
            var gitRelease = await GithubUtil.GetLatestRelease(userName, repositoryName);
            if (gitRelease == null)
                return (null, null, null);

            Version version = GithubUtil.GetVersion(gitRelease);
            LastCheckChangelog = gitRelease.Body;

            // Get latest installer file
            var arch = GetArchSetupString(ProcessArch);
            var (fileName, url) = GithubUtil.GetAssetUrl(gitRelease, $"borealis_setup_{arch}");
            if (fileName == null)
                (fileName, url) = GithubUtil.GetAssetUrl(gitRelease, $"lively_setup_{arch}_full");
            if (fileName == null && ProcessArch == Architecture.X64)
                (fileName, url) = GithubUtil.GetAssetUrl(gitRelease, "lively_setup_x86_full");
            if (fileName == null)
                (fileName, url) = GithubUtil.GetAssetUrl(gitRelease, ".exe");

            return (url is null ? null : new Uri(url), fileName, version);
        }

        private static string GetArchSetupString(Architecture arch)
        {
            return arch switch
            {
                Architecture.X86 => "x86",
                Architecture.X64 => "x64",
                Architecture.Arm64 => "arm64",
                _ => throw new NotImplementedException(),
            };
        }
    }
}
