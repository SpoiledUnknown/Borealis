using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisDropdownScaler : IpcMessage
    {
        public string Name { get; set; }
        public int Value { get; set; }
        public BorealisDropdownScaler() : base(MessageType.lp_dropdown_scaler)
        {
        }
    }
}
