using Borealis.Models.Services;
using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisSystemInformation : IpcMessage
    {
        public HardwareUsageEventArgs Info { get; set; }
        public BorealisSystemInformation() : base(MessageType.lsp_perfcntr)
        {
        }
    }
}
