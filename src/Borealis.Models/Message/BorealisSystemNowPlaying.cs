using Borealis.Models.Services;
using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisSystemNowPlaying : IpcMessage
    {
        public NowPlayingEventArgs Info { get; set; }
        public BorealisSystemNowPlaying() : base(MessageType.lsp_nowplaying)
        {
        }
    }
}
