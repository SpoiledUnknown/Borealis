using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisReloadCmd : IpcMessage
    {
        public BorealisReloadCmd() : base(MessageType.cmd_reload)
        {
        }
    }
}
