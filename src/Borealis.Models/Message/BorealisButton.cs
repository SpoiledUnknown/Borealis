using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisButton : IpcMessage
    {
        public string Name { get; set; }
        public bool IsDefault { get; set; }
        public BorealisButton() : base(MessageType.lp_button)
        {
        }
    }
}
