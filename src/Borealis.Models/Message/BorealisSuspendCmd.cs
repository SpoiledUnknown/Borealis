using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisSuspendCmd : IpcMessage
    {
        public BorealisSuspendCmd() : base(MessageType.cmd_suspend)
        {
        }
    }
}
