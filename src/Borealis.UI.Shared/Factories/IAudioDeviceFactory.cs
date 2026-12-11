using Borealis.Models;
using System.Collections.Generic;

namespace Borealis.UI.Shared.Factories;

public interface IAudioDeviceFactory
{
    AudioDevice GetDefaultRenderDevice();
    IEnumerable<AudioDevice> GetRenderDevices();
    AudioDevice? GetDeviceById(string id);
}