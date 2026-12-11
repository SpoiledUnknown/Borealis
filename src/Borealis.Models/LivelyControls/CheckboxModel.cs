using Newtonsoft.Json;

namespace Borealis.Models.LivelyControls
{
    public class CheckboxModel : ControlModel
    {
        [JsonProperty("value")]
        public bool Value { get; set; }

        public CheckboxModel() : base("checkbox") { }
    }
}
