using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisVolumeCmd : IpcMessage
    {
        public int Volume { get; set; }
        public BorealisVolumeCmd() : base(MessageType.cmd_volume)
        {
        }
    }
}
