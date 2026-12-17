using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisResumeCmd : IpcMessage
    {
        public BorealisResumeCmd() : base(MessageType.cmd_resume)
        {
        }
    }
}
