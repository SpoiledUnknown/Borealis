using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisFolderDropdown : IpcMessage
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public BorealisFolderDropdown() : base(MessageType.lp_fdropdown)
        {
        }
    }
}
