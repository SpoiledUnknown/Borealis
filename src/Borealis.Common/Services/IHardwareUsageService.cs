using Borealis.Models.Services;
using System;

namespace Borealis.Common.Services
{
    public interface IHardwareUsageService
    {
        event EventHandler<HardwareUsageEventArgs> HWMonitor;

        void Start();
        void Stop();
    }
}