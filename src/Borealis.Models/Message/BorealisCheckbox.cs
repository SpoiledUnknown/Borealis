using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisCheckbox : IpcMessage
    {
        public string Name { get; set; }
        public bool Value { get; set; }
        public BorealisCheckbox() : base(MessageType.lp_chekbox)
        {
        }
    }
}
