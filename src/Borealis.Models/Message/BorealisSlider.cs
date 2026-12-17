using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisSlider : IpcMessage
    {
        public string Name { get; set; }
        public double Value { get; set; }
        public double Step { get; set; }
        public BorealisSlider() : base(MessageType.lp_slider)
        {
        }
    }
}
