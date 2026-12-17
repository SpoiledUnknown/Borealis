using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisCloseCmd : IpcMessage
    {
        public BorealisCloseCmd() : base(MessageType.cmd_close)
        {
        }
    }
}
