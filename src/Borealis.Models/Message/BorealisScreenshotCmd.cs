using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisScreenshotCmd : IpcMessage
    {
        public ScreenshotFormat Format { get; set; }
        public string FilePath { get; set; }
        public uint Delay { get; set; }
        public BorealisScreenshotCmd() : base(MessageType.cmd_screenshot)
        {
        }
    }
}
