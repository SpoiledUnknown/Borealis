using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisDropdown : IpcMessage
    {
        public string Name { get; set; }
        public int Value { get; set; }
        public BorealisDropdown() : base(MessageType.lp_dropdown)
        {
        }
    }
}
