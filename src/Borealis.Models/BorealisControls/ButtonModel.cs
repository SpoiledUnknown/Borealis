using Newtonsoft.Json;

namespace Borealis.Models.BorealisControls
{
    public class ButtonModel : ControlModel
    {
        [JsonProperty("value")]
        public string Value { get; set; }

        public ButtonModel() : base("button") { }
    }
}
