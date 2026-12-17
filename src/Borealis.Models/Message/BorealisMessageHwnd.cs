using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisMessageHwnd : IpcMessage
    {
        public long Hwnd { get; set; }
        public BorealisMessageHwnd() : base(MessageType.msg_hwnd)
        {
        }
    }
}
