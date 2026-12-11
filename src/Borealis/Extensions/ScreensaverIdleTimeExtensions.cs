using Borealis.Models.Enums;

namespace Borealis.Extensions
{
    public static class ScreensaverIdleTimeExtensions
    {
        public static uint ToMilliseconds(this ScreensaverIdleTime idleTime)
        {
            return (uint)idleTime * 60 * 1000;
        }
    }
}
