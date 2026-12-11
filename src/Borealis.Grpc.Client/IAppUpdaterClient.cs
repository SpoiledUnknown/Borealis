using Borealis.Models.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Borealis.Grpc.Client
{
    public interface IAppUpdaterClient : IDisposable
    {
        string LastCheckChangelog { get; }
        DateTime LastCheckTime { get; }
        Uri LastCheckUri { get; }
        string LastCheckFileName { get; }
        Version LastCheckVersion { get; }
        AppUpdateStatus Status { get; }

        event EventHandler<AppUpdaterEventArgs> UpdateChecked;

        Task CheckUpdate();
        Task<(Uri Url, string FileName, Version AppVersion)> GetLatestRelease(bool isBeta);
        Task StartUpdate();
        Task SwitchReleaseChannel(bool isBeta, CancellationToken ct);
    }
}
