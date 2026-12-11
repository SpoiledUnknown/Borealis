using Borealis.Models.Services;
using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class LivelySystemInformation : IpcMessage
    {
        public HardwareUsageEventArgs Info { get; set; }
        public LivelySystemInformation() : base(MessageType.lsp_perfcntr)
        {
        }
    }
}
