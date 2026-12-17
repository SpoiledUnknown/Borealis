using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisColorPicker : IpcMessage
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public BorealisColorPicker() : base(MessageType.lp_cpicker)
        {
        }
    }
}
