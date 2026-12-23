using System;

namespace Borealis.Common.Services
{
    public interface IWallpaperBlurService : IDisposable
    {
        bool IsRunning { get; }
        void Start();
        void Stop();
        void ApplySettings();
        bool IsDisplayBlurred(string deviceId);
        double GetDisplayBlurIntensity(string deviceId);
        event EventHandler<WallpaperBlurStateChangedEventArgs> BlurStateChanged;
    }

    public sealed class WallpaperBlurStateChangedEventArgs : EventArgs
    {
        public WallpaperBlurStateChangedEventArgs(string deviceId, bool isBlurred, double intensity)
        {
            DeviceId = deviceId;
            IsBlurred = isBlurred;
            Intensity = intensity;
        }

        public string DeviceId { get; }
        public bool IsBlurred { get; }
        public double Intensity { get; }
    }
}
