using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisMessageScreenshot : IpcMessage
    {
        public string FileName { get; set; }
        public bool Success { get; set; }
        public BorealisMessageScreenshot() : base(MessageType.msg_screenshot)
        {
        }
    }
}
