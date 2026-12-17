using System;

namespace Borealis.Models.Message
{
    [Serializable]
    public class BorealisTextBox : IpcMessage
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public BorealisTextBox() : base(MessageType.lp_textbox)
        {
        }
    }
}
