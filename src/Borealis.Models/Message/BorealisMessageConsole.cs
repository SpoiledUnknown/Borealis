using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisMessageConsole : IpcMessage
    {
        public string Message { get; set; }
        public ConsoleMessageType Category { get; set; }
        public BorealisMessageConsole() : base(MessageType.msg_console)
        {
        }
    }
}
