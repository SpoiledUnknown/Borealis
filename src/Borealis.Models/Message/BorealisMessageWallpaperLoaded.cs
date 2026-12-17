using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisMessageWallpaperLoaded : IpcMessage
    {
        public bool Success { get; set; }
        public BorealisMessageWallpaperLoaded() : base(MessageType.msg_wploaded)
        {
        }
    }
}
